// The device tests' hands and eyes on an iOS simulator: one long UI test that takes commands on a local port.
// One JSON object per line in, one out. ../../ios.py is the other side.

#import <XCTest/XCTest.h>
#import <netinet/in.h>
#import <objc/runtime.h>
#import <sys/socket.h>

// What XCTest itself uses to send touches and keys. Its public gestures cannot say where each finger is, and typing asks for
// a focused element that the simulator's keyboard view is not.
@interface XCPointerEventPath : NSObject
- (instancetype)initForTouchAtPoint:(CGPoint)point offset:(double)offset;
- (instancetype)initForTextInput;
- (void)moveToPoint:(CGPoint)point atOffset:(double)offset;
- (void)liftUpAtOffset:(double)offset;
- (void)typeText:(NSString *)text atOffset:(double)offset typingSpeed:(unsigned long long)speed shouldRedact:(BOOL)redact;
- (void)typeKey:(NSString *)key modifiers:(unsigned long long)modifiers atOffset:(double)offset;
@end

@interface XCSynthesizedEventRecord : NSObject
- (instancetype)initWithName:(NSString *)name;
- (void)addPointerEventPath:(XCPointerEventPath *)path;
@end

@protocol KumikoSynthesizer
- (void)synthesizeEvent:(XCSynthesizedEventRecord *)event completion:(void (^)(BOOL, NSError *))completion;
@end

@interface XCDeviceEvent : NSObject
+ (instancetype)deviceEventWithPage:(unsigned int)page usage:(unsigned int)usage duration:(double)duration;
@end

@interface XCUIDevice (DeviceEvents)
- (BOOL)performDeviceEvent:(XCDeviceEvent *)event error:(NSError **)error;
@end

@interface XCUIDevice (Kumiko)
- (id<KumikoSynthesizer>)eventSynthesizer;
@end

@interface Driver : XCTestCase
@end

@implementation Driver {
    XCUIApplication *_app;
    NSString *_issue;
}

- (void)setUp {
    self.continueAfterFailure = YES;
}

// XCTest reports what goes wrong in a command as an issue of the running test; here it is the command's answer
- (void)recordIssue:(XCTIssue *)issue {
    _issue = issue.compactDescription;
}

- (void)testServe {
    NSDictionary *environment = NSProcessInfo.processInfo.environment;
    _app = [[XCUIApplication alloc] initWithBundleIdentifier:environment[@"KUMIKO_APP"]];
    int listener = socket(AF_INET, SOCK_STREAM, 0), yes = 1;
    setsockopt(listener, SOL_SOCKET, SO_REUSEADDR, &yes, sizeof yes);
    struct sockaddr_in address = {.sin_family = AF_INET, .sin_port = htons([environment[@"KUMIKO_PORT"] intValue]), .sin_addr.s_addr = htonl(INADDR_LOOPBACK)};
    if (bind(listener, (struct sockaddr *)&address, sizeof address) || listen(listener, 4)) {
        NSLog(@"kumiko-driver: cannot listen: %s", strerror(errno));
        return;
    }
    NSLog(@"kumiko-driver: ready");
    while (true) {
        int client = accept(listener, NULL, NULL);
        if (client < 0) continue;
        FILE *in = fdopen(client, "r");
        char *line = NULL;
        size_t size = 0;
        while (getline(&line, &size, in) > 0) {
            @autoreleasepool {
                NSDictionary *request = [NSJSONSerialization JSONObjectWithData:[NSData dataWithBytes:line length:strlen(line)] options:0 error:nil];
                _issue = nil;
                NSMutableDictionary *answer = [NSMutableDictionary dictionaryWithObject:@YES forKey:@"ok"];
                @try {
                    [self run:request answer:answer];
                } @catch (NSException *exception) {
                    _issue = exception.reason ?: exception.name;
                }
                if (_issue) answer = [@{@"error": _issue} mutableCopy];
                NSMutableData *data = [[NSJSONSerialization dataWithJSONObject:answer options:0 error:nil] mutableCopy];
                [data appendBytes:"\n" length:1];
                write(client, data.bytes, data.length);
                if ([request[@"command"] isEqual:@"quit"]) {
                    fclose(in);
                    close(listener);
                    return;
                }
            }
        }
        free(line);
        fclose(in);
    }
}

