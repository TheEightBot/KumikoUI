// Loaded into the desktop sample (DYLD_INSERT_LIBRARIES) by ../desktop.mjs, never part of an app. It lets a test run drive the
// window from inside the process, so that the Mac's pointer, keyboard focus, clipboard and settings stay as they are:
// - the app never becomes active and its window is invisible and behind the others, though it believes it is in front;
// - the events it gets are made here and handed to its window;
// - its general pasteboard is one of its own;
// - the appearance, contrast and text size it reads are set here, for this process only.
// The app's test host passes each {"cmd":"mac.…"} to dt_command, on the main thread.
#import <AppKit/AppKit.h>
#import <objc/message.h>
#import <objc/runtime.h>

@interface NSObject (UnoApplicationDelegate)
- (void)textScalePreferenceChanged:(NSNotification *)note;
@end

static NSPasteboard *clipboard;
static NSMutableArray<NSDictionary *> *said;
static NSMutableArray<NSString *> *opened;
static BOOL contrast, refusing;
static NSInteger refused;
static NSUInteger heldFlags;

static void replace(Class class, SEL selector, id block) {
    Method method = class_getInstanceMethod(class, selector);
    if (method == NULL) { NSLog(@"[DeviceTests] no %@ on %@", NSStringFromSelector(selector), class); return; }
    class_replaceMethod(class, selector, imp_implementationWithBlock(block), method_getTypeEncoding(method));
}

// ── Announcements: what VoiceOver would be told ──

static void postNotification(id element, NSAccessibilityNotificationName name, NSDictionary *info) {
    if ([name isEqualToString:NSAccessibilityAnnouncementRequestedNotification] && info[NSAccessibilityAnnouncementKey] != nil)
        [said addObject:@{ @"text": info[NSAccessibilityAnnouncementKey], @"priority": info[NSAccessibilityPriorityKey] ?: @0 }];
    NSAccessibilityPostNotificationWithUserInfo(element, name, info);
}

__attribute__((used, section("__DATA,__interpose"))) static struct { const void *replacement, *original; } interposed[] = {
    { (const void *)postNotification, (const void *)NSAccessibilityPostNotificationWithUserInfo },
};

// ── Staying out of the way ──

