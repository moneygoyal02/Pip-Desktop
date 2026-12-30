// Copyright (C) 2026 Pip Desktop contributors
// SPDX-License-Identifier: GPL-3.0-only
// This program comes without warranty. See LICENSE for the full terms.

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
    NSUInteger end = 0;
    for (; end<url.length; end++) {
        unichar c = [url characterAtIndex:end];
        if (c=='?' || c=='#') break;
        if (end>=512 || c<33 || c>126 || c=='\\') return -1;
    }
    if (!end) return -1;
    NSString *path = end==url.length ? url : [url substringToIndex:end];
    NSRange span = NSMakeRange(0,end);
    // The final expression is only a secondary filter on an Instagram match.
    for (NSUInteger i=0; i<(viewerOnly ? 1 : 5); i++) {
        NSRegularExpression *rule = [rules objectAtIndex:i];
        if (![rule numberOfMatchesInString:path options:0 range:span]) continue;
        if (viewerOnly && ![[rules objectAtIndex:5] numberOfMatchesInString:path options:0 range:span]) return -1;
        return (int)i;
    }
    return -1;
}
static BOOL loadRules(NSString *source) {
    if (!source) return NO;
    NSMutableArray *out = [NSMutableArray new];
    NSString *text = [NSString stringWithContentsOfFile:source encoding:NSUTF8StringEncoding error:NULL];
    NSArray *lines = [text componentsSeparatedByString:@"\n"];
    for (NSUInteger i=0;i<lines.count;i++) {
        NSString *line = [lines objectAtIndex:i];
        if (!line.length) continue;
        NSRegularExpression *expression = [NSRegularExpression regularExpressionWithPattern:line options:0 error:NULL];
        if (!expression) return NO;
        [out addObject:expression];
    }
    rules = out;
    return rules.count == 6;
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
    id win, tab, button, peer;
    CGRect peerBox;
    NSString *address;
    double x, y, left;
    BOOL editing, privacyBlocked, webDialog;
}
@end
@implementation Reading @end

