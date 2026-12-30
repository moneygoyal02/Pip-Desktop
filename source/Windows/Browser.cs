using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;

namespace PipDesktop {
    internal sealed class Snapshot {
        internal IntPtr Window;
        internal int Site, Count;
        internal double X, Y, Right, Scale;
        internal string Key, Button, Address;
        internal bool Editing, PrivacyBlocked, WebDialog;
        internal Func<Func<bool>,bool> Press;
        internal bool Identified {
            get {
                return Window != IntPtr.Zero && Count > 1 && !Editing && Site >= 0 &&
                    !String.IsNullOrEmpty(Key) && !String.IsNullOrEmpty(Button) &&
                    !String.IsNullOrEmpty(Address);
            }
        }
        internal bool Usable { get { return Press != null && Identified; } }
        internal bool SameIdentity(Snapshot b) {
            return b != null && Identified && b.Identified && Window == b.Window && Count == b.Count &&
                WebDialog == b.WebDialog && Site == b.Site && Address == b.Address &&
                Feeds.Which(Address, WebDialog) == Site && Key == b.Key &&
                Button == b.Button && Math.Abs(X - b.X) <= 2 && Math.Abs(Y - b.Y) <= 2;
        }
        internal bool SameTarget(Snapshot b) {
            return Press != null && b != null && b.Press != null && SameIdentity(b);
        }
    }

