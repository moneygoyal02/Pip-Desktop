// Pip Desktop: standalone macOS application. No AppleScript, browser add-on,
// input monitoring or screen recording. Accessibility checks use native roles.
#ifdef PIP_CROSS
#include "MacABI.h"
#else
#import <AppKit/AppKit.h>
#import <ApplicationServices/ApplicationServices.h>
#endif

static double now(void) { return [[NSProcessInfo processInfo] systemUptime]; }
static double minD(double a, double b) { return a < b ? a : b; }
static double maxD(double a, double b) { return a > b ? a : b; }
static double absD(double a) { return a < 0 ? -a : a; }
static NSString *resource(NSString *name, NSString *ext) {
    return [[NSBundle mainBundle] pathForResource:name ofType:ext];
}
typedef enum { PipUnset, PipOff, PipRegular, PipAll } PipScope;
static BOOL enabled(PipScope scope) { return scope == PipRegular || scope == PipAll; }
static PipScope readScope(void) {
    id choice = [[NSUserDefaults standardUserDefaults] objectForKey:@"addressChecksV1"];
    if (![choice isKindOfClass:[NSString class]]) return PipUnset;
    if ([choice isEqualToString:@"regular"]) return PipRegular;
    if ([choice isEqualToString:@"all"]) return PipAll;
    if ([choice isEqualToString:@"off"]) return PipOff;
    return PipUnset;
}
static NSArray *rules;
static int limits[] = {15,30,60,120,300,600,900};
static int siteOf(NSString *url, BOOL viewerOnly) {
    if (!url || !url.length || url.length>4096 || [url containsString:@"\u2026"]) return -1;
    NSString *base = [[url componentsSeparatedByString:@"?"] firstObject];
    NSString *path = [[base componentsSeparatedByString:@"#"] firstObject];
    if (!path.length || path.length>512 || ![path canBeConvertedToEncoding:NSASCIIStringEncoding]) return -1;
    for (NSUInteger i=0;i<path.length;i++) {
        unichar c = [path characterAtIndex:i];
        if (c<33 || c>126 || c=='\\') return -1;
    }
    // A dialog inside web content is eligible only on the validated Story
    // route. A query, fragment or later path component is not a viewer.
    if (viewerOnly) {
        NSArray *parts = [path componentsSeparatedByString:@"/"];
        NSUInteger first = [[path lowercaseString] hasPrefix:@"https://"] ? 3 : 1;
        if (parts.count<=first || ![[parts objectAtIndex:first] isEqualToString:@"stories"]) return -1;
    }
    for (NSUInteger i=0; i<(viewerOnly ? 1 : rules.count); i++) {
        NSRegularExpression *rule = [rules objectAtIndex:i];
        if ([rule numberOfMatchesInString:path options:0 range:NSMakeRange(0,path.length)]) return (int)i;
    }
    return -1;
}
static BOOL loadRules(void) {
    NSMutableArray *out = [NSMutableArray new];
    NSString *text = [NSString stringWithContentsOfFile:resource(@"feeds",@"txt") encoding:NSUTF8StringEncoding error:NULL];
    NSArray *lines = [text componentsSeparatedByString:@"\n"];
    for (NSUInteger i=0;i<lines.count;i++) {
        NSString *line = [lines objectAtIndex:i];
        if (!line.length) continue;
        NSRegularExpression *expression = [NSRegularExpression regularExpressionWithPattern:line options:0 error:NULL];
        if (!expression) return NO;
        [out addObject:expression];
    }
    rules = out;
    return rules.count == 5;
}
static pid_t frontBrowser(void) {
    NSRunningApplication *app = [[NSWorkspace sharedWorkspace] frontmostApplication];
    NSString *bundle = app.bundleIdentifier;
    if (![bundle isEqualToString:@"com.brave.Browser"] && ![bundle isEqualToString:@"com.google.Chrome"]) return 0;
    return app.processIdentifier;
}
static BOOL same(id a, id b) {
    return a && b && CFEqual((__bridge CFTypeRef)a, (__bridge CFTypeRef)b);
}
static BOOL node(id obj) {
    return obj && CFGetTypeID((__bridge CFTypeRef)obj) == AXUIElementGetTypeID();
}
static id getAttr(id obj, NSString *key) {
    if (!node(obj)) return nil;
    CFTypeRef value = NULL;
    if (AXUIElementCopyAttributeValue((__bridge AXUIElementRef)obj, (__bridge CFStringRef)key, &value)) return nil;
    return (__bridge_transfer id)value;
}
static BOOL flag(id obj, NSString *key) {
    id value = getAttr(obj,key);
    return [value isKindOfClass:[NSNumber class]] && [value boolValue];
}
static NSArray *children(id obj) {
    id value = getAttr(obj,@"AXChildren");
    return [value isKindOfClass:[NSArray class]] ? value : nil;
}
static BOOL bounds(id obj, CGRect *box) {
    id pos = getAttr(obj,@"AXPosition"), size = getAttr(obj,@"AXSize");
    if (!pos || !size || CFGetTypeID((__bridge CFTypeRef)pos) != AXValueGetTypeID() ||
        CFGetTypeID((__bridge CFTypeRef)size) != AXValueGetTypeID()) return NO;
    return AXValueGetValue((__bridge AXValueRef)pos,kAXValueCGPointType,&box->origin) &&
           AXValueGetValue((__bridge AXValueRef)size,kAXValueCGSizeType,&box->size);
}

