// Real macOS windows for the game's tool windows. Unity draws each window into a texture; this shows the pixels and queues
// the mouse events for Unity to poll. No callbacks into managed code, so a script reload cannot crash the editor.
// The windows are non-activating panels: a click on them leaves the keyboard with the game.
// All calls come from Unity's main thread, which is also AppKit's.
#import <Cocoa/Cocoa.h>
#import <QuartzCore/QuartzCore.h>

typedef struct { int type; float x, y, dx, dy; int clicks; } LWEvent; // x, y: 0..1 from the bottom left
enum { LWMove = 1, LWDown, LWUp, LWDrag, LWScroll, LWExit, LWClose, LWDock };

@interface LWView : NSView
@property(nonatomic, strong) NSMutableArray<NSValue *> *queue;
@end

@implementation LWView
- (instancetype)initWithFrame:(NSRect)frame {
    if ((self = [super initWithFrame:frame])) {
        _queue = [NSMutableArray new];
        self.wantsLayer = YES;
        self.layer.contentsGravity = kCAGravityResize;
        self.layer.backgroundColor = NSColor.blackColor.CGColor;
        [self addTrackingArea:[[NSTrackingArea alloc] initWithRect:NSZeroRect
            options:NSTrackingMouseMoved | NSTrackingMouseEnteredAndExited | NSTrackingActiveInActiveApp | NSTrackingInVisibleRect
            owner:self userInfo:nil]];
    }
    return self;
}
- (BOOL)acceptsFirstMouse:(NSEvent *)event { return YES; }
- (BOOL)mouseDownCanMoveWindow { return NO; }
- (void)push:(int)type event:(NSEvent *)event dx:(float)dx dy:(float)dy clicks:(int)clicks {
    LWEvent e = { type, 0, 0, dx, dy, clicks };
    if (event) {
        NSPoint p = [self convertPoint:event.locationInWindow fromView:nil];
        e.x = p.x / MAX(1, self.bounds.size.width);
        e.y = p.y / MAX(1, self.bounds.size.height);
    }
    if (_queue.count > 256) [_queue removeObjectAtIndex:0];
    [_queue addObject:[NSValue valueWithBytes:&e objCType:@encode(LWEvent)]];
}
- (void)mouseMoved:(NSEvent *)e { [self push:LWMove event:e dx:0 dy:0 clicks:0]; }
- (void)mouseDown:(NSEvent *)e { [self push:LWDown event:e dx:0 dy:0 clicks:(int)e.clickCount]; }
- (void)mouseUp:(NSEvent *)e { [self push:LWUp event:e dx:0 dy:0 clicks:(int)e.clickCount]; }
- (void)mouseDragged:(NSEvent *)e { [self push:LWDrag event:e dx:0 dy:0 clicks:0]; }
- (void)mouseExited:(NSEvent *)e { [self push:LWExit event:e dx:0 dy:0 clicks:0]; }
- (void)scrollWheel:(NSEvent *)e {
    float step = e.hasPreciseScrollingDeltas ? 0.08f : 1.0f; // a trackpad sends many small steps
    [self push:LWScroll event:e dx:e.scrollingDeltaX * step dy:e.scrollingDeltaY * step clicks:0];
}
- (void)magnifyWithEvent:(NSEvent *)e { [self push:LWScroll event:e dx:0 dy:e.magnification * 18.0f clicks:0]; }
- (void)dock:(id)sender { [self push:LWDock event:nil dx:0 dy:0 clicks:0]; }
@end

@interface LWPanel : NSPanel <NSWindowDelegate>
@property(nonatomic, strong) LWView *view;
@end

@implementation LWPanel
- (BOOL)canBecomeKeyWindow { return NO; }
- (BOOL)canBecomeMainWindow { return NO; }
- (BOOL)windowShouldClose:(NSWindow *)sender { [self.view push:LWClose event:nil dx:0 dy:0 clicks:0]; return NO; } // Unity hides it
@end

static NSMutableDictionary<NSNumber *, LWPanel *> *panels;
static int nextId = 1;
static LWPanel *Find(int window) { return panels[@(window)]; }

#define LW_EXPORT __attribute__((visibility("default")))