__attribute__((constructor)) static void install(void) {
    said = [NSMutableArray new];
    opened = [NSMutableArray new];
    clipboard = [NSPasteboard pasteboardWithName:@"KumikoUI-device-tests"];
    [clipboard clearContents];
    replace(object_getClass(NSPasteboard.class), @selector(generalPasteboard), ^(id self) { return clipboard; });
    Class pasteboard = object_getClass(clipboard);
    IMP setString = class_getMethodImplementation(pasteboard, @selector(setString:forType:));
    replace(pasteboard, @selector(setString:forType:), ^BOOL(id self, NSString *text, NSPasteboardType type) {
        if (refusing) { refused++; return NO; }
        return ((BOOL(*)(id, SEL, NSString *, NSPasteboardType))setString)(self, @selector(setString:forType:), text, type);
    });

    IMP setPolicy = class_getMethodImplementation(NSApplication.class, @selector(setActivationPolicy:));
    replace(NSApplication.class, @selector(setActivationPolicy:), ^BOOL(id self, NSApplicationActivationPolicy policy) {
        return ((BOOL(*)(id, SEL, NSApplicationActivationPolicy))setPolicy)(self, @selector(setActivationPolicy:), NSApplicationActivationPolicyAccessory);
    });
    replace(NSApplication.class, @selector(isActive), ^BOOL(id self) { return YES; });
    replace(NSApplication.class, @selector(activateIgnoringOtherApps:), ^(id self, BOOL ignore) { });
    if (@available(macOS 14.0, *)) replace(NSApplication.class, @selector(activate), ^(id self) { });

    void (^behind)(NSWindow *) = ^(NSWindow *window) {
        window.ignoresMouseEvents = YES;
        window.alphaValue = 0;
        [window orderBack:nil];
        if (objc_getAssociatedObject(window, "behind") != nil) return;
        objc_setAssociatedObject(window, "behind", @YES, OBJC_ASSOCIATION_RETAIN);
        // AppKit tells a window this when it becomes the key window, which this one never does.
        dispatch_async(dispatch_get_main_queue(), ^{
            NSNotification *note = [NSNotification notificationWithName:NSWindowDidBecomeKeyNotification object:window];
            if ([window respondsToSelector:@selector(windowDidBecomeKey:)]) [(id)window windowDidBecomeKey:note];
        });
    };
    behind = [behind copy];
    replace(NSWindow.class, @selector(orderFrontRegardless), ^(NSWindow *self) { behind(self); });
    replace(NSWindow.class, @selector(orderFront:), ^(NSWindow *self, id sender) { behind(self); });
    replace(NSWindow.class, @selector(makeKeyAndOrderFront:), ^(NSWindow *self, id sender) { behind(self); });
    replace(NSWindow.class, @selector(makeKeyWindow), ^(NSWindow *self) { });
    replace(NSWindow.class, @selector(makeMainWindow), ^(NSWindow *self) { });
    replace(NSWindow.class, @selector(isKeyWindow), ^BOOL(NSWindow *self) { return YES; });
    replace(NSWindow.class, @selector(noResponderFor:), ^(NSWindow *self, SEL event) { }); // the beep of a key nothing handles

    replace(NSWorkspace.class, @selector(openURL:), ^BOOL(id self, NSURL *url) { [opened addObject:url.absoluteString]; return YES; });
    replace(NSWorkspace.class, @selector(accessibilityDisplayShouldIncreaseContrast), ^BOOL(id self) { return contrast; });
    replace(NSCursor.class, @selector(set), ^(NSCursor *self) { objc_setAssociatedObject(NSApp, "cursor", self, OBJC_ASSOCIATION_RETAIN); });

    // Typing with a US layout, whatever input source the Mac has now. Compositions come from mac.compose.
    replace(NSTextInputContext.class, @selector(handleEvent:), ^BOOL(NSTextInputContext *self, NSEvent *event) {
        NSString *text = event.characters;
        BOOL shortcut = (event.modifierFlags & (NSEventModifierFlagCommand | NSEventModifierFlagControl)) != 0;
        if (event.type != NSEventTypeKeyDown || shortcut || text.length == 0 || [text characterAtIndex:0] < 32 || [text characterAtIndex:0] == 127
            || ([text characterAtIndex:0] >= 0xF700 && [text characterAtIndex:0] <= 0xF8FF)) return NO;
        [self.client insertText:text replacementRange:NSMakeRange(NSNotFound, 0)];
        return YES;
    });
}

// ── Commands ──

static NSWindow *mainWindow(void) {
    for (NSWindow *window in NSApp.windows)
        if ([NSStringFromClass(window.class) isEqualToString:@"UNOWindow"]) return window;
    return nil;
}

static NSString *described(id value) {
    return [value isKindOfClass:NSString.class] ? value : value == nil ? @"" : [NSString stringWithFormat:@"%@", value];
}

/// An attribute of an element, or nil when it has none: AppKit's own proxies answer only some of them.
static id attribute(id element, SEL getter) {
    return [element respondsToSelector:getter] ? ((id(*)(id, SEL))objc_msgSend)(element, getter) : nil;
}

static BOOL flag(id element, SEL getter) {
    return [element respondsToSelector:getter] && ((BOOL(*)(id, SEL))objc_msgSend)(element, getter);
}

/// The accessibility elements below one, as an assistive technology finds them.
static void describe(id element, NSInteger depth, NSMutableArray *into) {
    if (depth > 40 || into.count > 4000) return;
    for (id child in attribute(element, @selector(accessibilityChildren))) {
        NSRect frame = NSZeroRect;
        if ([child respondsToSelector:@selector(accessibilityFrame)]) frame = [mainWindow() convertRectFromScreen:[child accessibilityFrame]];
        NSString *label = described(attribute(child, @selector(accessibilityLabel))), *title = described(attribute(child, @selector(accessibilityTitle)));
        [into addObject:@{
            @"id": [NSString stringWithFormat:@"%p", child], @"depth": @(depth), @"role": described(attribute(child, @selector(accessibilityRole))),
            @"name": label.length > 0 ? label : title, @"value": described(attribute(child, @selector(accessibilityValue))),
            @"description": described(attribute(child, @selector(accessibilityHelp))),
            @"element": @(flag(child, @selector(isAccessibilityElement))), @"focused": @(flag(child, @selector(isAccessibilityFocused))),
            @"x": @(frame.origin.x), @"y": @(mainWindow().contentView.frame.size.height - NSMaxY(frame)), @"width": @(frame.size.width), @"height": @(frame.size.height),
        }];
        describe(child, depth + 1, into);
    }
}

