// Loaded into the Mac Catalyst sample by ../catalyst.py (DYLD_INSERT_LIBRARIES), never part of an app. It drives the app from
// inside its own process, so that the Mac's pointer, keyboard focus, clipboard and settings stay as they are:
// - the app never becomes active, and its window is invisible and behind the others, though it believes it is in front;
// - mouse, wheel, trackpad and key events are made here and handed to its window, and go through AppKit and UIKit from there;
// - its general pasteboard is one of its own;
// - the appearance and the contrast that it reads are set here, for this process only.
// It takes one JSON object per line on a port of this machine, and answers each with one.
#import <AppKit/AppKit.h>
#import <netinet/in.h>
#import <objc/message.h>
#import <objc/runtime.h>
#import <sys/socket.h>

static BOOL s_contrast;
static NSUInteger s_flags, s_buttons;
static NSCursor *s_cursor;
static BOOL s_ownPointer;          // while an event that was made here is on its way
static NSUInteger s_realPointer;   // events of the Mac's real pointer that were kept from the app

static IMP replace(Class class, SEL selector, id block) {
    Method method = class_getInstanceMethod(class, selector);
    if (method == NULL) {
        NSLog(@"kumiko-hooks: %@ has no %@", class, NSStringFromSelector(selector));
        return NULL;
    }
    IMP original = method_getImplementation(method);
    class_replaceMethod(class, selector, imp_implementationWithBlock(block), method_getTypeEncoding(method));
    return original;
}

// ── Contrast: the app asks UIKit, which would ask the Mac ──

extern BOOL UIAccessibilityDarkerSystemColorsEnabled(void);

static BOOL darkerSystemColors(void) {
    return s_contrast;
}

__attribute__((used, section("__DATA,__interpose"))) static struct { const void *replacement, *original; } s_interposed[] = {
    {(const void *)darkerSystemColors, (const void *)UIAccessibilityDarkerSystemColorsEnabled},
};

// ── Staying out of the way ──

static NSWindow *mainWindow(void) {
    for (NSWindow *window in NSApp.windows)
        if ([NSStringFromClass(window.class) hasPrefix:@"UINSWindow"]) return window;
    return NSApp.windows.firstObject;
}

static void hide(NSWindow *window) {
    window.ignoresMouseEvents = YES;
    window.alphaValue = 0;
    [window orderBack:nil];
}