@interface Reading : NSObject {
@public
    pid_t pid;
    int site;
    NSUInteger count;
    id win, tab, button;
    NSString *address;
    double x, y, left;
    BOOL editing, privacyBlocked, webDialog;
}
@end
@implementation Reading @end

// The toolbar scan never descends into a web area. Accept a single URL field
// in a browser toolbar and a single, horizontal native tab group.
@interface ChromeScan : NSObject {
@public
    id strip, field;
    CGRect windowBox;
    int budget;
    BOOL ambiguous, filter, chrome, regular, privateIndicator;
}
- (void)walk:(id)obj level:(int)n toolbar:(BOOL)inBar;
@end
@implementation ChromeScan
- (void)walk:(id)obj level:(int)n toolbar:(BOOL)inBar {
    if (n>14 || --budget < 0 || ambiguous || !node(obj)) return;
    NSString *role = getAttr(obj,@"AXRole");
    if ([role isEqualToString:@"AXTabGroup"]) {
        CGRect r;
        if (!inBar && bounds(obj,&r) && r.origin.y < windowBox.origin.y+64 && r.size.height<82) {
            if (strip) ambiguous = YES;
            strip = obj;
        }
        return;
    }
    if ([role isEqualToString:@"AXTextField"] || [role isEqualToString:@"AXComboBox"]) {
        CGRect r;
        if (!inBar || !bounds(obj,&r) || r.size.width<90 || r.origin.y>windowBox.origin.y+135) return;
        if ([getAttr(obj,@"AXSubrole") isEqualToString:@"AXSecureTextField"]) return;
        if (field) ambiguous = YES;
        field = obj;
        return;
    }
    // Look only at native toolbar buttons. Neither a tab title nor the
    // absence of a private label is evidence of a regular window.
    if (filter && inBar && [role isEqualToString:@"AXButton"]) {
        id desc = getAttr(obj,@"AXDescription");
        id identifier = getAttr(obj,@"AXIdentifier");
        if ([desc isKindOfClass:[NSString class]]) {
            NSString *hint = [desc lowercaseString];
            if ([hint containsString:@"incognito"] || [hint containsString:@"private"]) privateIndicator = YES;
            if ((chrome && [desc isEqualToString:@"You"]) ||
                (!chrome && [desc isEqualToString:@"Brave Rewards"])) regular = YES;
        }
        if (!chrome && [identifier isKindOfClass:[NSString class]] &&
            [identifier isEqualToString:@"BraveRewardsActionView"]) regular = YES;
        return;
    }
    if ([role isEqualToString:@"AXToolbar"]) inBar = YES;
    else if (![role isEqualToString:@"AXWindow"] && ![role isEqualToString:@"AXGroup"] &&
             ![role isEqualToString:@"AXSplitGroup"]) return;
    NSArray *nodes = children(obj);
    for (NSUInteger i=0; i<nodes.count && budget>0; i++) {
        [self walk:[nodes objectAtIndex:i] level:n+1 toolbar:inBar];
    }
}
@end
static int contentFocus(id app, BOOL *webDialog) {
    *webDialog = NO;
    id f = getAttr(app,@"AXFocusedUIElement");
    BOOL input = NO;
    for (int depth=0; depth<25 && node(f); depth++) {
        NSString *role = getAttr(f,@"AXRole");
        if ([role isEqualToString:@"AXWebArea"]) return input ? 1 : 0;
        if (!role || [role isEqualToString:@"AXWindow"] || [role isEqualToString:@"AXToolbar"] ||
            [role isEqualToString:@"AXTabGroup"] || [role isEqualToString:@"AXSheet"]) return -1;
        if ([getAttr(f,@"AXSubrole") isEqualToString:@"AXDialog"]) {
            // Only a single group below the web area, never an app window or sheet.
            if (*webDialog || ![role isEqualToString:@"AXGroup"]) return -1;
            *webDialog = YES;
        }
        if ([role isEqualToString:@"AXTextField"] || [role isEqualToString:@"AXTextArea"] ||
            [role isEqualToString:@"AXComboBox"]) input = YES;
        f = getAttr(f,@"AXParent");
    }
    return -1;
}
static Reading *inspect(pid_t process, BOOL verifying, PipScope scope, int *epoch, int version) {
    if (!enabled(scope) || !process || !AXIsProcessTrusted() || process != frontBrowser() ||
        __atomic_load_n(epoch,__ATOMIC_SEQ_CST) != version) return nil;
    id app = (__bridge_transfer id)AXUIElementCreateApplication(process);
    if (!app) return nil;
    AXUIElementSetMessagingTimeout((__bridge AXUIElementRef)app,0.18f);
    id win = getAttr(app,@"AXFocusedWindow");
    ChromeScan *scan = [ChromeScan new];
    if (!node(win) || !bounds(win,&scan->windowBox) || scan->windowBox.size.width<300 ||
        flag(win,@"AXMinimized") || flag(win,@"AXFullScreen") || flag(win,@"AXModal")) return nil;
    scan->budget = 135;
    scan->filter = scope == PipRegular;
    NSRunningApplication *front = [[NSWorkspace sharedWorkspace] frontmostApplication];
    if (front.processIdentifier != process) return nil;
    scan->chrome = [front.bundleIdentifier isEqualToString:@"com.google.Chrome"];
    [scan walk:win level:0 toolbar:NO];
    if (scan->budget <= 0 || scan->ambiguous || !scan->strip || !scan->field) return nil;
    if (scan->filter && (!scan->regular || scan->privateIndicator)) {
        Reading *skipped = [Reading new];
        skipped->site = -1;
        skipped->privacyBlocked = YES;
        return skipped;
    }
    BOOL webDialog;
    int focus = contentFocus(app, &webDialog);
    if (focus<0 || flag(scan->field,@"AXFocused") || !same(win,getAttr(app,@"AXFocusedWindow")) ||
        process != frontBrowser() || __atomic_load_n(epoch,__ATOMIC_SEQ_CST) != version) return nil;
    id value = getAttr(scan->field,@"AXValue");
    if (![value isKindOfClass:[NSString class]] || ![value length]) return nil;
    NSArray *tabs = getAttr(scan->strip,@"AXTabs");
    if (![tabs isKindOfClass:[NSArray class]] || !tabs.count || tabs.count > 250) return nil;
    id selected = nil;
    // Prefer a single, verified item when enumerating a large strip. Before
    // pressing, check the full list again and require a unique selection.
    if (!verifying) {
        id active = getAttr(scan->strip,@"AXSelectedChildren");
        if ([active isKindOfClass:[NSArray class]] && [active count]==1) {
            id candidate = [active firstObject];
            if (node(candidate) && [tabs containsObject:candidate] &&
                (flag(candidate,@"AXSelected") || flag(candidate,@"AXValue"))) selected=candidate;
        }
    }
    if (!selected) {
        for (NSUInteger i=0;i<tabs.count;i++) {
            id candidate = [tabs objectAtIndex:i];
            if (flag(candidate,@"AXSelected") || flag(candidate,@"AXValue")) {
                if (selected) return nil;
                selected = candidate;
            }
        }
    }
    CGRect region;
    if (!node(selected) || !bounds(selected,&region) || region.size.height>72 || region.size.width<12 ||
        region.origin.y>scan->windowBox.origin.y+60) return nil;
    Reading *r = [Reading new];
    r->pid = process;
    r->win = win;
    r->tab = selected;
    r->left = scan->windowBox.origin.x;
    r->count = tabs.count;
    r->webDialog = webDialog;
    r->site = siteOf(value, webDialog);
    if (webDialog && r->site<0) return nil;
    r->editing = focus>0;
    r->x = region.origin.x + region.size.width - 14;
    r->y = region.origin.y + 0.5*region.size.height;
    if (r->site<0 || r->editing) return r;
    r->address = value;
    NSArray *items = children(selected);
    for (NSUInteger i=0; i<items.count; i++) {
        id item = [items objectAtIndex:i];
        if (![getAttr(item,@"AXRole") isEqualToString:@"AXButton"] || !flag(item,@"AXEnabled")) continue;
        NSString *subrole = getAttr(item,@"AXSubrole");
        NSString *desc = getAttr(item,@"AXDescription");
        if (![subrole isEqualToString:@"AXCloseButton"] && ![desc isEqualToString:@"Close tab"] &&
            ![desc isEqualToString:@"Close"]) continue;
        CGRect b;
        if (!bounds(item,&b) || b.size.width<5 || b.size.width>48 || b.size.height<5 || b.size.height>48) continue;
        double x=b.origin.x+0.5*b.size.width;
        double y=b.origin.y+0.5*b.size.height;
        if (x<region.origin.x || x>region.origin.x+region.size.width || y<region.origin.y ||
            y>region.origin.y+region.size.height || x<r->left+78 || y>scan->windowBox.origin.y+66) continue;
        if (r->button) return nil;
        if (region.size.width >= 48) r->button = item;
        r->x = x;
        r->y = y;
    }
    if (flag(scan->field,@"AXFocused") || process != frontBrowser()) return nil;
    if (verifying) {
        if (!same(win,getAttr(app,@"AXFocusedWindow")) || process != frontBrowser() ||
            __atomic_load_n(epoch,__ATOMIC_SEQ_CST) != version) return nil;
        id endValue = getAttr(scan->field,@"AXValue");
        BOOL currentDialog;
        if (contentFocus(app, &currentDialog)!=0 || currentDialog!=webDialog ||
            !same(win,getAttr(app,@"AXFocusedWindow")) ||
            ![endValue isKindOfClass:[NSString class]] || ![value isEqualToString:endValue] ||
            !(flag(selected,@"AXSelected") || flag(selected,@"AXValue")) ||
            flag(scan->field,@"AXFocused") || !AXIsProcessTrusted()) return nil;
    }
    return r;
}
static BOOL canPress(Reading *a, Reading *b) {
    return a && b && a->site>=0 && a->site==b->site && a->pid==b->pid && !a->editing && !b->editing &&
        a->webDialog==b->webDialog && a->count>1 && a->count==b->count &&
        [a->address isEqualToString:b->address] && same(a->win,b->win) &&
        same(a->tab,b->tab) && same(a->button,b->button) && absD(a->x-b->x)<=2 && absD(a->y-b->y)<=2;
}

