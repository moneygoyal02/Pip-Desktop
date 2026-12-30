// Copyright (C) 2026 Pip Desktop contributors
// SPDX-License-Identifier: GPL-3.0-only
// This program comes without warranty. See LICENSE for the full terms.

// Local cross-build declarations for public macOS 11+ framework APIs.
// Native Xcode builds use the system headers instead of these declarations.
typedef long NSInteger;
typedef unsigned long NSUInteger;
typedef unsigned short unichar;
typedef unsigned char Boolean;
#if defined(__arm64__) || defined(__aarch64__)
typedef _Bool BOOL;
#else
typedef signed char BOOL;
#endif
#define YES ((BOOL)1)
#define NO ((BOOL)0)
#define nil ((id)0)
#define NULL ((void *)0)
typedef int pid_t;
typedef double CGFloat;
typedef struct CGPoint { double x, y; } CGPoint, NSPoint;
typedef struct CGSize { double width, height; } CGSize, NSSize;
typedef struct CGRect { CGPoint origin; CGSize size; } CGRect, NSRect;
typedef struct _NSRange { NSUInteger location, length; } NSRange;
static inline NSRect NSMakeRect(double x, double y, double w, double h) { return (NSRect){{x,y},{w,h}}; }
static inline NSPoint NSMakePoint(double x,double y) { return (NSPoint){x,y}; }
static inline NSRange NSMakeRange(NSUInteger start, NSUInteger n) { return (NSRange){start,n}; }
#define NSNotFound ((NSUInteger)0x7fffffffffffffffULL)
#define NSASCIIStringEncoding 1
#define NSUTF8StringEncoding 4
#define NSWindowStyleMaskTitled 1
#define NSWindowStyleMaskClosable 2
#define NSWindowStyleMaskNonactivatingPanel 128
#define NSBackingStoreBuffered 2
#define NSFloatingWindowLevel 3
#define NSWindowCollectionBehaviorCanJoinAllSpaces 1
#define NSWindowCollectionBehaviorIgnoresCycle 64
#define NSCompositingOperationSourceOver 2
#define NSControlStateValueOn 1
#define NSControlStateValueOff 0
#define NSSegmentSwitchTrackingSelectOne 0
#define NSTextAlignmentCenter 1
#define NSVariableStatusItemLength -1
#define NSImageScaleProportionallyUpOrDown 3
@class NSString, NSArray, NSColor, NSFont, NSStatusBarButton, NSWindow, NSImage, NSMenu, NSMenuItem, NSNotification;
@protocol NSApplicationDelegate @end
@protocol NSWindowDelegate @end
__attribute__((objc_root_class))
@interface NSObject
+ (instancetype)alloc;
+ (instancetype)new;
+ (Class)class;
- (instancetype)init;
- (BOOL)isKindOfClass:(Class)type;
- (void)performSelectorOnMainThread:(SEL)s withObject:(id)o waitUntilDone:(BOOL)b;
@end
@interface NSString : NSObject
+ (instancetype)stringWithUTF8String:(const char*)text;
+ (instancetype)stringWithFormat:(NSString*)format, ...;
+ (instancetype)stringWithContentsOfFile:(NSString*)p encoding:(NSUInteger)e error:(id*)error;
- (NSUInteger)length;
- (unichar)characterAtIndex:(NSUInteger)i;
- (BOOL)isEqualToString:(NSString*)s;
- (BOOL)hasPrefix:(NSString*)s;
- (BOOL)containsString:(NSString*)s;
- (NSString*)lowercaseString;
- (NSString*)substringToIndex:(NSUInteger)n;
- (BOOL)canBeConvertedToEncoding:(NSUInteger)e;
- (NSArray*)componentsSeparatedByString:(NSString*)string;
@end
@interface NSArray : NSObject
+ (id)arrayWithObjects:(const id[])objects count:(NSUInteger)n;
- (id)objectAtIndex:(NSUInteger)idx;
- (id)firstObject;
- (NSUInteger)count;
- (BOOL)containsObject:(id)obj;
@end
@interface NSMutableArray : NSArray
- (void)addObject:(id)item;
- (void)removeObjectAtIndex:(NSUInteger)i;
- (void)removeObject:(id)o;
- (void)removeAllObjects;
@end
@interface NSDictionary : NSObject
+ (id)dictionaryWithObjects:(const id[])objs forKeys:(const id[])keys count:(NSUInteger)n;
@end
@interface NSNumber : NSObject
+ (NSNumber*)numberWithBool:(BOOL)b;
- (BOOL)boolValue;
@end
@interface NSBundle : NSObject
+ (instancetype)mainBundle;
- (id)objectForInfoDictionaryKey:(NSString*)key;
- (NSString*)pathForResource:(NSString*)file ofType:(NSString*)ext;
@end
@interface NSRegularExpression : NSObject
+ (instancetype)regularExpressionWithPattern:(NSString*)pattern options:(NSUInteger)opts error:(id*)error;
- (NSUInteger)numberOfMatchesInString:(NSString*)s options:(NSUInteger)o range:(NSRange)r;
@end
@interface NSDate : NSObject
+ (double)timeIntervalSinceReferenceDate;
@end
@interface NSProcessInfo : NSObject
+ (instancetype)processInfo;
- (double)systemUptime;
@end
@interface NSUserDefaults : NSObject
+ (instancetype)standardUserDefaults;
- (id)objectForKey:(NSString*)s;
- (void)setObject:(id)obj forKey:(NSString*)s;
- (NSInteger)integerForKey:(NSString*)s;
- (BOOL)boolForKey:(NSString*)s;
- (void)setInteger:(NSInteger)n forKey:(NSString*)key;
- (void)removeObjectForKey:(NSString*)key;
@end
@interface NSTimer : NSObject
- (void)invalidate;
+ (instancetype)scheduledTimerWithTimeInterval:(double)n target:(id)t selector:(SEL)sel userInfo:(id)data repeats:(BOOL)yes;
@end
@interface NSOperation : NSObject @end
@interface NSInvocationOperation : NSOperation
- (instancetype)initWithTarget:(id)target selector:(SEL)sel object:(id)object;
@end
@interface NSOperationQueue : NSObject
- (void)setMaxConcurrentOperationCount:(NSInteger)count;
- (void)addOperation:(NSOperation*)operation;
@end
@interface NSRunningApplication : NSObject
- (pid_t)processIdentifier;
- (NSString*)bundleIdentifier;
@end
@interface NSWorkspace : NSObject
+ (instancetype)sharedWorkspace;
- (NSRunningApplication*)frontmostApplication;
@end
@interface NSApplication : NSObject
+ (instancetype)sharedApplication;
- (void)setDelegate:(id)d;
- (void)activateIgnoringOtherApps:(BOOL)flag;
- (void)terminate:(id)s;
- (void)run;
@end
@interface NSColor : NSObject
+ (instancetype)clearColor;
+ (instancetype)whiteColor;
+ (instancetype)secondaryLabelColor;
+ (instancetype)colorWithCalibratedRed:(double)r green:(double)g blue:(double)b alpha:(double)a;
@end
@interface NSFont : NSObject
+ (instancetype)systemFontOfSize:(double)n;
+ (instancetype)boldSystemFontOfSize:(double)n;
@end
@interface NSView : NSObject
- (instancetype)initWithFrame:(NSRect)rect;
- (NSRect)bounds;
- (void)setFrame:(NSRect)rect;
- (void)addSubview:(NSView*)view;
- (void)setHidden:(BOOL)b;
- (void)setNeedsDisplay:(BOOL)b;
- (void)setToolTip:(NSString*)s;
@end
@interface NSControl : NSView
- (void)setFont:(NSFont*)font;
- (void)setTarget:(id)t;
- (void)setAction:(SEL)s;
- (void)setEnabled:(BOOL)b;
- (void)setStringValue:(NSString*)s;
- (void)setAlignment:(NSInteger)n;
@end
@interface NSTextField : NSControl
+ (instancetype)labelWithString:(NSString*)s;
+ (instancetype)wrappingLabelWithString:(NSString*)s;
- (void)setTextColor:(NSColor*)c;
- (void)setDrawsBackground:(BOOL)b;
- (void)setBackgroundColor:(NSColor*)c;
@end
@interface NSButton : NSControl
+ (instancetype)buttonWithTitle:(NSString*)t target:(id)obj action:(SEL)sel;
+ (instancetype)checkboxWithTitle:(NSString*)t target:(id)obj action:(SEL)sel;
- (void)setTitle:(NSString*)s;
- (void)setState:(NSInteger)state;
- (NSInteger)state;
- (void)setKeyEquivalent:(NSString*)s;
@end
@interface NSPopUpButton : NSButton
- (instancetype)initWithFrame:(NSRect)r pullsDown:(BOOL)flag;
- (void)addItemsWithTitles:(NSArray*)items;
- (void)selectItemAtIndex:(NSInteger)n;
- (NSInteger)indexOfSelectedItem;
@end
@interface NSSegmentedControl : NSControl
+ (instancetype)segmentedControlWithLabels:(NSArray*)a trackingMode:(NSInteger)mode target:(id)t action:(SEL)s;
- (void)setSelectedSegment:(NSInteger)n;
- (NSInteger)selectedSegment;
@end
@interface NSAlert : NSObject
- (void)setMessageText:(NSString*)s;
- (void)setInformativeText:(NSString*)s;
- (void)setAccessoryView:(NSView*)v;
- (NSButton*)addButtonWithTitle:(NSString*)s;
- (NSInteger)runModal;
@end
@interface NSScrollView : NSView
- (void)setHasVerticalScroller:(BOOL)b;
- (void)setDocumentView:(NSView*)v;
@end
@interface NSTextView : NSView
- (void)setEditable:(BOOL)b;
- (void)setSelectable:(BOOL)b;
- (void)setVerticallyResizable:(BOOL)b;
- (void)setHorizontallyResizable:(BOOL)b;
- (void)setString:(NSString*)text;
@end
@interface NSImage : NSObject
- (instancetype)initWithContentsOfFile:(NSString*)name;
- (NSSize)size;
- (void)drawInRect:(NSRect)r fromRect:(NSRect)f operation:(NSInteger)o fraction:(CGFloat)alpha;
@end
@interface NSImageView : NSControl
- (void)setImage:(NSImage*)image;
- (void)setImageScaling:(NSUInteger)scaling;
@end
@interface NSScreen : NSObject
+ (NSArray*)screens;
- (NSRect)frame;
- (NSRect)visibleFrame;
@end
@interface NSWindow : NSObject
- (instancetype)initWithContentRect:(NSRect)rect styleMask:(NSUInteger)m backing:(NSUInteger)b defer:(BOOL)defer;
- (void)setTitle:(NSString*)title;
- (void)setReleasedWhenClosed:(BOOL)b;
- (void)setDelegate:(id)d;
- (NSView*)contentView;
- (void)setContentView:(NSView*)view;
- (void)center;
- (void)makeKeyAndOrderFront:(id)s;
- (void)setFrameOrigin:(NSPoint)p;
- (void)orderOut:(id)sender;
- (void)orderFrontRegardless;
- (void)setLevel:(NSInteger)n;
- (void)setOpaque:(BOOL)b;
- (void)setHasShadow:(BOOL)b;
- (void)setHidesOnDeactivate:(BOOL)b;
- (void)setBackgroundColor:(NSColor*)c;
- (void)setIgnoresMouseEvents:(BOOL)b;
- (void)setCollectionBehavior:(NSUInteger)behavior;
- (BOOL)isVisible;
- (void)setAlphaValue:(CGFloat)number;
@end
@interface NSPanel : NSWindow @end
@interface NSMenu : NSObject
- (instancetype)initWithTitle:(NSString*)title;
- (void)addItem:(NSMenuItem*)i;
- (void)setAutoenablesItems:(BOOL)b;
@end
@interface NSMenuItem : NSObject
- (instancetype)initWithTitle:(NSString*)s action:(SEL)action keyEquivalent:(NSString*)k;
+ (instancetype)separatorItem;
- (void)setTarget:(id)t;
- (void)setTitle:(NSString*)t;
- (void)setEnabled:(BOOL)b;
@end
@interface NSStatusBarButton : NSButton @end
@interface NSStatusItem : NSObject
- (NSStatusBarButton*)button;
- (void)setMenu:(NSMenu*)m;
@end
@interface NSStatusBar : NSObject
+ (instancetype)systemStatusBar;
- (NSStatusItem*)statusItemWithLength:(CGFloat)len;
@end
typedef const void *CFTypeRef;
typedef const void *CFStringRef;
typedef const void *CFDictionaryRef;
typedef unsigned long CFTypeID;
typedef const struct __AXUIElement *AXUIElementRef;
typedef const struct __AXValue *AXValueRef;
#define kAXValueCGPointType 1
#define kAXValueCGSizeType 2
extern CFTypeID CFGetTypeID(CFTypeRef f);
extern Boolean CFEqual(CFTypeRef a,CFTypeRef b);
extern Boolean AXIsProcessTrusted(void);
extern Boolean AXIsProcessTrustedWithOptions(CFDictionaryRef opt);
extern CFStringRef const kAXTrustedCheckOptionPrompt;
extern AXUIElementRef AXUIElementCreateApplication(pid_t pid);
extern CFTypeID AXUIElementGetTypeID(void);
extern CFTypeID AXValueGetTypeID(void);
extern Boolean AXValueGetValue(AXValueRef v, int type, void* result);
extern int AXUIElementSetMessagingTimeout(AXUIElementRef el, float t);
extern int AXUIElementCopyAttributeValue(AXUIElementRef el, CFStringRef key, CFTypeRef* result);
extern int AXUIElementIsAttributeSettable(AXUIElementRef el, CFStringRef key, Boolean* yes);
extern int AXUIElementPerformAction(AXUIElementRef el, CFStringRef action);