static void hookApplication(void) {
    Class pasteboard = NSClassFromString(@"UIPasteboard");
    id (*create)(id, SEL, NSString *, BOOL) = (void *)objc_msgSend;
    NSString *name = [NSString stringWithFormat:@"com.kumikoui.devicetests.%d", getpid()];
    id own = create(pasteboard, NSSelectorFromString(@"pasteboardWithName:create:"), name, YES);
    replace(object_getClass(pasteboard), NSSelectorFromString(@"generalPasteboard"), ^(id self) { return own; });

    IMP setPolicy = class_getMethodImplementation(NSApplication.class, @selector(setActivationPolicy:));
    replace(NSApplication.class, @selector(setActivationPolicy:), ^BOOL(id self, NSApplicationActivationPolicy policy) {
        return ((BOOL(*)(id, SEL, NSApplicationActivationPolicy))setPolicy)(self, @selector(setActivationPolicy:), NSApplicationActivationPolicyAccessory);
    });
    replace(NSApplication.class, @selector(keyWindow), ^NSWindow *(id self) { return mainWindow(); });
    replace(NSApplication.class, @selector(mainWindow), ^NSWindow *(id self) { return mainWindow(); });
    replace(NSApplication.class, @selector(isActive), ^BOOL(id self) { return YES; });
    replace(NSApplication.class, @selector(activateIgnoringOtherApps:), ^(id self, BOOL ignore) {});
    if (@available(macOS 14.0, *)) replace(NSApplication.class, @selector(activate), ^(id self) {});
    replace(NSWindow.class, @selector(orderFrontRegardless), ^(NSWindow *self) { hide(self); });
    replace(NSWindow.class, @selector(orderFront:), ^(NSWindow *self, id sender) { hide(self); });
    replace(NSWindow.class, @selector(isKeyWindow), ^BOOL(NSWindow *self) { return YES; });
    replace(NSWindow.class, @selector(isMainWindow), ^BOOL(NSWindow *self) { return YES; });
    replace(NSWindow.class, @selector(occlusionState), ^NSWindowOcclusionState(NSWindow *self) { return NSWindowOcclusionStateVisible; });
    replace(NSWindow.class, @selector(makeKeyAndOrderFront:), ^(NSWindow *self, id sender) {
        hide(self);
        // AppKit tells a window this when it becomes the key window, which this one never does
        dispatch_async(dispatch_get_main_queue(), ^{
            [NSNotificationCenter.defaultCenter postNotificationName:NSWindowDidBecomeKeyNotification object:self];
        });
    });
    replace(NSWindow.class, @selector(noResponderFor:), ^(NSWindow *self, SEL event) {}); // the beep of a key that nothing handles
    // Else the first click in a window that the Mac does not hold for the key one would only bring it to the front
    replace(NSView.class, @selector(acceptsFirstMouse:), ^BOOL(id self, NSEvent *event) { return YES; });
    Class input = NSClassFromString(@"UINSInputView");
    if (input) replace(input, @selector(acceptsFirstMouse:), ^BOOL(id self, NSEvent *event) { return YES; });
    // The real pointer must not end the hover of the one that the checks move: UIKit then ignores its moves
    for (NSString *name in @[@"mouseEntered:", @"mouseExited:", @"mouseMoved:"]) {
        SEL selector = NSSelectorFromString(name);
        if (!input) break;
        IMP original = class_getMethodImplementation(input, selector);
        replace(input, selector, ^(id self, NSEvent *event) {
            if (s_ownPointer) ((void (*)(id, SEL, NSEvent *))original)(self, selector, event);
            else s_realPointer++;
        });
    }
    replace(NSCursor.class, @selector(set), ^(NSCursor *self) { s_cursor = self; });
    replace(NSWorkspace.class, @selector(openURL:), ^BOOL(id self, NSURL *url) { return YES; });
}

// ── Events ──

static const char s_place; // marks an event that was made here, with its place in the window

// An event made from a CGEvent belongs to no window, so these are answered for it
static void hookEvents(void) {
    replace(object_getClass(NSEvent.class), @selector(pressedMouseButtons), ^NSUInteger(id self) { return s_buttons; });
    IMP number = class_getMethodImplementation(NSEvent.class, @selector(buttonNumber));
    replace(NSEvent.class, @selector(buttonNumber), ^NSInteger(NSEvent *self) {
        if (self.type == NSEventTypeRightMouseDown || self.type == NSEventTypeRightMouseUp) return 1;
        return ((NSInteger(*)(id, SEL))number)(self, @selector(buttonNumber));
    });
    for (NSString *name in @[@"window", @"windowNumber", @"locationInWindow"]) {
        SEL selector = NSSelectorFromString(name);
        IMP original = class_getMethodImplementation(NSEvent.class, selector);
        if ([name isEqual:@"window"])
            replace(NSEvent.class, selector, ^NSWindow *(NSEvent *self) {
                return objc_getAssociatedObject(self, &s_place) ? mainWindow() : ((NSWindow * (*)(id, SEL)) original)(self, selector);
            });
        else if ([name isEqual:@"windowNumber"])
            replace(NSEvent.class, selector, ^NSInteger(NSEvent *self) {
                return objc_getAssociatedObject(self, &s_place) ? mainWindow().windowNumber : ((NSInteger(*)(id, SEL))original)(self, selector);
            });
        else
            replace(NSEvent.class, selector, ^NSPoint(NSEvent *self) {
                NSValue *place = objc_getAssociatedObject(self, &s_place);
                return place ? place.pointValue : ((NSPoint(*)(id, SEL))original)(self, selector);
            });
    }
}