- (void)run:(NSDictionary *)request answer:(NSMutableDictionary *)answer {
    NSString *command = request[@"command"];
    if ([command isEqual:@"ping"]) {
        answer[@"pointer"] = @(XCUIDevice.sharedDevice.supportsPointerInteraction);
    } else if ([command isEqual:@"gesture"]) {
        [self gesture:request[@"fingers"]];
    } else if ([command isEqual:@"key"]) {
        if (request[@"usage"]) {
            id event = [NSClassFromString(@"XCDeviceEvent") deviceEventWithPage:7 usage:[request[@"usage"] unsignedIntValue] duration:0.02];
            NSError *error = nil;
            if (![XCUIDevice.sharedDevice performDeviceEvent:event error:&error]) _issue = error.localizedDescription;
            return;
        }
        // As a hardware keyboard; XCUIElement's typeKey would wait for the app to be idle, and send too slowly for a held arrow key
        XCPointerEventPath *path = [[XCPointerEventPath alloc] initForTextInput];
        [path typeKey:[self key:request[@"key"]] modifiers:[request[@"modifiers"] unsignedLongLongValue] atOffset:0];
        [self send:@[path]];
    } else if ([command isEqual:@"type"]) {
        XCPointerEventPath *path = [[XCPointerEventPath alloc] initForTextInput];
        [path typeText:request[@"text"] atOffset:0 typingSpeed:30 shouldRedact:NO];
        [self send:@[path]];
    } else if ([command isEqual:@"mouse"]) {
        [self mouse:request];
    } else if ([command isEqual:@"tree"]) {
        NSError *error = nil;
        id<XCUIElementSnapshot> root = [_app snapshotWithError:&error];
        if (!root) {
            _issue = error.localizedDescription ?: @"no snapshot";
            return;
        }
        NSMutableArray *elements = [NSMutableArray array];
        [self collect:root into:elements];
        answer[@"elements"] = elements;
    } else if ([command isEqual:@"press"]) {
        // A button of a system alert, if it comes up in time
        XCUIApplication *system = [[XCUIApplication alloc] initWithBundleIdentifier:@"com.apple.springboard"];
        XCUIElement *button = system.buttons[request[@"label"]];
        BOOL found = [button waitForExistenceWithTimeout:[request[@"seconds"] doubleValue]];
        if (found) [button tap];
        answer[@"found"] = @(found);
    } else if ([command hasPrefix:@"voiceover-"]) {
        [self voiceOver:[command substringFromIndex:10] answer:answer];
    } else if (![command isEqual:@"quit"]) {
        _issue = [NSString stringWithFormat:@"no command '%@'", command];
    }
}

// ── Touches, keys and the pointer ──

- (void)gesture:(NSArray<NSArray<NSArray<NSNumber *> *> *> *)fingers {
    NSMutableArray *paths = [NSMutableArray array];
    for (NSArray<NSArray<NSNumber *> *> *finger in fingers) {
        XCPointerEventPath *path = nil;
        double time = 0;
        CGPoint last = CGPointZero;
        for (NSArray<NSNumber *> *step in finger) {
            double at = step[0].doubleValue / 1000;
            CGPoint point = CGPointMake(step[1].doubleValue, step[2].doubleValue);
            if (!path) {
                path = [[XCPointerEventPath alloc] initForTouchAtPoint:point offset:at];
            } else {
                // A finger moves in small steps, as on glass
                int moves = CGPointEqualToPoint(point, last) ? 0 : MAX(1, (int)((at - time) / 0.016));
                for (int i = 1; i <= moves; i++) {
                    double part = (double)i / moves;
                    [path moveToPoint:CGPointMake(last.x + (point.x - last.x) * part, last.y + (point.y - last.y) * part) atOffset:time + (at - time) * part];
                }
            }
            time = at;
            last = point;
        }
        [path liftUpAtOffset:time];
        [paths addObject:path];
    }
    [self send:paths];
}

- (void)send:(NSArray<XCPointerEventPath *> *)paths {
    XCSynthesizedEventRecord *record = [[XCSynthesizedEventRecord alloc] initWithName:@"kumiko"];
    for (XCPointerEventPath *path in paths) [record addPointerEventPath:path];
    __block BOOL done = NO;
    __block NSString *problem = nil;
    [XCUIDevice.sharedDevice.eventSynthesizer synthesizeEvent:record completion:^(BOOL sent, NSError *error) {
        dispatch_async(dispatch_get_main_queue(), ^{
            problem = sent ? nil : error.localizedDescription ?: @"the event was not sent";
            done = YES;
        });
    }];
    NSDate *end = [NSDate dateWithTimeIntervalSinceNow:30];
    while (!done && end.timeIntervalSinceNow > 0)
        [NSRunLoop.currentRunLoop runMode:NSDefaultRunLoopMode beforeDate:[NSDate dateWithTimeIntervalSinceNow:0.01]];
    if (!done || problem) _issue = problem ?: @"the event was not delivered in 30 s";
}