    // Read only the native toolbar edit (never page fields or document text),
    // the horizontal tab strip, and role metadata for the focused control.
    // All UIAutomation work runs off the presentation thread.
    internal static class Browser {
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr w);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr w, uint command);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr w, StringBuilder s, int n);
        static readonly PropertyCondition TabFilter = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem);
        static readonly PropertyCondition ButtonFilter = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);

        static string KeyOf(AutomationElement node) {
            int[] id = node.GetRuntimeId();
            if (id == null || id.Length == 0) throw new InvalidOperationException();
            return String.Join(":", id.Select(k => k.ToString(CultureInfo.InvariantCulture)));
        }
        internal static bool Active(IntPtr h) {
            return h != IntPtr.Zero && h == GetForegroundWindow() && !IsIconic(h) && IsWindowVisible(h);
        }
        sealed class Shell {
            internal int Pid;
            internal double Scale;
            internal IntPtr Window;
            internal Rect Bounds;
            internal AutomationElement Bar, Strip, Omnibox;
            internal ClassicChrome Classic;
            internal bool Chrome, Regular, PrivateIndicator;
            internal bool Covers(Access scope) {
                return Classic == null ? Privacy.Covers(scope, Regular, PrivateIndicator) :
                    Privacy.Covers(scope, Classic.Regular, Classic.PrivateIndicator);
            }
            internal long Created;
            internal bool Good { get { return Bar != null && Strip != null && Omnibox != null; } }
            internal void Discover(AutomationElement node, int level, bool inToolbar, ref int budget) {
                if ((Good && !inToolbar) || level > 14 || --budget < 0) return;
                var props = node.Current;
                var kind = props.ControlType;
                // Never infer a regular window from the absence of an Incognito
                // label. Inspect only known native toolbar controls, not a title,
                // web document, tab name or the address value itself.
                if (kind == ControlType.Button) {
                    if (!inToolbar || props.ProcessId != Pid || props.IsOffscreen) return;
                    string type = props.ClassName;
                    if (!Chrome && type == "BraveRewardsActionView") Regular = true;
                    if (type.EndsWith("AvatarToolbarButton", StringComparison.Ordinal)) {
                        string label = props.Name;
                        if (Chrome && label == "You") Regular = true;
                        if (Privacy.PrivateLabel(label)) PrivateIndicator = true;
                    }
                    return;
                }
                if (kind == ControlType.Document || kind == ControlType.TitleBar ||
                    kind == ControlType.Text || kind == ControlType.Menu || kind == ControlType.MenuBar ||
                    (kind == ControlType.Window && level > 0) || props.ProcessId != Pid || props.IsOffscreen) return;
                var box = props.BoundingRectangle;
                if (!box.IsEmpty && box.Top > Bounds.Top + 136 * Scale) return;
                if (kind == ControlType.ToolBar) {
                    if (!props.ClassName.EndsWith("ToolbarView", StringComparison.Ordinal)) return;
                    inToolbar = true;
                }
                if (kind == ControlType.Edit) {
                    if (inToolbar && props.ClassName.EndsWith("OmniboxViewViews", StringComparison.Ordinal) &&
                        !box.IsEmpty && box.Width >= 55 * Scale) Omnibox = node;
                    return;
                }
                if (kind == ControlType.Tab) {
                    if (!inToolbar && props.ClassName.Contains("Tab") && !box.IsEmpty &&
                        box.Top < Bounds.Top + 62 * Scale && box.Height < 76 * Scale) Strip = node;
                    return;
                }
                foreach (AutomationElement child in node.FindAll(TreeScope.Children, System.Windows.Automation.Condition.TrueCondition)) {
                    Discover(child, level + 1, inToolbar, ref budget);
                    if ((Good && !inToolbar) || budget <= 0) break;
                }
            }
        }
        static Shell cached;
        static Shell GetShell(IntPtr w, bool fresh) {
            if (w == IntPtr.Zero || !Active(w) || GetWindow(w, 4) != IntPtr.Zero) return null;
            uint owner;
            GetWindowThreadProcessId(w, out owner);
            long stamp = Stopwatch.GetTimestamp();
            if (!fresh && cached != null && cached.Window == w && cached.Pid == owner &&
                stamp - cached.Created < 20 * Stopwatch.Frequency) return cached;
            cached = null;
            var cn = new StringBuilder(100);
            GetClassName(w, cn, cn.Capacity);
            if (cn.ToString() != "Chrome_WidgetWin_1") return null;
            bool chrome;
            using (var process = Process.GetProcessById((int)owner)) {
                chrome = process.ProcessName == "chrome";
                if (process.ProcessName != "brave" && !chrome) return null;
            }
            var root = AutomationElement.FromHandle(w);
            var box = root.Current.BoundingRectangle;
            if (box.IsEmpty || box.Width < 300 || root.Current.ProcessId != owner || root.Current.IsOffscreen) return null;
            var result = new Shell { Window = w, Pid = (int)owner, Scale = Math.Max(1, GetDpiForWindow(w)/96.0),
                Bounds = box, Bar = root, Created = stamp, Chrome = chrome };
            if (chrome && root.Current.ControlType == ControlType.Pane) {
                result.Classic = new ClassicChrome(w, box.Top, result.Scale);
                if (!result.Classic.Ready) return null;
                cached = result;
                return result;
            }
            int budget = 150;
            result.Discover(root, 0, false, ref budget);
            if (!result.Good || budget <= 0) return null;
            cached = result;
            return result;
        }
        // Return 1 for an apparent editor, 0 for web content and -1 if unsure.
        static int Focus(Shell shell, out bool webDialog) {
            webDialog = false;
            if (!Active(shell.Window)) return -1;
            var item = AutomationElement.FocusedElement;
            if (item == null || item.Current.ProcessId != shell.Pid) return -1;
            bool editing = false;
            for (int i = 0; item != null && i < 24; i++) {
                var prop = item.Current;
                var k = prop.ControlType;
                if (webDialog && prop.ProcessId != shell.Pid) return -1;
                if (k == ControlType.Document) return editing ? 1 : 0;
                // Brave exposes an HTML dialog as a Window with no native
                // handle. Require a web Document above it, then a Story URL.
                // Never cross a real window, a second dialog or a process boundary.
                if (k == ControlType.Window) {
                    if (webDialog || prop.NativeWindowHandle != 0 || prop.FrameworkId != "Chrome" ||
                        prop.ProcessId != shell.Pid) return -1;
                    webDialog = true;
                }
                if (k == ControlType.Menu || k == ControlType.TabItem ||
                    k == ControlType.MenuItem || k == ControlType.TitleBar ||
                    k == ControlType.ToolBar) return -1;
                if (k == ControlType.Edit || k == ControlType.ComboBox || prop.IsPassword) editing = true;
                if (String.Equals(prop.ClassName, "Chrome_RenderWidgetHostHWND", StringComparison.Ordinal))
                    return webDialog ? -1 : (editing ? 1 : 0);
                item = TreeWalker.ControlViewWalker.GetParent(item);
            }
            return -1;
        }
        static bool SameContentFocus(Shell shell, bool webDialog) {
            bool currentDialog;
            return Focus(shell, out currentDialog) == 0 && currentDialog == webDialog;
        }
        // Ask for the selected tab in one native call when available. Avoid
        // requesting the state of every tab for every active timer sample.
        static AutomationElement SelectedTab(AutomationElement strip, out int count) {
            var items = strip.FindAll(TreeScope.Children, TabFilter);
            count = items.Count;
            if (count < 1 || count > 250) return null;
            object pattern;
            if (strip.TryGetCurrentPattern(SelectionPattern.Pattern, out pattern)) {
                var selected = ((SelectionPattern)pattern).Current.GetSelection();
                if (selected == null || selected.Length != 1) return null;
                var hit = selected[0];
                if (hit.Current.ControlType != ControlType.TabItem || !Object.Equals(
                    hit.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty,true), true)) return null;
                var parent = TreeWalker.ControlViewWalker.GetParent(hit);
                if (parent == null || !Automation.Compare(strip, parent)) return null;
                return hit;
            }
            AutomationElement tab = null;
            foreach (AutomationElement item in items) {
                var selected = item.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty, true);
                if (!(selected is bool)) return null;
                if (!(bool)selected) continue;
                if (tab != null) return null;
                tab = item;
            }
            return tab;
        }
        internal static Snapshot Read(bool fresh, Access scope, Func<bool> current) {
            try {
                if (!Privacy.Enabled(scope) || !current()) return null;
                var shell = GetShell(GetForegroundWindow(), fresh);
                if (shell == null || !current() || !Active(shell.Window)) return null;
                if (!shell.Covers(scope)) return new Snapshot { PrivacyBlocked = true, Site = -1 };
                var box = shell.Bar.Current.BoundingRectangle;
                if (box.IsEmpty || Math.Abs(box.Width - shell.Bounds.Width)>1 || shell.Bounds.Top!=box.Top ||
                    shell.Bounds.Left != box.Left || Math.Abs(shell.Scale - Math.Max(1,GetDpiForWindow(shell.Window)/96.0))>0.01) {
                    cached = null;
                    return null;
                }
                bool webDialog;
                int focus = Focus(shell, out webDialog);
                if (focus < 0 || !current()) return null;
                if (shell.Classic != null) {
                    string addr = shell.Classic.Address(shell.Window, current);
                    if (String.IsNullOrEmpty(addr)) return null;
                    int classicSite = Feeds.Which(addr, webDialog);
                    if (webDialog && classicSite < 0) return null;
                    var candidate = shell.Classic.Read(shell.Window,shell.Pid,box,shell.Scale,classicSite,focus>0,addr);
                    if (candidate == null) cached = null;
                    if (candidate == null || !Active(shell.Window)) return null;
                    candidate.WebDialog = webDialog;
                    if (fresh && (!SameContentFocus(shell, webDialog) || shell.Classic.Address(shell.Window, current)!=addr)) return null;
                    return candidate;
                }
                var edit = shell.Omnibox.Current;
                if (edit.HasKeyboardFocus || edit.IsOffscreen || edit.IsPassword || edit.ProcessId != shell.Pid ||
                    !edit.ClassName.EndsWith("OmniboxViewViews", StringComparison.Ordinal)) return null;
                object value;
                if (!shell.Omnibox.TryGetCurrentPattern(ValuePattern.Pattern, out value)) return null;
                if (!Active(shell.Window) || !current()) return null;
                string address = ((ValuePattern)value).Current.Value;
                if (String.IsNullOrEmpty(address)) return null;
                int site = Feeds.Which(address, webDialog);
                if (webDialog && site < 0) return null;
                int count;
                var tab = SelectedTab(shell.Strip, out count);
                if (tab == null || tab.Current.ProcessId != shell.Pid || tab.Current.IsOffscreen) return null;
                double scale = shell.Scale;
                var pos = tab.Current.BoundingRectangle;
                if (pos.IsEmpty || pos.Top > box.Top + 58 * scale || pos.Height > 70 * scale || pos.Width < 15 * scale) return null;
                var snap = new Snapshot {
                    Window = shell.Window, Scale = scale, Count = count, Site = site, Editing = focus > 0,
                    WebDialog = webDialog,
                    Key = shell.Pid + "/" + shell.Window.ToInt64() + "/" + KeyOf(tab),
                    Right = box.Right, X = pos.Right - 13 * scale, Y = pos.Top + pos.Height * 0.5,
                    Button = "", Address = site >= 0 ? address : null
                };
                if (site < 0 || focus > 0) return snap;
                foreach (AutomationElement button in tab.FindAll(TreeScope.Children, ButtonFilter)) {
                    var props = button.Current;
                    if (props.ProcessId != shell.Pid || props.ClassName != "TabCloseButton" || !props.IsEnabled || props.IsOffscreen) continue;
                    Rect bounds = props.BoundingRectangle;
                    if (bounds.IsEmpty || bounds.Width < 5 || bounds.Width > 52 * scale || bounds.Height < 5 || bounds.Height > 52 * scale) continue;
                    double x = bounds.Left + bounds.Width / 2, y = bounds.Top + bounds.Height / 2;
                    if (!pos.Contains(x,y) || x >= box.Right - 78 * scale || y < box.Top || y > box.Top + 72 * scale) continue;
                    if (snap.Button.Length != 0) return null;
                    snap.Button = KeyOf(button);
                    snap.X = x;
                    snap.Y = y;
                    if (pos.Width >= 50 * scale && button.TryGetCurrentPattern(InvokePattern.Pattern, out value)) {
                        var action = value as InvokePattern;
                        if (action != null) snap.Press = delegate(Func<bool> authorized) {
                            if (!authorized()) return false;
                            action.Invoke();
                            return true;
                        };
                    }
                }
                if (!Active(shell.Window) || shell.Omnibox.Current.HasKeyboardFocus) return null;
                if (fresh) {
                    // The user can switch tabs or start typing during an accessibility
                    // scan. Require a consistent address and selected tab at its end.
                    if (!SameContentFocus(shell, webDialog) || !Active(shell.Window) ||
                        !Object.Equals(tab.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty, true), true) ||
                        !shell.Omnibox.TryGetCurrentPattern(ValuePattern.Pattern, out value) ||
                        !Active(shell.Window) || !current() || ((ValuePattern)value).Current.Value != address ||
                        shell.Omnibox.Current.HasKeyboardFocus) return null;
                }
                return snap;
            } catch (Exception) { cached = null; return null; }
        }
        internal static bool PressIfSame(Snapshot before, Access scope, Func<bool> armed) {
            try {
                if (before == null || !before.Usable || !armed() || !Active(before.Window)) return false;
                var timer = Stopwatch.StartNew();
                var after = Read(true, scope, armed);
                if (!before.SameTarget(after) || timer.ElapsedMilliseconds > 600 ||
                    !Active(before.Window) || !armed()) return false;
                // Only the exact same tab's own accessible close control, never
                // the window's X, screen coordinates or a keyboard shortcut.
                return after.Press(armed);
            } catch (Exception) { return false; }
        }
    }
}
