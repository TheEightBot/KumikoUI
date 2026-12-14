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
static NSUInteger s_flags;
static NSCursor *s_cursor;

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
    replace(NSCursor.class, @selector(set), ^(NSCursor *self) { s_cursor = self; });
    replace(NSWorkspace.class, @selector(openURL:), ^BOOL(id self, NSURL *url) { return YES; });
}

// ── Events ──

static NSWindow *mainWindow(void) {
    for (NSWindow *window in NSApp.windows)
        if ([NSStringFromClass(window.class) hasPrefix:@"UINSWindow"]) return window;
    return NSApp.windows.firstObject;
}

// Points from the top left of the window's content, as UIKit counts them
static NSPoint inWindow(NSWindow *window, NSDictionary *request) {
    return NSMakePoint([request[@"x"] doubleValue], window.contentView.frame.size.height - [request[@"y"] doubleValue]);
}

static void mouse(NSDictionary *request) {
    static NSInteger number;
    NSDictionary *types = @{
        @"move": @(NSEventTypeMouseMoved), @"down": @(NSEventTypeLeftMouseDown), @"up": @(NSEventTypeLeftMouseUp),
        @"drag": @(NSEventTypeLeftMouseDragged), @"right-down": @(NSEventTypeRightMouseDown), @"right-up": @(NSEventTypeRightMouseUp),
    };
    NSWindow *window = mainWindow();
    NSEvent *event = [NSEvent mouseEventWithType:[types[request[@"kind"]] unsignedIntegerValue] location:inWindow(window, request) modifierFlags:s_flags
                                       timestamp:NSProcessInfo.processInfo.systemUptime windowNumber:window.windowNumber context:nil
                                     eventNumber:++number clickCount:MAX(1, [request[@"clicks"] integerValue]) pressure:1];
    [NSApp sendEvent:event];
}

// An event made from a CGEvent belongs to no window: its place is where it would be on the screen
static void sendRaw(CGEventRef raw, NSDictionary *request) {
    NSWindow *window = mainWindow();
    NSPoint place = [window convertPointToScreen:inWindow(window, request)];
    CGEventSetLocation(raw, CGPointMake(place.x, NSMaxY(NSScreen.screens.firstObject.frame) - place.y));
    CGEventSetFlags(raw, (CGEventFlags)s_flags);
    CGEventSetTimestamp(raw, clock_gettime_nsec_np(CLOCK_UPTIME_RAW));
    CGEventSetIntegerValueField(raw, 51, window.windowNumber); // kCGMouseEventWindowUnderMousePointer and its neighbors
    CGEventSetIntegerValueField(raw, 91, window.windowNumber);
    CGEventSetIntegerValueField(raw, 92, window.windowNumber);
    NSEvent *event = [NSEvent eventWithCGEvent:raw];
    if (event.window) [NSApp sendEvent:event];
    else [window sendEvent:event];
    CFRelease(raw);
}

static void wheel(NSDictionary *request) {
    sendRaw(CGEventCreateScrollWheelEvent(NULL, kCGScrollEventUnitLine, 1, [request[@"notches"] intValue]), request);
}

static void magnify(NSDictionary *request) {
    CGEventRef raw = CGEventCreate(NULL);
    CGEventSetType(raw, 29);                                             // kCGEventGesture
    CGEventSetIntegerValueField(raw, 110, 8);                            // the HID type: zoom
    CGEventSetIntegerValueField(raw, 132, [request[@"phase"] intValue]); // 1 began, 2 changed, 4 ended
    CGEventSetDoubleValueField(raw, 113, [request[@"amount"] doubleValue]);
    sendRaw(raw, request);
}

static void key(NSDictionary *request) {
    NSWindow *window = mainWindow();
    NSString *text = request[@"text"], *plain = request[@"plain"] ?: text;
    if (request[@"function"]) text = plain = [NSString stringWithFormat:@"%C", (unichar)[request[@"function"] unsignedShortValue]];
    for (NSNumber *type in @[@(NSEventTypeKeyDown), @(NSEventTypeKeyUp)])
        [NSApp sendEvent:[NSEvent keyEventWithType:type.unsignedIntegerValue location:NSZeroPoint modifierFlags:s_flags
                                         timestamp:NSProcessInfo.processInfo.systemUptime windowNumber:window.windowNumber context:nil
                                        characters:text charactersIgnoringModifiers:plain isARepeat:NO keyCode:[request[@"code"] unsignedShortValue]]];
}

static void modifiers(NSDictionary *request) {
    NSWindow *window = mainWindow();
    s_flags = [request[@"flags"] unsignedIntegerValue];
    [NSApp sendEvent:[NSEvent keyEventWithType:NSEventTypeFlagsChanged location:NSZeroPoint modifierFlags:s_flags timestamp:NSProcessInfo.processInfo.systemUptime
                                  windowNumber:window.windowNumber context:nil characters:@"" charactersIgnoringModifiers:@"" isARepeat:NO
                                       keyCode:[request[@"code"] unsignedShortValue]]];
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
        answer[@"windowNumber"] = @(window.windowNumber);
        answer[@"height"] = @(window.contentView.frame.size.height);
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

static void serve(int listener) {
    while (true) {
        int client = accept(listener, NULL, NULL);
        if (client < 0) return;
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
    int listener = socket(AF_INET, SOCK_STREAM, 0);
    struct sockaddr_in address = {.sin_family = AF_INET, .sin_port = htons(atoi(getenv("KUMIKO_PORT") ?: "0")), .sin_addr.s_addr = htonl(INADDR_LOOPBACK)};
    if (bind(listener, (struct sockaddr *)&address, sizeof address) || listen(listener, 4)) {
        NSLog(@"kumiko-hooks: cannot listen: %s", strerror(errno));
        return;
    }
    dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{ serve(listener); });
}