- (NSString *)key:(NSString *)name {
    static NSDictionary *keys;
    if (!keys) {
        keys = @{
            @"up": XCUIKeyboardKeyUpArrow, @"down": XCUIKeyboardKeyDownArrow, @"left": XCUIKeyboardKeyLeftArrow, @"right": XCUIKeyboardKeyRightArrow,
            @"enter": XCUIKeyboardKeyReturn, @"tab": XCUIKeyboardKeyTab, @"escape": XCUIKeyboardKeyEscape, @"space": XCUIKeyboardKeySpace,
            @"f2": XCUIKeyboardKeyF2, @"f5": XCUIKeyboardKeyF5, @"delete": XCUIKeyboardKeyForwardDelete, @"backspace": XCUIKeyboardKeyDelete, @"home": XCUIKeyboardKeyHome,
            @"end": XCUIKeyboardKeyEnd, @"pageup": XCUIKeyboardKeyPageUp, @"pagedown": XCUIKeyboardKeyPageDown,
        };
    }
    return keys[name] ?: name;
}

- (void)mouse:(NSDictionary *)request {
    if (!XCUIDevice.sharedDevice.supportsPointerInteraction) {
        _issue = @"this device has no pointer";
        return;
    }
    XCUICoordinate *origin = [_app coordinateWithNormalizedOffset:CGVectorMake(0, 0)];
    XCUICoordinate *place = [origin coordinateWithOffset:CGVectorMake([request[@"x"] doubleValue], [request[@"y"] doubleValue])];
    NSString *kind = request[@"kind"];
    [XCUIElement performWithKeyModifiers:[request[@"modifiers"] unsignedLongLongValue] block:^{
        if ([kind isEqual:@"click"]) [place click];
        else if ([kind isEqual:@"right-click"]) [place rightClick];
        else if ([kind isEqual:@"wheel"]) [place scrollByDeltaX:0 deltaY:[request[@"delta"] doubleValue]];
        else [place hover];
    }];
}

// ── The element tree ──

- (void)collect:(id<XCUIElementSnapshot>)item into:(NSMutableArray *)found {
    CGRect frame = item.frame;
    if (!CGRectIsEmpty(frame) && !CGRectIsInfinite(frame)) {
        [found addObject:@{
            @"type": @(item.elementType), @"label": item.label ?: @"", @"value": [item.value description] ?: @"", @"identifier": item.identifier ?: @"",
            @"x": @(frame.origin.x), @"y": @(frame.origin.y), @"width": @(frame.size.width), @"height": @(frame.size.height),
            @"selected": @(item.selected), @"enabled": @(item.enabled), @"children": @(item.children.count),
        }];
    }
    for (id<XCUIElementSnapshot> child in item.children) [self collect:child into:found];
}

// ── VoiceOver ──

- (void)voiceOver:(NSString *)action answer:(NSMutableDictionary *)answer {
    if (@available(iOS 27.0, *)) {
        XCUIVoiceOverService *service = XCUIDevice.sharedDevice.voiceOverService;
        NSError *error = nil;
        XCUIVoiceOverOutput *output = nil;
        BOOL speaks = YES;
        if ([action isEqual:@"on"] || [action isEqual:@"off"]) {
            speaks = NO;
            if ([action isEqual:@"on"]) [service enableAndReturnError:&error];
            else [service disableAndReturnError:&error];
        } else if ([action isEqual:@"next"]) output = [service moveForwardAndReturnError:&error];
        else if ([action isEqual:@"previous"]) output = [service moveBackwardAndReturnError:&error];
        else if ([action isEqual:@"in"]) output = [service moveInAndReturnError:&error];
        else output = [service currentSpeechAndReturnError:&error];
        if (error) _issue = error.localizedDescription;
        else if (speaks) answer[@"said"] = output.utterance ?: @"";
        answer[@"enabled"] = @(service.enabled);
    } else {
        _issue = @"VoiceOver can be driven from iOS 27 on";
    }
}

@end