@interface PipBird : NSView {
@public
    NSImage *sheet, *mirrored;
    int frameIndex;
    BOOL away;
}
@end
@implementation PipBird
- (void)drawRect:(NSRect)rect {
    NSImage *picture = away ? mirrored : sheet;
    CGFloat unit = picture.size.height;
    NSRect crop = NSMakeRect(frameIndex*unit,0,unit,unit);
    [picture drawInRect:[self bounds] fromRect:crop operation:NSCompositingOperationSourceOver fraction:1];
}
@end

@interface Session : NSObject {
@public
    id tab, win;
    pid_t pid;
    int site;
    BOOL draft;
    double elapsed, seen;
}
@end
@implementation Session @end
@interface Request : NSObject {
@public
    int generation;
    PipScope scope;
    pid_t pid;
    double started;
    Reading *read, *previous;
    BOOL clicked;
}
@end
@implementation Request @end

static NSTextField *label(NSView *parent, NSString *text, NSRect r, int size, BOOL strong) {
    NSTextField *field = [NSTextField wrappingLabelWithString:text];
    [field setFrame:r];
    [field setFont:strong ? [NSFont boldSystemFontOfSize:size] : [NSFont systemFontOfSize:size]];
    [parent addSubview:field];
    return field;
}
static NSMenuItem *addItem(NSMenu *menu, NSString *title, id obj, SEL sel, NSString *key) {
    NSMenuItem *item = [[NSMenuItem alloc] initWithTitle:title action:sel keyEquivalent:key];
    [item setTarget:obj];
    [menu addItem:item];
    return item;
}