static id mouse(NSWindow *window, NSDictionary *args) {
    static NSInteger number;
    NSPoint at = NSMakePoint([args[@"x"] doubleValue], window.contentView.frame.size.height - [args[@"y"] doubleValue]);
    NSDictionary *types = @{ @"move": @(NSEventTypeMouseMoved), @"down": @(NSEventTypeLeftMouseDown), @"up": @(NSEventTypeLeftMouseUp), @"drag": @(NSEventTypeLeftMouseDragged),
        @"rightDown": @(NSEventTypeRightMouseDown), @"rightUp": @(NSEventTypeRightMouseUp) };
    NSEvent *event = [NSEvent mouseEventWithType:[types[args[@"type"]] unsignedIntegerValue] location:at modifierFlags:heldFlags
        timestamp:NSProcessInfo.processInfo.systemUptime windowNumber:window.windowNumber context:nil eventNumber:++number clickCount:[args[@"clicks"] integerValue] pressure:1];
    [window sendEvent:event];
    return @YES;
}

static id wheel(NSWindow *window, NSDictionary *args) {
    CGEventRef raw = CGEventCreateScrollWheelEvent(NULL, kCGScrollEventUnitPixel, 2, [args[@"dy"] intValue], [args[@"dx"] intValue]);
    CGEventSetFlags(raw, (CGEventFlags)heldFlags);
    // An event made this way belongs to no window: its location is the one it would have on the screen, from the bottom left.
    CGFloat height = NSScreen.screens.firstObject.frame.size.height;
    CGEventSetLocation(raw, CGPointMake([args[@"x"] doubleValue], height - (window.contentView.frame.size.height - [args[@"y"] doubleValue])));
    NSEvent *event = [NSEvent eventWithCGEvent:raw];
    CFRelease(raw);
    [window sendEvent:event];
    return @[@(event.locationInWindow.x), @(event.locationInWindow.y)];
}

static void key(NSWindow *window, NSEventType type, NSDictionary *args) {
    NSString *text = args[@"text"] ?: @"", *plain = args[@"plain"] ?: text;
    if (args[@"function"] != nil) text = plain = [NSString stringWithFormat:@"%C", (unichar)[args[@"function"] unsignedShortValue]];
    [window sendEvent:[NSEvent keyEventWithType:type location:NSZeroPoint modifierFlags:heldFlags timestamp:NSProcessInfo.processInfo.systemUptime
        windowNumber:window.windowNumber context:nil characters:text charactersIgnoringModifiers:plain isARepeat:NO keyCode:[args[@"code"] unsignedShortValue]]];
}

static id<NSTextInputClient> textInput(NSView *view) {
    if ([NSStringFromClass(view.class) isEqualToString:@"UNOMetalFlippedView"] || [NSStringFromClass(view.class) isEqualToString:@"UNOSoftView"]) return (id)view;
    for (NSView *child in view.subviews) {
        id found = textInput(child);
        if (found != nil) return found;
    }
    return nil;
}