static CGFloat uikitHeight(void) {
    id application = [NSClassFromString(@"UIApplication") valueForKey:@"sharedApplication"];
    for (id window in [application valueForKey:@"windows"]) {
        CGRect bounds = [[window valueForKey:@"bounds"] CGRectValue];
        if (bounds.size.height > 0) return bounds.size.height;
    }
    return 0;
}

// From UIKit's points, counted from the top left; a window of the iPad's kind shows them at 77 percent
static NSPoint inWindow(NSWindow *window, NSDictionary *request) {
    CGFloat height = window.contentView.frame.size.height, scale = height / uikitHeight();
    return NSMakePoint([request[@"x"] doubleValue] * scale, height - [request[@"y"] doubleValue] * scale);
}

// To the view under the pointer, as AppKit would send it
static NSView *viewAt(NSPoint place) {
    NSView *content = mainWindow().contentView;
    return [content hitTest:[content.superview convertPoint:place fromView:nil]] ?: content;
}

static void sendMouse(NSDictionary *request) {
    static NSInteger number;
    static BOOL inside;
    NSDictionary *types = @{
        @"move": @(NSEventTypeMouseMoved), @"exit": @(NSEventTypeMouseMoved), @"down": @(NSEventTypeLeftMouseDown), @"up": @(NSEventTypeLeftMouseUp),
        @"drag": @(NSEventTypeLeftMouseDragged), @"right-down": @(NSEventTypeRightMouseDown), @"right-up": @(NSEventTypeRightMouseUp),
    };
    NSWindow *window = mainWindow();
    NSEvent *event = [NSEvent mouseEventWithType:[types[request[@"kind"]] unsignedIntegerValue] location:inWindow(window, request) modifierFlags:s_flags
                                       timestamp:NSProcessInfo.processInfo.systemUptime windowNumber:window.windowNumber context:nil
                                     eventNumber:++number clickCount:MAX(1, [request[@"clicks"] integerValue]) pressure:1];
    NSView *view = viewAt(event.locationInWindow);
    if ([request[@"kind"] isEqual:@"exit"]) {
        inside = NO;
        [view mouseExited:[NSEvent enterExitEventWithType:NSEventTypeMouseExited location:event.locationInWindow modifierFlags:s_flags timestamp:event.timestamp
                                             windowNumber:window.windowNumber context:nil eventNumber:number trackingNumber:1 userData:NULL]];
        return;
    }
    switch (event.type) {
        case NSEventTypeLeftMouseDown: s_buttons = 1; break;
        case NSEventTypeRightMouseDown: s_buttons = 2; break;
        case NSEventTypeLeftMouseUp: case NSEventTypeRightMouseUp: s_buttons = 0; break;
        default: break;
    }
    // AppKit passes the secondary button on to an active window only
    if (event.type == NSEventTypeRightMouseDown) [view rightMouseDown:event];
    else if (event.type == NSEventTypeRightMouseUp) [view rightMouseUp:event];
    else if (event.type != NSEventTypeMouseMoved) [NSApp sendEvent:event];
    if (event.type != NSEventTypeMouseMoved) return;
    // The window server says when the pointer enters a view and moves over it, and it knows nothing of this one
    if (!inside) {
        inside = YES;
        [view mouseEntered:[NSEvent enterExitEventWithType:NSEventTypeMouseEntered location:event.locationInWindow modifierFlags:s_flags timestamp:event.timestamp
                                              windowNumber:window.windowNumber context:nil eventNumber:number trackingNumber:1 userData:NULL]];
    }
    [view mouseMoved:event];
}

static void mouse(NSDictionary *request) {
    s_ownPointer = YES;
    @try {
        sendMouse(request);
    } @finally {
        s_ownPointer = NO;
    }
}

static NSEvent *eventFrom(CGEventRef raw, NSPoint place) {
    CGEventSetTimestamp(raw, clock_gettime_nsec_np(CLOCK_UPTIME_RAW));
    NSEvent *event = [NSEvent eventWithCGEvent:raw];
    objc_setAssociatedObject(event, &s_place, [NSValue valueWithPoint:place], OBJC_ASSOCIATION_RETAIN);
    CFRelease(raw);
    return event;
}