@interface PipApp : NSObject <NSApplicationDelegate,NSWindowDelegate> {
    NSWindow *settings;
    NSStatusItem *status;
    NSMenuItem *pauseItem, *note;
    NSTextField *help, *digit;
    NSPopUpButton *interval;
    NSSegmentedControl *mode;
    NSMutableArray *switches, *sessions;
    NSView *timerPage, *privacyPage;
    NSButton *start, *privacyLink, *includePrivate, *acceptButton, *declineButton;
    NSTextField *privacyTitle, *regularTitle, *scopeHelp, *saveError;
    PipScope scope;
    BOOL showingPrivacy, started;
    NSPanel *overlay;
    NSTimer *pollTimer, *frameTimer;
    NSOperationQueue *inspectQueue;
    double pollPeriod;
    PipBird *bird;
    Session *current;
    id lastButton;
    pid_t owner;
    int generation, mask, seconds;
    BOOL monitoring, busy, closing, allowed, walking, returning, ready;
    NSUInteger lastTabCount;
    double lastWall, snoozed, last, shown, since, phase, rate, beginX, endX, baseY, retreat;
}
@end

@implementation PipApp
- (void)status:(NSString *)text {
    [note setTitle:text];
    [[status button] setTitle:@"Pip"];
    [[status button] setToolTip:text];
}
- (void)menu {
    status = [[NSStatusBar systemStatusBar] statusItemWithLength:NSVariableStatusItemLength];
    NSMenu *menu = [[NSMenu alloc] initWithTitle:@"Pip Desktop"];
    [menu setAutoenablesItems:NO];
    note = addItem(menu,@"Ready",nil,NULL,@"");
    [note setEnabled:NO];
    [menu addItem:[NSMenuItem separatorItem]];
    addItem(menu,@"Settings and pause…",self,@selector(open:),@",");
    addItem(menu,@"Privacy…",self,@selector(openPrivacy:),@"");
    pauseItem = addItem(menu,@"Snooze 5 minutes",self,@selector(snooze:),@"");
    [pauseItem setEnabled:NO];
    [menu addItem:[NSMenuItem separatorItem]];
    addItem(menu,@"Quit Pip",self,@selector(quit:),@"q");
    [status setMenu:menu];
    [self status:@"Ready"];
}
- (void)buildPanel {
    settings = [[NSWindow alloc] initWithContentRect:NSMakeRect(0,0,392,538)
        styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
    [settings setReleasedWhenClosed:NO];
    [settings setTitle:@"Pip Desktop"];
    [settings setDelegate:self];
    [settings center];
    NSView *body = [settings contentView];
    NSImageView *logo = [[NSImageView alloc] initWithFrame:NSMakeRect(17,454,70,70)];
    [logo setImage:[[NSImage alloc] initWithContentsOfFile:resource(@"Pip",@"icns")]];
    [logo setImageScaling:NSImageScaleProportionallyUpOrDown];
    [body addSubview:logo];
    label(body,@"Pip",NSMakeRect(97,484,145,33),28,YES);
    [label(body,@"Local focus timer for Brave and Chrome",NSMakeRect(98,461,289,21),12,NO)
        setTextColor:[NSColor secondaryLabelColor]];
    privacyLink = [NSButton buttonWithTitle:@"Privacy" target:self action:@selector(switchPage:)];
    [privacyLink setFrame:NSMakeRect(270,485,104,32)];
    [body addSubview:privacyLink];
    timerPage = [[NSView alloc] initWithFrame:NSMakeRect(0,0,392,450)];
    privacyPage = [[NSView alloc] initWithFrame:NSMakeRect(0,0,392,450)];
    [body addSubview:timerPage];
    [body addSubview:privacyPage];
    body = timerPage;
    label(body,@"Time on feed",NSMakeRect(25,411,178,24),15,YES);
    interval = [[NSPopUpButton alloc] initWithFrame:NSMakeRect(210,407,160,32) pullsDown:NO];
    [interval addItemsWithTitles:@[@"15 seconds",@"30 seconds",@"1 minute",@"2 minutes",@"5 minutes",@"10 minutes",@"15 minutes"]];
    [body addSubview:interval];
    mode = [NSSegmentedControl segmentedControlWithLabels:@[@"Nudge only",@"Close tab"]
        trackingMode:NSSegmentSwitchTrackingSelectOne target:self action:@selector(update:)];
    [mode setFrame:NSMakeRect(23,364,346,33)];
    [body addSubview:mode];
    label(body,@"Watch these feeds",NSMakeRect(25,318,300,29),16,YES);
    NSArray *names = @[@"Instagram",@"TikTok",@"YouTube Shorts",@"Reddit",@"X"];
    switches = [NSMutableArray new];
    for (int i=0;i<5;i++) {
        NSButton *box = [NSButton checkboxWithTitle:[names objectAtIndex:i] target:self action:@selector(update:)];
        [box setFrame:NSMakeRect(26,285-i*32,307,25)];
        [box setFont:[NSFont systemFontOfSize:14]];
        [switches addObject:box];
        [body addSubview:box];
    }
    help = label(body,@"",NSMakeRect(25,66,346,72),13,NO);
    [help setTextColor:[NSColor secondaryLabelColor]];
    NSButton *quit = [NSButton buttonWithTitle:@"Quit" target:self action:@selector(quit:)];
    [quit setFrame:NSMakeRect(18,17,94,36)];
    [body addSubview:quit];
    start = [NSButton buttonWithTitle:@"Start Pip" target:self action:@selector(start:)];
    [start setFrame:NSMakeRect(129,17,243,36)];
    [body addSubview:start];

    body = privacyPage;
    privacyTitle = label(body,@"",NSMakeRect(24,405,346,33),21,YES);
    label(body,@"While the timer runs, Pip checks the active tab’s address in Brave and Chrome, even on other sites, to spot the feeds you chose.",
        NSMakeRect(25,335,346,66),13,NO);
    label(body,@"Only on this Mac",NSMakeRect(25,305,346,25),15,YES);
    label(body,@"Pip doesn’t save or send addresses, read posts or take screenshots. It remembers your settings, not your browsing history.",
        NSMakeRect(25,241,346,63),13,NO);
    regularTitle = label(body,@"Regular windows by default",NSMakeRect(25,206,346,27),15,YES);
    includePrivate = [NSButton checkboxWithTitle:@"Include private and unknown windows"
        target:self action:@selector(update:)];
    [includePrivate setFrame:NSMakeRect(25,206,346,27)];
    [body addSubview:includePrivate];
    scopeHelp = label(body,@"",NSMakeRect(25,102,346,103),13,NO);
    saveError = label(body,@"Couldn’t save. Checks are off for now. Retry to replace your previous choice.",NSMakeRect(25,59,346,41),12,YES);
    [saveError setHidden:YES];
    declineButton = [NSButton buttonWithTitle:@"Not now" target:self action:@selector(decide:)];
    [declineButton setFrame:NSMakeRect(17,17,177,36)];
    [body addSubview:declineButton];
    acceptButton = [NSButton buttonWithTitle:@"Allow checks" target:self action:@selector(decide:)];
    [acceptButton setFrame:NSMakeRect(197,17,177,36)];
    [body addSubview:acceptButton];
}
- (void)makeOverlay {
    overlay = [[NSPanel alloc] initWithContentRect:NSMakeRect(0,0,66,44)
        styleMask:NSWindowStyleMaskNonactivatingPanel backing:NSBackingStoreBuffered defer:NO];
    [overlay setHasShadow:NO];
    [overlay setBackgroundColor:[NSColor clearColor]];
    [overlay setOpaque:NO];
    [overlay setLevel:NSFloatingWindowLevel];
    [overlay setHidesOnDeactivate:NO];
    [overlay setIgnoresMouseEvents:YES];
    [overlay setCollectionBehavior:NSWindowCollectionBehaviorCanJoinAllSpaces | NSWindowCollectionBehaviorIgnoresCycle];
    bird = [[PipBird alloc] initWithFrame:NSMakeRect(22,0,44,44)];
    bird->sheet = [[NSImage alloc] initWithContentsOfFile:resource(@"walk",@"png")];
    bird->mirrored = [[NSImage alloc] initWithContentsOfFile:resource(@"return",@"png")];
    [[overlay contentView] addSubview:bird];
    digit = [NSTextField labelWithString:@"8"];
    [digit setFrame:NSMakeRect(1,13,19,18)];
    [digit setFont:[NSFont boldSystemFontOfSize:13]];
    [digit setAlignment:NSTextAlignmentCenter];
    [digit setDrawsBackground:YES];
    [digit setTextColor:[NSColor whiteColor]];
    [[overlay contentView] addSubview:digit];
}
- (void)update:(id)sender {
    int selected = 0;
    for (int i=0;i<5;i++) if ([[switches objectAtIndex:i] state] == NSControlStateValueOn) selected++;
    [start setEnabled:!showingPrivacy && ready && (selected>0 || !enabled(scope))];
    if (showingPrivacy) return;
    if (!ready) {
        [help setStringValue:@"The desktop bundle is incomplete. Please replace it with a fresh copy."];
        return;
    }
    if (!enabled(scope)) {
        [start setTitle:@"Review privacy"];
        [help setStringValue:@"Address checks are off. Nothing is being monitored."];
        return;
    }
    if (!AXIsProcessTrusted()) {
        [start setTitle:@"Allow Accessibility…"];
        [help setStringValue:@"Accessibility lets Pip check the focused address locally and press the tab’s × in Close mode. Allow it in System Settings, then return here."];
        return;
    }
    [start setTitle:started ? @"Resume Pip" : @"Start Pip"];
    if (!selected) [help setStringValue:@"Choose at least one feed to start."];
    else if ([mode selectedSegment]==1) [help setStringValue:@"Closing is for this session only. Save drafts first. Use the Pip menu to snooze, pause or quit."];
    else [help setStringValue:scope == PipAll ?
        @"Your tabs stay open. Private windows included. Use the Pip menu to snooze or pause." :
        @"Your tabs stay open. Use the Pip menu to snooze, pause or change settings."];
}
- (void)showPrivacy:(BOOL)show {
    BOOL first = scope == PipUnset;
    showingPrivacy = show || first;
    [timerPage setHidden:showingPrivacy];
    [privacyPage setHidden:!showingPrivacy];
    [privacyLink setHidden:first];
    [privacyLink setTitle:showingPrivacy ? @"Back" : @"Privacy"];
    [privacyTitle setStringValue:first ? @"Allow local address checks?" : @"Browser access"];
    [regularTitle setHidden:!first];
    [includePrivate setHidden:first];
    [includePrivate setState:scope == PipAll ? NSControlStateValueOn : NSControlStateValueOff];
    [scopeHelp setStringValue:first ?
        @"Pip skips windows it can’t identify. Private window detection isn’t perfect. Pause for sensitive browsing. You can change your choice in Privacy. Allowing checks won’t start the timer." :
        @"Off: skip windows not recognized as regular. Detection isn’t perfect. On: include private and Incognito windows too. Changing access clears the countdown and resets to Nudge only."];
    [saveError setHidden:YES];
    [acceptButton setTitle:enabled(scope) ? @"Save choices" : @"Allow checks"];
    [declineButton setTitle:enabled(scope) ? @"Turn off checks" : @"Not now"];
    [self update:nil];
}
- (void)switchPage:(id)sender {
    if (!monitoring) [self showPrivacy:!showingPrivacy];
}
// No periodic browser or animation work while settings are open. A snooze
// gets a single wakeup; ordinary polling resumes only after it expires.
- (void)schedule:(BOOL)activeFeed {
    double delay = activeFeed ? 0.275 : 0.900;
    BOOL single = snoozed > 0;
    if (monitoring && !single && pollTimer && pollPeriod == delay) return;
    [pollTimer invalidate];
    pollTimer = nil;
    pollPeriod = 0;
    if (!monitoring) return;
    if (single) delay = maxD(0.01, snoozed-now());
    else pollPeriod = delay;
    pollTimer = [NSTimer scheduledTimerWithTimeInterval:delay target:self
        selector:@selector(poll:) userInfo:nil repeats:!single];
}
- (void)clearWalk {
    [frameTimer invalidate];
    frameTimer = nil;
    walking = NO;
    returning = NO;
    shown = 0;
    owner = 0;
    if ([overlay isVisible]) [overlay orderOut:nil];
}
- (void)pause {
    current = nil;
    lastButton = nil;
    [self clearWalk];
}
- (void)open:(id)sender {
    __atomic_add_fetch(&generation,1,__ATOMIC_SEQ_CST);
    monitoring = NO;
    [self schedule:NO];
    [self pause];
    [pauseItem setEnabled:NO];
    [self status:enabled(scope) ? (started ? @"Paused" : @"Ready") : @"Address checks off"];
    for (int i=0;i<5;i++) [[switches objectAtIndex:i] setState:(mask & (1<<i)) ? NSControlStateValueOn : NSControlStateValueOff];
    for (int i=0;i<7;i++) if (seconds==limits[i]) [interval selectItemAtIndex:i];
    [mode setSelectedSegment:closing ? 1 : 0];
    [self showPrivacy:scope == PipUnset];
    [[NSApplication sharedApplication] activateIgnoringOtherApps:YES];
    [settings makeKeyAndOrderFront:nil];
}
- (void)openPrivacy:(id)sender {
    [self open:sender];
    [self showPrivacy:YES];
}
- (void)decide:(id)sender {
    if (!showingPrivacy || monitoring || (sender != acceptButton && sender != declineButton)) return;
    BOOL broader = scope!=PipUnset && [includePrivate state]==NSControlStateValueOn;
    PipScope next = sender==declineButton ? PipOff : (broader ? PipAll : PipRegular);
    if (scope!=next) {
        __atomic_add_fetch(&generation,1,__ATOMIC_SEQ_CST);
        [self pause];
        [sessions removeAllObjects];
        snoozed = 0;
        closing = NO;
        [mode setSelectedSegment:0];
        NSString *choice = next==PipOff ? @"off" : next==PipAll ? @"all" : @"regular";
        [[NSUserDefaults standardUserDefaults] setObject:choice forKey:@"addressChecksV1"];
        scope = readScope()==next ? next : PipUnset;
        [self status:enabled(scope) ? (started ? @"Paused" : @"Ready") : @"Address checks off"];
    }
    [self showPrivacy:NO];
    [saveError setHidden:scope!=PipUnset];
}
- (void)start:(id)sender {
    if (!ready || monitoring || showingPrivacy) return;
    if (!enabled(scope)) { [self showPrivacy:YES]; return; }
    if (!AXIsProcessTrusted()) {
        NSDictionary *opt = @{(__bridge NSString*)kAXTrustedCheckOptionPrompt : @YES};
        AXIsProcessTrustedWithOptions((__bridge CFDictionaryRef)opt);
        [self update:nil];
        return;
    }
    int newMask=0;
    for(int i=0;i<5;i++) if ([[switches objectAtIndex:i] state]==NSControlStateValueOn) newMask |= (1<<i);
    NSInteger index = [interval indexOfSelectedItem];
    if (index<0 || index>6 || !newMask) return;
    BOOL close = [mode selectedSegment]==1;
    if (limits[index]!=seconds || mask!=newMask || close!=closing) [sessions removeAllObjects];
    mask = newMask;
    closing = close;
    seconds = limits[index];
    NSUserDefaults *prefs = [NSUserDefaults standardUserDefaults];
    [prefs setInteger:mask forKey:@"feeds"];
    [prefs setInteger:index forKey:@"index"];
    // Never save authority to close tabs. Forget the old preference on Start.
    [prefs removeObjectForKey:@"close"];
    [settings orderOut:nil];
    __atomic_add_fetch(&generation,1,__ATOMIC_SEQ_CST);
    monitoring = started = YES;
    snoozed = 0;
    [self schedule:YES];
    [pauseItem setTitle:@"Snooze 5 minutes"];
    [pauseItem setEnabled:YES];
    [self status:@"Watching selected feeds"];
}
- (void)snooze:(id)sender {
    if (!monitoring) return;
    __atomic_add_fetch(&generation,1,__ATOMIC_SEQ_CST);
    [sessions removeAllObjects];
    [self pause];
    snoozed = snoozed>now() ? 0 : now()+300;
    [self schedule:YES];
    [pauseItem setTitle:snoozed ? @"End snooze" : @"Snooze 5 minutes"];
    [self status:snoozed ? @"Snoozed" : @"Watching selected feeds"];
}
- (void)quit:(id)sender {
    __atomic_add_fetch(&generation,1,__ATOMIC_SEQ_CST);
    [[NSApplication sharedApplication] terminate:nil];
}
- (BOOL)windowShouldClose:(NSWindow*)sender { [self quit:nil]; return NO; }
- (BOOL)applicationShouldHandleReopen:(NSApplication*)app hasVisibleWindows:(BOOL)visible { [self open:nil]; return YES; }
- (void)applicationDidBecomeActive:(NSNotification*)note { if (!monitoring && settings) [self update:nil]; }
- (void)applicationDidFinishLaunching:(NSNotification*)notification {
    sessions = [NSMutableArray new];
    NSUserDefaults *prefs = [NSUserDefaults standardUserDefaults];
    scope = readScope();
    NSInteger index = [prefs integerForKey:@"index"];
    mask = (int)[prefs integerForKey:@"feeds"];
    if (mask<=0 || mask>=32) mask=1;
    seconds = (index>=0 && index<7) ? limits[index] : 15;
    closing = NO;
    [self menu];
    [self buildPanel];
    [self makeOverlay];
    ready = loadRules() && bird->sheet && bird->mirrored;
    inspectQueue = [NSOperationQueue new];
    [inspectQueue setMaxConcurrentOperationCount:1];
    [self open:nil];
}

// Sampling stays off the AppKit thread. Results are disposable; a pause,
// snooze or a changed tab invalidates an earlier attempt.
- (void)measure:(Request*)q {
    @autoreleasepool {
        q->read = inspect(q->pid, q->previous!=nil, q->scope, &generation, q->generation);
        if (q->previous && canPress(q->previous, q->read) && q->pid == frontBrowser() &&
            now()-q->started<0.72 && __atomic_load_n(&generation,__ATOMIC_SEQ_CST)==q->generation) {
            q->clicked = AXUIElementPerformAction((__bridge AXUIElementRef)q->read->button,
                (__bridge CFStringRef)@"AXPress") == 0;
        }
        [self performSelectorOnMainThread:@selector(result:) withObject:q waitUntilDone:NO];
    }
}
- (void)sample:(pid_t)pid verify:(Reading*)previous {
    if (!monitoring || !enabled(scope)) return;
    Request *q = [Request new];
    q->scope = scope;
    q->pid = pid;
    q->started = now();
    q->generation = __atomic_load_n(&generation,__ATOMIC_SEQ_CST);
    q->previous = previous;
    busy = YES;
    NSInvocationOperation *task = [[NSInvocationOperation alloc] initWithTarget:self
        selector:@selector(measure:) object:q];
    [inspectQueue addOperation:task];
}
- (void)poll:(NSTimer*)timer {
    if (!monitoring || !enabled(scope) || timer != pollTimer) return;
    if (snoozed > 0) {
        if (now() < snoozed) { [self schedule:NO]; return; }
        snoozed = 0;
        [pauseItem setTitle:@"Snooze 5 minutes"];
        [self schedule:YES];
    }
    if (busy || returning) return;
    pid_t front = frontBrowser();
    if (!front || !AXIsProcessTrusted()) {
        [self pause];
        [self schedule:NO];
        [self status:@"Waiting for an accessible Brave or Chrome tab"];
        return;
    }
    [self sample:front verify:nil];
}
- (void)turnBack {
    [digit setHidden:YES];
    retreat = now();
    returning = [overlay isVisible];
    if (!returning) [self clearWalk];
    walking = NO;
    shown = 0;
    current = nil;
    lastButton = nil;
}
- (void)result:(Request*)q {
    busy = NO;
    if (!monitoring || q->generation!=__atomic_load_n(&generation,__ATOMIC_SEQ_CST)) return;
    if (q->previous) {
        [self status:q->clicked ? @"Back to it" : @"Close skipped: tab changed"];
        [self turnBack];
        return;
    }
    double t = now();
    Reading *r = q->read;
    if (!r || t-q->started>1 || frontBrowser()!=q->pid) {
        [self pause];
        [self schedule:NO];
        [self status:@"Waiting for a focused feed"];
        return;
    }
    if (r->privacyBlocked) {
        [self pause];
        [self schedule:NO];
        [self status:@"Window skipped · see Privacy"];
        return;
    }
    Session *session = nil;
    for (NSUInteger i=0;i<sessions.count;i++) {
        Session *item = [sessions objectAtIndex:i];
        if (item->pid==r->pid && same(item->win,r->win) && same(item->tab,r->tab)) { session=item; break; }
    }
    if (session && (session->site!=r->site || t-session->seen>3600)) {
        [sessions removeObject:session];
        session = nil;
    }
    if (r->site < 0 || !(mask & (1<<r->site))) {
        [self pause];
        [self schedule:NO];
        [self status:@"Watching selected feeds"];
        return;
    }
    if (!session) {
        session = [Session new];
        session->pid = r->pid;
        session->win = r->win;
        session->tab = r->tab;
        session->site = r->site;
        if (sessions.count>=128) [sessions removeObjectAtIndex:0];
        [sessions addObject:session];
    }
    session->seen=t;
    if (r->editing) {
        session->draft=YES;
        [self pause];
        [self schedule:NO];
        [self status:@"Editing: paused"];
        return;
    }
    [self schedule:YES];
    BOOL mayClose = closing && r->button && r->count>1 && !session->draft;
    double wall = [NSDate timeIntervalSinceReferenceDate];
    double delta=t-last, wallStep=wall-lastWall;
    BOOL interrupted = delta<0 || delta>1.75 || wallStep < -0.10 || wallStep>1.75 || absD(wallStep-delta)>0.75;
    if (current!=session || interrupted || r->count!=lastTabCount || allowed!=mayClose ||
        ((lastButton || r->button) && !same(lastButton,r->button))) {
        delta=0;
        [self clearWalk];
    }
    current = session;
    lastButton = r->button;
    allowed = mayClose;
    last = t;
    lastWall = wall;
    lastTabCount = r->count;
    session->elapsed=minD(seconds,session->elapsed+delta);
    int left = (int)maxD(1, __builtin_ceil(seconds-session->elapsed));
    NSString *info = [NSString stringWithFormat:@"Pip  %ds",left];
    [[status button] setTitle:info];
    [[status button] setToolTip:mayClose ? @"Close tab" : @"Nudge only"];
    [note setTitle:mayClose ? @"Close tab" : @"Nudge only"];
    if (session->elapsed < seconds-8) { [self clearWalk]; return; }
    if (!walking) {
        since = t;
        shown = 0;
        if (!frameTimer) {
            frameTimer = [NSTimer scheduledTimerWithTimeInterval:0.03 target:self
                selector:@selector(draw:) userInfo:nil repeats:YES];
        }
        [overlay setAlphaValue:0];
    } else shown += delta;
    walking = YES;
    owner = q->pid;
    phase = minD(1,(shown+0.02)/maxD(3.50,seconds-session->elapsed+shown-0.50));
    rate = maxD(0,1-phase)/maxD(0.4,left-0.5);
    NSScreen *primary = [[NSScreen screens] firstObject];
    if (!primary) { [self pause]; return; }
    beginX = r->left+1;
    endX = maxD(beginX,r->x - 22 - 44*0.963 - (mayClose?0:11));
    baseY = primary.frame.origin.y+primary.frame.size.height-r->y-44*0.465;
    [digit setHidden:NO];
    [digit setBackgroundColor:mayClose ? [NSColor colorWithCalibratedRed:.76 green:.24 blue:.15 alpha:1] :
        [NSColor colorWithCalibratedRed:.04 green:.47 blue:.37 alpha:1]];
    [digit setStringValue:mayClose ? [NSString stringWithFormat:@"%d",left] : @"✓"];
    if (![overlay isVisible]) [overlay orderFrontRegardless];
    [self draw:nil];
    if (session->elapsed < seconds || shown < 4) return;
    if (mayClose && (![overlay isVisible] || t-since<3.8 || frontBrowser()!=owner)) {
        [self pause];
        [self status:@"Paused: waiting for a visible warning"];
        return;
    }
    [sessions removeObject:session];
    if (mayClose) {
        [self sample:owner verify:r];
        return;
    }
    [self status:@"Take a break"];
    [self turnBack];
}
- (void)draw:(NSTimer*)timer {
    if (!walking && !returning) return;
    double t=now();
    if (owner!=frontBrowser() || (returning ? t-retreat>1.65 : t-last>1.18)) {
        __atomic_add_fetch(&generation,1,__ATOMIC_SEQ_CST);
        [self pause];
        return;
    }
    double f = returning ? 1-maxD(0,t-retreat-.12)/1.55 : minD(1,phase + minD(.26,t-last)*rate);
    [overlay setFrameOrigin:NSMakePoint(beginX+(endX-beginX)*f,baseY)];
    [overlay setAlphaValue:minD(1, maxD(0,returning ? f*5 : (t-since)*7))];
    bird->frameIndex = (int)((t-since)*12)%8;
    if (!returning && f>.945) bird->frameIndex = !allowed ? 9 : (f>=1 ? 11 : 10);
    bird->away = returning;
    [bird setNeedsDisplay:YES];
}
@end

int main(void) {
    @autoreleasepool {
        NSApplication *app = [NSApplication sharedApplication];
        __attribute__((objc_precise_lifetime)) PipApp *client = [PipApp new];
        [app setDelegate:client];
        [app run];
    }
    return 0;
}