static BOOL samePeerBox(CGRect a, CGRect b) {
    return absD(a.origin.x-b.origin.x)<=1 && absD(a.origin.y-b.origin.y)<=1 && absD(a.size.width-b.size.width)<=1;
}
static BOOL validPeer(id peer, id selected, CGRect selection, CGRect *box) {
    if (!node(peer) || same(peer,selected) || !flag(peer,@"AXEnabled") || flag(peer,@"AXSelected") ||
        flag(peer,@"AXValue") || !bounds(peer,box)) return NO;
    return box->size.width>=15 && box->size.width<=800 && box->size.height>=5 && box->size.height<=76 &&
        absD(box->origin.y-selection.origin.y)<=16 && absD(box->origin.x-selection.origin.x)>5;
}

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
        // Some text editors expose a group, not a text field. Ask for role
        // metadata and writability, never for the value of an editor.
        if (depth==0 && (node(getAttr(f,@"AXEditableAncestor")) || flag(f,@"AXEditable"))) input=YES;
        if ([role isEqualToString:@"AXWebArea"]) return input ? 1 : 0;
        if (!role || [role isEqualToString:@"AXWindow"] || [role isEqualToString:@"AXToolbar"] ||
            [role isEqualToString:@"AXMenu"] || [role isEqualToString:@"AXMenuItem"] ||
            [role isEqualToString:@"AXPopover"] || [role isEqualToString:@"AXAlert"] ||
            [role isEqualToString:@"AXTabGroup"] || [role isEqualToString:@"AXSheet"]) return -1;
        if (!input && [role isEqualToString:@"AXGroup"]) {
            Boolean editable = 0;
            if (AXUIElementIsAttributeSettable((__bridge AXUIElementRef)f,(__bridge CFStringRef)@"AXValue",&editable)==0 && editable) input=YES;
        }
        NSString *subrole = getAttr(f,@"AXSubrole");
        if ([subrole isEqualToString:@"AXAlertDialog"] || [subrole isEqualToString:@"AXSystemDialog"] ||
            [subrole isEqualToString:@"AXApplicationAlertDialog"]) return -1;
        if ([subrole isEqualToString:@"AXDialog"]) {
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
static Reading *inspect(pid_t process, BOOL verifying, PipScope scope, int *epoch, int version,
                        int feeds, BOOL seekClose, BOOL hasVisits) {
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
    int site = siteOf(value, webDialog && focus==0);
    if (webDialog && site<0) return nil;
    BOOL watched = site>=0 && (feeds & (1<<site));
    if (!watched && !hasVisits && !verifying) {
        Reading *idle = [Reading new];
        idle->site = -1;
        return idle;
    }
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
    r->site = watched ? site : -1;
    r->editing = focus>0;
    r->x = region.origin.x + region.size.width - 14;
    r->y = region.origin.y + 0.5*region.size.height;
    if (process != frontBrowser() || __atomic_load_n(epoch,__ATOMIC_SEQ_CST)!=version) return nil;
    if (!watched) {
        if (!same(win,getAttr(app,@"AXFocusedWindow")) || flag(scan->field,@"AXFocused") ||
            ![value isEqualToString:getAttr(scan->field,@"AXValue")]) return nil;
        return r;
    }
    // A reminder should not scan for or retain an actionable close control.
    if (!seekClose || r->editing || r->count<=1 || region.size.width<48) return r;
    // A tab in its exit animation can still contribute to the count.
    // Require a distinct, stable native peer before even looking for the button.
    id peer = [tabs objectAtIndex:same([tabs firstObject],selected) ? 1 : 0];
    if (!validPeer(peer,selected,region,&r->peerBox)) return r;
    r->peer = peer;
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
        r->button = item;
        r->x = x;
        r->y = y;
    }
    if (flag(scan->field,@"AXFocused") || process != frontBrowser()) return nil;
    if (verifying) {
        if (!same(win,getAttr(app,@"AXFocusedWindow")) || process != frontBrowser() ||
            __atomic_load_n(epoch,__ATOMIC_SEQ_CST) != version) return nil;
        NSArray *endTabs = getAttr(scan->strip,@"AXTabs");
        CGRect finalBox;
        if (![endTabs isKindOfClass:[NSArray class]] || endTabs.count!=tabs.count ||
            ![endTabs containsObject:peer] || ![endTabs containsObject:selected] ||
            !validPeer(peer,selected,region,&finalBox) || !samePeerBox(r->peerBox,finalBox) ||
            __atomic_load_n(epoch,__ATOMIC_SEQ_CST)!=version) return nil;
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
        same(a->peer,b->peer) && samePeerBox(a->peerBox,b->peerBox) &&
        same(a->tab,b->tab) && same(a->button,b->button) && absD(a->left-b->left)<=2 &&
        absD(a->x-b->x)<=2 && absD(a->y-b->y)<=2;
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

// Keep timing separate from presentation and target verification. The same
// selected tab keeps accruing time if its strip is recreated. An unstable
// target gets a reminder, never an indefinitely postponed or speculative close.
typedef struct {
    double elapsed;
    BOOL draft, attempted;
} VisitState;
typedef struct {
    double last, wall, shown, anchorX, anchorY;
    NSUInteger count;
    int changes, left;
    BOOL warn, restart, close, done;
} TimerState;
static void finishVisitCycle(VisitState *visit, BOOL attempted) {
    visit->elapsed = 0;
    visit->attempted |= attempted;
}
static void advanceTimer(TimerState *state, VisitState *visit, int limit, BOOL sameVisit,
    BOOL buttonChanged, BOOL canClose, NSUInteger count, double x, double y, double t, double wall) {
    double dt = t-state->last, wallStep = wall-state->wall;
    BOOL continuous = sameVisit && dt>=0 && dt<=1.75 && wallStep>=-0.10 && wallStep<=1.75 && absD(wallStep-dt)<=0.75;
    if (!continuous) dt = 0;
    visit->elapsed = minD(limit,visit->elapsed+dt);
    BOOL warn = visit->elapsed >= limit-8;
    BOOL first = !continuous || !state->warn || !warn;
    if (first) state->changes = 0;
    BOOL eligible = canClose && !visit->draft && !visit->attempted && count>1;
    BOOL moved = absD(x-state->anchorX)>2 || absD(y-state->anchorY)>2;
    BOOL changed = !first && state->changes<2 && (eligible!=state->close ||
        (eligible && (buttonChanged || count!=state->count || moved)));
    if (changed) state->changes++;
    state->restart = first || changed;
    if (state->restart) {
        state->shown = 0;
        state->anchorX = x;
        state->anchorY = y;
    } else state->shown += dt;
    state->last = t;
    state->wall = wall;
    state->count = count;
    state->close = eligible && state->changes<2;
    state->left = (int)maxD(1,__builtin_ceil(limit-visit->elapsed));
    state->warn = warn;
    state->done = visit->elapsed>=limit && state->shown>=4;
}

@interface Session : NSObject {
@public
    id tab, win;
    pid_t pid;
    int site;
    VisitState visit;
    double seen;
}
@end
@implementation Session @end
@interface Request : NSObject {
@public
    int generation, feeds;
    BOOL seekClose, hasVisits;
    PipScope scope;
    pid_t pid;
    double started, startedWall;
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
    NSTimer *pollTimer, *frameTimer, *settleTimer;
    Reading *pending;
    NSOperationQueue *inspectQueue;
    double pollPeriod;
    PipBird *bird;
    Session *current;
    id lastButton, lastPeer;
    CGRect lastPeerBox;
    pid_t owner;
    int generation, mask, seconds;
    BOOL monitoring, busy, closing, walking, returning, ready;
    TimerState timing;
    NSString *lastTitle, *lastDetail;
    double snoozed, since, phase, rate, beginX, endX, baseY, retreat;
}
@end

@implementation PipApp
- (void)badge:(NSString *)title detail:(NSString *)detail {
    if (![title isEqualToString:lastTitle]) {
        lastTitle = title;
        [[status button] setTitle:title];
    }
    if (![detail isEqualToString:lastDetail]) {
        lastDetail = detail;
        [note setTitle:detail];
        [[status button] setToolTip:detail];
    }
}
- (void)status:(NSString *)text { [self badge:@"Pip" detail:text]; }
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
    addItem(menu,@"About Pip and license…",self,@selector(about:),@"");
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
    BOOL early = current && seconds-current->visit.elapsed>15;
    double delay = !activeFeed ? 0.900 : (early ? 0.500 : 0.275);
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
    [settleTimer invalidate];
    settleTimer = nil;
    pending = nil;
    [frameTimer invalidate];
    frameTimer = nil;
    walking = NO;
    returning = NO;
    owner = 0;
    if ([overlay isVisible]) [overlay orderOut:nil];
}
- (void)pause {
    current = nil;
    lastButton = lastPeer = nil;
    [self clearWalk];
}
- (void)restartTimers {
    for (NSUInteger i=0; i<sessions.count; i++) {
        Session *item = [sessions objectAtIndex:i];
        item->visit.elapsed = 0;
    }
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
- (void)about:(id)sender {
    // Access to the local terms does not require monitoring or Accessibility.
    if (monitoring || ![settings isVisible]) [self open:sender];
    [[NSApplication sharedApplication] activateIgnoringOtherApps:YES];
    NSString *version = [[NSBundle mainBundle] objectForInfoDictionaryKey:@"PipVersion"];
    NSString *path = resource(@"LICENSE",@"txt");
    NSString *terms = path ? [NSString stringWithContentsOfFile:path encoding:NSUTF8StringEncoding error:NULL] : nil;
    NSAlert *alert = [NSAlert new];
    [alert setMessageText:[NSString stringWithFormat:@"Pip Desktop  ·  %@",version]];
    [alert setInformativeText:@"Copyright © 2026 Pip Desktop contributors.\n"
        @"You may redistribute and modify Pip under version 3 only of the GNU General Public License. "
        @"Pip comes with no warranty."];
    NSScrollView *scroll = [[NSScrollView alloc] initWithFrame:NSMakeRect(0,0,460,250)];
    [scroll setHasVerticalScroller:YES];
    NSTextView *body = [[NSTextView alloc] initWithFrame:NSMakeRect(0,0,438,250)];
    [body setEditable:NO];
    [body setSelectable:YES];
    [body setVerticallyResizable:YES];
    [body setHorizontallyResizable:NO];
    [body setString:terms ?: @"The license file is missing. Obtain the complete bundle from the project."];
    [scroll setDocumentView:body];
    [alert setAccessoryView:scroll];
    [alert addButtonWithTitle:@"Close"];
    [alert runModal];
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
    if (limits[index]!=seconds || mask!=newMask || close!=closing) [self restartTimers];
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
    [self restartTimers];
    [self pause];
    snoozed = snoozed>now() ? 0 : now()+300;
    [self schedule:YES];
    [pauseItem setTitle:snoozed ? @"End snooze" : @"Snooze 5 minutes"];
    [self status:snoozed ? @"Snoozed" : @"Watching selected feeds"];
}
- (void)quit:(id)sender {
    __atomic_add_fetch(&generation,1,__ATOMIC_SEQ_CST);
    monitoring = NO;
    [self schedule:NO];
    [self pause];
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
    ready = loadRules(resource(@"feeds",@"txt")) && bird->sheet && bird->mirrored;
    inspectQueue = [NSOperationQueue new];
    [inspectQueue setMaxConcurrentOperationCount:1];
    [self open:nil];
}

// Sampling stays off the AppKit thread. Results are disposable; a pause,
// snooze or a changed tab invalidates an earlier attempt.
- (void)measure:(Request*)q {
    @autoreleasepool {
        q->read = inspect(q->pid, q->previous!=nil, q->scope, &generation, q->generation,
            q->feeds, q->seekClose, q->hasVisits);
        double age = now()-q->started;
        double wallAge = [NSDate timeIntervalSinceReferenceDate]-q->startedWall;
        if (q->previous && canPress(q->previous, q->read) && q->pid == frontBrowser() &&
            age>=0 && age<0.65 && wallAge>=0 && wallAge<0.65 && absD(age-wallAge)<0.25 &&
            __atomic_load_n(&generation,__ATOMIC_SEQ_CST)==q->generation) {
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
    q->feeds = mask;
    q->hasVisits = sessions.count>0;
    q->seekClose = previous!=nil && closing;
    // No native action is needed until a visit approaches the warning.
    for (NSUInteger i=0; closing && !q->seekClose && i<sessions.count; i++) {
        Session *item = [sessions objectAtIndex:i];
        if ((mask & (1<<item->site)) && !item->visit.draft && !item->visit.attempted &&
            seconds-item->visit.elapsed<=11) q->seekClose=YES;
    }
    q->pid = pid;
    q->started = now();
    q->startedWall = [NSDate timeIntervalSinceReferenceDate];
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
    if (busy || returning || settleTimer) return;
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
    current = nil;
    lastButton = lastPeer = nil;
}
- (void)confirmClose:(NSTimer*)sender {
    if (sender!=settleTimer) return;
    Reading *target = pending;
    settleTimer = nil;
    pending = nil;
    double age = now()-timing.last;
    double wallAge = [NSDate timeIntervalSinceReferenceDate]-timing.wall;
    if (!monitoring || !closing || !enabled(scope) || !current || !target || !walking ||
        ![overlay isVisible] || frontBrowser()!=owner || age<0 || age>=0.7 || wallAge<0 ||
        wallAge>=0.7 || absD(age-wallAge)>=0.25) {
        [self pause];
        [self status:@"Paused: waiting for a visible warning"];
        return;
    }
    finishVisitCycle(&current->visit,YES);
    [self sample:owner verify:target];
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
    if (session && session->site!=r->site) {
        [sessions removeObject:session];
        session = nil;
    } else if (session && t-session->seen>3600) {
        session->visit.elapsed = 0;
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
        if (sessions.count>=128) {
            Session *oldest = nil;
            for (NSUInteger i=0;i<sessions.count;i++) {
                Session *item = [sessions objectAtIndex:i];
                BOOL guarded = item->visit.draft || item->visit.attempted;
                BOOL oldGuard = oldest && (oldest->visit.draft || oldest->visit.attempted);
                if (!oldest || (!guarded && oldGuard) || (guarded==oldGuard && item->seen<oldest->seen)) oldest=item;
            }
            [sessions removeObject:oldest];
        }
        [sessions addObject:session];
    }
    session->seen=t;
    if (r->editing) {
        session->visit.draft=YES;
        [self pause];
        [self schedule:NO];
        [self status:@"Editing: paused"];
        return;
    }
    BOOL buttonChanged = ((lastButton || r->button) && !same(lastButton,r->button)) ||
        ((lastPeer || r->peer) && (!same(lastPeer,r->peer) || !samePeerBox(lastPeerBox,r->peerBox)));
    advanceTimer(&timing,&session->visit,seconds,current==session,buttonChanged,
        closing && r->button,r->count,r->x,r->y,t,[NSDate timeIntervalSinceReferenceDate]);
    current = session;
    lastButton = r->button;
    lastPeer = r->peer;
    lastPeerBox = r->peerBox;
    [self schedule:YES];
    BOOL mayClose = timing.close;
    int left = timing.left;
    NSString *detail = mayClose ? @"Close tab" : !closing ? @"Nudge only" :
        session->visit.draft ? @"Nudge: draft protected" : session->visit.attempted ? @"Nudge: no retry" :
        timing.changes>=2 ? @"Nudge: tab bar changed" : r->count==1 ? @"Nudge: last tab" :
        !timing.warn ? @"Close if safe" : @"Nudge: no safe button";
    [self badge:[NSString stringWithFormat:@"Pip  %ds",left] detail:detail];
    if (timing.restart) [self clearWalk];
    if (!timing.warn) return;
    // Translate the accessibility coordinate to AppKit. Stay within the
    // display holding the tab, even if the window straddles two displays.
    NSArray *screens = [NSScreen screens];
    NSScreen *primary = [screens firstObject];
    if (!primary) { [self pause]; return; }
    double y = primary.frame.origin.y+primary.frame.size.height-r->y;
    BOOL fits = NO;
    for (NSUInteger i=0;i<screens.count;i++) {
        NSScreen *screen = [screens objectAtIndex:i];
        NSRect area = screen.visibleFrame;
        if (r->x >= area.origin.x+65 && r->x+2 <= area.origin.x+area.size.width &&
            y >= area.origin.y+11 && y+11 <= area.origin.y+area.size.height) {
            beginX = maxD(r->left+1,area.origin.x);
            fits = YES;
            break;
        }
    }
    if (!fits) {
        [self pause];
        [self schedule:NO];
        [self status:@"Paused: move the tab fully on screen"];
        return;
    }
    if (!walking) {
        since = t;
        if (!frameTimer) {
            frameTimer = [NSTimer scheduledTimerWithTimeInterval:0.03 target:self
                selector:@selector(draw:) userInfo:nil repeats:YES];
        }
        [overlay setAlphaValue:0];
    }
    walking = YES;
    owner = q->pid;
    phase = minD(1,(timing.shown+0.02)/maxD(3.50,seconds-session->visit.elapsed+timing.shown-0.50));
    rate = maxD(0,1-phase)/maxD(0.4,left-0.5);
    endX = maxD(beginX,r->x-22-44*0.963-(mayClose?0:11));
    baseY = y-44*0.465;
    [digit setHidden:NO];
    [digit setBackgroundColor:mayClose ? [NSColor colorWithCalibratedRed:.76 green:.24 blue:.15 alpha:1] :
        [NSColor colorWithCalibratedRed:.04 green:.47 blue:.37 alpha:1]];
    [digit setStringValue:mayClose ? [NSString stringWithFormat:@"%d",left] : @"✓"];
    if (![overlay isVisible]) [overlay orderFrontRegardless];
    [self draw:nil];
    if (!walking || !timing.done) return;
    if (mayClose && (![overlay isVisible] || t-since<3.8 || frontBrowser()!=owner)) {
        [self pause];
        [self status:@"Paused: waiting for a visible warning"];
        return;
    }
    if (mayClose) {
        // Give disappearing sibling tabs time to leave the accessibility tree.
        // Pause, snooze, lost focus and shutdown all revoke the pending check.
        pending = r;
        settleTimer = [NSTimer scheduledTimerWithTimeInterval:0.4 target:self
            selector:@selector(confirmClose:) userInfo:nil repeats:NO];
        return;
    }
    finishVisitCycle(&session->visit,NO);
    if (!session->visit.draft && !session->visit.attempted) [sessions removeObject:session];
    [self status:@"Take a break"];
    [self turnBack];
}
- (void)draw:(NSTimer*)timer {
    if (!walking && !returning) return;
    double t=now();
    if (owner!=frontBrowser() || (returning ? t-retreat>1.65 : t-timing.last>1.18)) {
        __atomic_add_fetch(&generation,1,__ATOMIC_SEQ_CST);
        [self pause];
        return;
    }
    double f = returning ? 1-maxD(0,t-retreat-.12)/1.55 : minD(1,phase + minD(.26,t-timing.last)*rate);
    [overlay setFrameOrigin:NSMakePoint(beginX+(endX-beginX)*f,baseY)];
    [overlay setAlphaValue:minD(1, maxD(0,returning ? f*5 : (t-since)*7))];
    bird->frameIndex = (int)((t-since)*12)%8;
    if (!returning && f>.945) bird->frameIndex = !timing.close ? 9 : (f>=1 ? 11 : 10);
    bird->away = returning;
    [bird setNeedsDisplay:YES];
}
@end

#ifndef PIP_NATIVE_CHECKS
int main(void) {
    @autoreleasepool {
        NSApplication *app = [NSApplication sharedApplication];
        __attribute__((objc_precise_lifetime)) PipApp *client = [PipApp new];
        [app setDelegate:client];
        [app run];
    }
    return 0;
}
#endif