static NSEvent *pointerEvent(CGEventRef raw, NSPoint place) {
    NSPoint screen = [mainWindow() convertPointToScreen:place];
    CGEventSetLocation(raw, CGPointMake(screen.x, NSMaxY(NSScreen.screens.firstObject.frame) - screen.y));
    CGEventSetFlags(raw, (CGEventFlags)s_flags);
    return eventFrom(raw, place);
}

static void wheel(NSDictionary *request) {
    NSPoint place = inWindow(mainWindow(), request);
    [viewAt(place) scrollWheel:pointerEvent(CGEventCreateScrollWheelEvent(NULL, kCGScrollEventUnitLine, 1, [request[@"notches"] intValue]), place)];
}

static void magnify(NSDictionary *request) {
    CGEventRef raw = CGEventCreate(NULL);
    CGEventSetType(raw, 29);                                             // kCGEventGesture
    CGEventSetIntegerValueField(raw, 110, 8);                            // the HID type: zoom
    CGEventSetIntegerValueField(raw, 132, [request[@"phase"] intValue]); // 1 began, 2 changed, 4 ended
    CGEventSetDoubleValueField(raw, 113, [request[@"amount"] doubleValue]);
    NSPoint place = inWindow(mainWindow(), request);
    [viewAt(place) magnifyWithEvent:pointerEvent(raw, place)];
}

static void sendKey(CGKeyCode code, BOOL down, CGEventType type, NSString *text) {
    CGEventRef raw = CGEventCreateKeyboardEvent(NULL, code, down); // only made, and never posted to the system
    CGEventSetType(raw, type);
    CGEventFlags kind = CGEventGetFlags(raw) & (kCGEventFlagMaskNumericPad | kCGEventFlagMaskSecondaryFn); // which arrow and function keys have
    CGEventSetFlags(raw, (CGEventFlags)s_flags | kind);
    if (text) {
        unichar characters[8];
        NSUInteger length = MIN(text.length, 8);
        [text getCharacters:characters range:NSMakeRange(0, length)];
        CGEventKeyboardSetUnicodeString(raw, length, characters);
    }
    NSEvent *event = eventFrom(raw, NSZeroPoint);
    // As NSApplication does, whose own key window this one never is
    if (type == kCGEventKeyDown && (s_flags & NSEventModifierFlagCommand) && [NSApp.mainMenu performKeyEquivalent:event]) return;
    [mainWindow() sendEvent:event];
}

static void key(NSDictionary *request) {
    for (NSNumber *down in @[@YES, @NO])
        sendKey([request[@"code"] unsignedShortValue], down.boolValue, down.boolValue ? kCGEventKeyDown : kCGEventKeyUp, request[@"text"]);
}

static void modifiers(NSDictionary *request) {
    s_flags = [request[@"flags"] unsignedIntegerValue];
    sendKey([request[@"code"] unsignedShortValue], s_flags != 0, kCGEventFlagsChanged, nil);
}

static NSString *cursorName(void) {
    for (NSString *name in @[@"arrowCursor", @"resizeLeftRightCursor", @"resizeUpDownCursor", @"pointingHandCursor", @"IBeamCursor", @"closedHandCursor",
                             @"openHandCursor", @"columnResizeCursor", @"rowResizeCursor"])
        if ([NSCursor respondsToSelector:NSSelectorFromString(name)] && [s_cursor isEqual:[NSCursor valueForKey:name]]) return name;
    return s_cursor.description ?: @"none";
}