/// x, y: top left in points from the top left of the main screen; ignored unless hasPosition.
LW_EXPORT int lw_open(const char *title, float width, float height, float x, float y, int hasPosition) {
    if (!NSThread.isMainThread || !NSApp) return 0;
    if (!panels) panels = [NSMutableDictionary new];
    NSWindowStyleMask style = NSWindowStyleMaskTitled | NSWindowStyleMaskClosable | NSWindowStyleMaskResizable |
        NSWindowStyleMaskUtilityWindow | NSWindowStyleMaskNonactivatingPanel;
    LWPanel *panel = [[LWPanel alloc] initWithContentRect:NSMakeRect(0, 0, width, height) styleMask:style backing:NSBackingStoreBuffered defer:NO];
    panel.releasedWhenClosed = NO;
    panel.title = [NSString stringWithUTF8String:title];
    panel.floatingPanel = YES;       // above the game, and hidden with it when another app is in front
    panel.hidesOnDeactivate = YES;
    panel.collectionBehavior = NSWindowCollectionBehaviorFullScreenAuxiliary | NSWindowCollectionBehaviorMoveToActiveSpace;
    panel.appearance = [NSAppearance appearanceNamed:NSAppearanceNameDarkAqua];
    panel.titlebarAppearsTransparent = YES;
    panel.backgroundColor = [NSColor colorWithSRGBRed:0.13 green:0.125 blue:0.13 alpha:1];
    panel.contentAspectRatio = NSMakeSize(width, height);
    panel.contentMinSize = NSMakeSize(width * 0.6, height * 0.6);
    panel.acceptsMouseMovedEvents = YES;
    LWView *view = [[LWView alloc] initWithFrame:NSMakeRect(0, 0, width, height)];
    panel.view = view;
    panel.contentView = view;
    panel.delegate = panel;
    NSButton *dock = [NSButton buttonWithTitle:@"Move into Game" target:view action:@selector(dock:)];
    dock.controlSize = NSControlSizeMini;
    dock.font = [NSFont systemFontOfSize:[NSFont systemFontSizeForControlSize:NSControlSizeMini]];
    dock.bezelStyle = NSBezelStyleRounded;
    [dock sizeToFit];
    NSTitlebarAccessoryViewController *accessory = [NSTitlebarAccessoryViewController new];
    NSView *holder = [[NSView alloc] initWithFrame:NSMakeRect(0, 0, dock.frame.size.width + 8, dock.frame.size.height + 7)];
    [dock setFrameOrigin:NSMakePoint(0, 5)];
    [holder addSubview:dock];
    accessory.view = holder;
    accessory.layoutAttribute = NSLayoutAttributeRight;
    [panel addTitlebarAccessoryViewController:accessory];
    if (hasPosition) {
        [panel setFrameTopLeftPoint:NSMakePoint(x, NSMaxY(NSScreen.screens[0].frame) - y)];
        BOOL onScreen = NO;
        for (NSScreen *screen in NSScreen.screens) {
            NSRect seen = NSIntersectionRect(screen.visibleFrame, panel.frame);
            onScreen |= seen.size.width > 80 && seen.size.height > 80;
        }
        if (!onScreen) [panel center]; // its screen was unplugged
    } else [panel center];
    int window = nextId++;
    panels[@(window)] = panel;
    [panel orderFront:nil];
    return window;
}

LW_EXPORT void lw_close(int window) {
    LWPanel *panel = Find(window);
    if (!panel) return;
    panel.delegate = nil;
    [panel orderOut:nil];
    [panel close];
    [panels removeObjectForKey:@(window)];
}

LW_EXPORT void lw_close_all(void) { for (NSNumber *key in panels.allKeys) lw_close(key.intValue); }

LW_EXPORT void lw_front(int window) { [Find(window) orderFront:nil]; }

/// Content size in points, pixels per point, and the top left as lw_open takes it. Returns 0 when the window is gone.
LW_EXPORT int lw_info(int window, float *out5) {
    LWPanel *panel = Find(window);
    if (!panel) return 0;
    out5[0] = panel.view.bounds.size.width;
    out5[1] = panel.view.bounds.size.height;
    out5[2] = panel.backingScaleFactor;
    out5[3] = NSMinX(panel.frame);
    out5[4] = NSMaxY(NSScreen.screens[0].frame) - NSMaxY(panel.frame);
    return 1;
}

LW_EXPORT int lw_poll(int window, LWEvent *out) {
    LWView *view = Find(window).view;
    if (view.queue.count == 0) return 0;
    [view.queue[0] getValue:out size:sizeof(LWEvent)];
    [view.queue removeObjectAtIndex:0];
    return 1;
}

/// sRGB, 4 bytes a pixel (alpha ignored), top row first.
LW_EXPORT void lw_image(int window, const void *rgba, int width, int height) {
    LWPanel *panel = Find(window);
    if (!panel || !rgba || width <= 0 || height <= 0) return;
    CFDataRef data = CFDataCreate(NULL, rgba, (CFIndex)width * height * 4);
    CGDataProviderRef provider = CGDataProviderCreateWithCFData(data);
    CGColorSpaceRef space = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
    CGImageRef image = CGImageCreate(width, height, 8, 32, (size_t)width * 4, space, kCGImageAlphaNoneSkipLast | kCGBitmapByteOrder32Big,
        provider, NULL, true, kCGRenderingIntentDefault);
    [CATransaction begin];
    [CATransaction setDisableActions:YES];
    panel.view.layer.contents = (__bridge id)image;
    [CATransaction commit];
    CGImageRelease(image);
    CGColorSpaceRelease(space);
    CGDataProviderRelease(provider);
    CFRelease(data);
}