static id run(NSDictionary *args) {
    NSString *command = args[@"cmd"];
    NSWindow *window = mainWindow();
    if ([command isEqualToString:@"mac.mouse"]) return mouse(window, args);
    if ([command isEqualToString:@"mac.wheel"]) return wheel(window, args);
    if ([command isEqualToString:@"mac.key"]) { key(window, NSEventTypeKeyDown, args); key(window, NSEventTypeKeyUp, args); return @YES; }
    if ([command isEqualToString:@"mac.modifiers"]) { heldFlags = [args[@"flags"] unsignedIntegerValue]; key(window, NSEventTypeFlagsChanged, args); return @YES; }
    if ([command isEqualToString:@"mac.compose"]) {
        NSString *text = args[@"text"];
        id<NSTextInputClient> client = textInput(window.contentView);
        if ([args[@"commit"] boolValue]) [client insertText:text replacementRange:NSMakeRange(NSNotFound, 0)];
        else [client setMarkedText:text selectedRange:NSMakeRange(text.length, 0) replacementRange:NSMakeRange(NSNotFound, 0)];
        return @(client != nil);
    }
    if ([command isEqualToString:@"mac.readClipboard"]) return [clipboard stringForType:NSPasteboardTypeString] ?: @"";
    if ([command isEqualToString:@"mac.writeClipboard"]) { [clipboard clearContents]; return @([clipboard setString:args[@"text"] forType:NSPasteboardTypeString]); }
    if ([command isEqualToString:@"mac.refuseClipboard"]) { refusing = [args[@"on"] boolValue]; return @YES; }
    if ([command isEqualToString:@"mac.refusedWrites"]) return @(refused);
    if ([command isEqualToString:@"mac.appearance"]) {
        NSString *name = args[@"name"];
        NSApp.appearance = name.length == 0 ? nil : [NSAppearance appearanceNamed:[name isEqualToString:@"dark"] ? NSAppearanceNameDarkAqua : NSAppearanceNameAqua];
        return @YES;
    }
    if ([command isEqualToString:@"mac.contrast"]) {
        contrast = [args[@"on"] boolValue];
        [NSNotificationCenter.defaultCenter postNotificationName:NSWorkspaceAccessibilityDisplayOptionsDidChangeNotification object:NSWorkspace.sharedWorkspace];
        return @YES;
    }
    if ([command isEqualToString:@"mac.textSize"]) {
        // The argument domain belongs to this process and is never written to disk.
        NSMutableDictionary *domain = [[NSUserDefaults.standardUserDefaults volatileDomainForName:NSArgumentDomain] mutableCopy] ?: [NSMutableDictionary new];
        [NSUserDefaults.standardUserDefaults removeVolatileDomainForName:NSArgumentDomain];
        domain[@"UIPreferredContentSizeCategoryName"] = [args[@"category"] length] > 0 ? args[@"category"] : nil;
        [NSUserDefaults.standardUserDefaults setVolatileDomain:domain forName:NSArgumentDomain];
        if ([NSApp.delegate respondsToSelector:@selector(textScalePreferenceChanged:)])
            [(id)NSApp.delegate textScalePreferenceChanged:[NSNotification notificationWithName:@"com.apple.PreferredContentSizeCategoryChanged" object:nil]];
        return [NSUserDefaults.standardUserDefaults stringForKey:@"UIPreferredContentSizeCategoryName"] ?: @"";
    }
    if ([command isEqualToString:@"mac.resize"]) { [window setContentSize:NSMakeSize([args[@"width"] doubleValue], [args[@"height"] doubleValue])]; return @YES; }
    if ([command isEqualToString:@"mac.cursor"]) {
        NSCursor *now = objc_getAssociatedObject(NSApp, "cursor");
        for (NSString *name in @[@"arrowCursor", @"resizeLeftRightCursor", @"pointingHandCursor", @"IBeamCursor", @"closedHandCursor", @"openHandCursor", @"crosshairCursor", @"operationNotAllowedCursor", @"columnResizeCursor"])
            if ([NSCursor respondsToSelector:NSSelectorFromString(name)] && now == [NSCursor valueForKey:name]) return name;
        return now == nil ? @"none" : now.description;
    }
    if ([command isEqualToString:@"mac.tree"]) {
        NSMutableArray *nodes = [NSMutableArray new];
        describe(window, 0, nodes);
        return nodes;
    }
    if ([command isEqualToString:@"mac.said"]) { id all = [said copy]; [said removeAllObjects]; return all; }
    if ([command isEqualToString:@"mac.opened"]) { id all = [opened copy]; [opened removeAllObjects]; return all; }
    if ([command isEqualToString:@"mac.info"])
        return @{ @"frontmost": NSWorkspace.sharedWorkspace.frontmostApplication.processIdentifier == getpid() ? @YES : @NO, @"visible": @(window.alphaValue > 0),
            @"pasteboard": clipboard.name, @"policy": @(NSApp.activationPolicy), @"os": NSProcessInfo.processInfo.operatingSystemVersionString };
    return nil;
}

/// Runs one command. Returns JSON the caller frees, or NULL when there is no such command.
__attribute__((visibility("default"))) char *dt_command(const char *json) {
    @autoreleasepool {
        id result;
        @try {
            result = run([NSJSONSerialization JSONObjectWithData:[NSData dataWithBytes:json length:strlen(json)] options:0 error:nil]);
        } @catch (NSException *e) {
            result = @{ @"error": e.description };
        }
        if (result == nil) return NULL;
        NSData *data = [NSJSONSerialization dataWithJSONObject:@[result] options:0 error:nil];
        return strdup([[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding].UTF8String);
    }
}