static void run(NSDictionary *request, NSMutableDictionary *answer) {
    NSString *command = request[@"command"];
    if ([command isEqual:@"ping"]) {
        NSWindow *window = mainWindow();
        answer[@"window"] = window ? NSStringFromClass(window.class) : @"";
        answer[@"process"] = @(getpid());
        answer[@"windowNumber"] = @(window.windowNumber);
        answer[@"height"] = @(window.contentView.frame.size.height);
        answer[@"uikitHeight"] = @(uikitHeight());
        answer[@"frame"] = NSStringFromRect(window.frame);
        answer[@"realPointer"] = @(s_realPointer);
        answer[@"alpha"] = @(window.alphaValue);
        answer[@"inFront"] = @(NSWorkspace.sharedWorkspace.frontmostApplication.processIdentifier == getpid());
    } else if ([command isEqual:@"mouse"]) mouse(request);
    else if ([command isEqual:@"wheel"]) wheel(request);
    else if ([command isEqual:@"magnify"]) magnify(request);
    else if ([command isEqual:@"key"]) key(request);
    else if ([command isEqual:@"modifiers"]) modifiers(request);
    else if ([command isEqual:@"cursor"]) answer[@"cursor"] = cursorName();
    else if ([command isEqual:@"clipboard"]) {
        id board = [NSClassFromString(@"UIPasteboard") valueForKey:@"generalPasteboard"];
        if (request[@"set"]) [board setValue:request[@"set"] forKey:@"string"];
        answer[@"text"] = [board valueForKey:@"string"] ?: @"";
    } else if ([command isEqual:@"dark"]) {
        NSApp.appearance = [NSAppearance appearanceNamed:[request[@"on"] boolValue] ? NSAppearanceNameDarkAqua : NSAppearanceNameAqua];
    } else if ([command isEqual:@"contrast"]) {
        s_contrast = [request[@"on"] boolValue];
        [NSNotificationCenter.defaultCenter postNotificationName:@"UIAccessibilityDarkerSystemColorsStatusDidChangeNotification" object:nil];
    } else answer[@"error"] = [NSString stringWithFormat:@"no command '%@'", command];
}

// ── The connection ──

static int listenHere(void) {
    int listener = socket(AF_INET, SOCK_STREAM, 0), yes = 1;
    setsockopt(listener, SOL_SOCKET, SO_REUSEADDR, &yes, sizeof yes);
    struct sockaddr_in address = {.sin_family = AF_INET, .sin_port = htons(atoi(getenv("KUMIKO_PORT") ?: "0")), .sin_addr.s_addr = htonl(INADDR_LOOPBACK)};
    if (bind(listener, (struct sockaddr *)&address, sizeof address) == 0 && listen(listener, 4) == 0) return listener;
    NSLog(@"kumiko-hooks: cannot listen: %s", strerror(errno));
    close(listener);
    return -1;
}

static void serve(void) {
    int listener = -1;
    while (true) {
        if (listener < 0 && (listener = listenHere()) < 0) {
            sleep(1);
            continue;
        }
        int client = accept(listener, NULL, NULL);
        if (client < 0) {
            // macOS closes the sockets of an app that it suspends, as it does for a moment at the start
            close(listener);
            listener = -1;
            continue;
        }
        FILE *in = fdopen(client, "r");
        char *line = NULL;
        size_t size = 0;
        while (getline(&line, &size, in) > 0) {
            @autoreleasepool {
                NSDictionary *request = [NSJSONSerialization JSONObjectWithData:[NSData dataWithBytes:line length:strlen(line)] options:0 error:nil];
                NSMutableDictionary *answer = [@{@"ok": @YES} mutableCopy];
                dispatch_sync(dispatch_get_main_queue(), ^{
                    @try {
                        run(request, answer);
                    } @catch (NSException *exception) {
                        answer[@"error"] = exception.description;
                    }
                });
                NSMutableData *data = [[NSJSONSerialization dataWithJSONObject:answer options:0 error:nil] mutableCopy];
                [data appendBytes:"\n" length:1];
                write(client, data.bytes, data.length);
            }
        }
        free(line);
        fclose(in);
    }
}

__attribute__((constructor)) static void install(void) {
    signal(SIGPIPE, SIG_IGN);
    s_cursor = nil;
    hookApplication();
    hookEvents();
    dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{ serve(); });
}
