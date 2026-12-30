// Copyright (C) 2026 Pip Desktop contributors
// SPDX-License-Identifier: GPL-3.0-only
// This program comes without warranty. See LICENSE for the full terms.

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
        internal double X, Y, Right, Scale = 1;
        internal string Key, Button, Address, Peer;
        internal bool Editing, PrivacyBlocked, WebDialog;
        internal Func<Func<bool>,bool> Press;
        internal bool Identified {
            get {
                return Window != IntPtr.Zero && Count > 1 && Count <= 250 && !Editing && Site >= 0 &&
                    Scale >= 1 && Scale <= 10 && Math.Abs(X) < 1000000 && Math.Abs(Y) < 1000000 &&
                    Math.Abs(Right) < 1000000 && Key != Button &&
                    !String.IsNullOrEmpty(Key) && !String.IsNullOrEmpty(Button) &&
                    !String.IsNullOrEmpty(Address) && !String.IsNullOrEmpty(Peer);
            }
        }
        internal bool Usable { get { return Press != null && Identified; } }
        internal bool SameIdentity(Snapshot b) {
            return b != null && Identified && b.Identified && Window == b.Window && Count == b.Count &&
                WebDialog == b.WebDialog && Site == b.Site && Address == b.Address &&
                Feeds.Which(Address, WebDialog) == Site && Key == b.Key &&
                Button == b.Button && Peer == b.Peer && Math.Abs(Right - b.Right) <= 2 && Math.Abs(Scale - b.Scale) < 0.01 &&
                Math.Abs(X - b.X) <= 2 && Math.Abs(Y - b.Y) <= 2;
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
        [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent, IntPtr child);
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
            bool editing = false, classicCustom = false;
            for (int i = 0; item != null && i < 24; i++) {
                var prop = item.Current;
                var k = prop.ControlType;
                if (prop.ProcessId != shell.Pid) return -1;
                if (shell.Classic != null && k == ControlType.Custom) classicCustom = true;
                if (k == ControlType.Document) {
                    if (classicCustom) {
                        if (prop.NativeWindowHandle == 0) {
                            item = TreeWalker.ControlViewWalker.GetParent(item);
                            continue;
                        }
                        var document = new IntPtr(prop.NativeWindowHandle);
                        if (webDialog || prop.ClassName != "Chrome_RenderWidgetHostHWND" ||
                            !IsChild(shell.Window, document) || !Active(shell.Window)) return -1;
                        return ClassicChrome.CustomFocus(document, editing, out webDialog);
                    }
                    if (i==0 && Object.Equals(item.GetCurrentPropertyValue(ValuePattern.IsReadOnlyProperty,true), false)) editing = true;
                    return editing ? 1 : 0;
                }
                // A plain contenteditable div is often a keyboard-focusable
                // group with a text pattern but no explicit read-only state.
                // Check capabilities only, not text ranges or field values.
                if (!editing && (k == ControlType.Group || k == ControlType.Custom) &&
                    prop.IsKeyboardFocusable && Object.Equals(item.GetCurrentPropertyValue(
                        AutomationElement.IsTextPatternAvailableProperty,true), true) &&
                    !Object.Equals(item.GetCurrentPropertyValue(ValuePattern.IsReadOnlyProperty,true), true)) editing = true;
                // Only one recognized in-page viewer, never an alert, native
                // window, nested dialog or process boundary. Verify the URL too.
                if (k == ControlType.Window) {
                    if (webDialog || prop.NativeWindowHandle != 0 || prop.FrameworkId != "Chrome" ||
                        !String.Equals(prop.LocalizedControlType,"dialog",StringComparison.OrdinalIgnoreCase)) return -1;
                    webDialog = true;
                }
                if (k == ControlType.Menu || k == ControlType.TabItem ||
                    k == ControlType.MenuItem || k == ControlType.TitleBar ||
                    k == ControlType.ToolBar) return -1;
                if (k == ControlType.Edit || k == ControlType.ComboBox || prop.IsPassword) editing = true;
                if (String.Equals(prop.ClassName, "Chrome_RenderWidgetHostHWND", StringComparison.Ordinal))
                    return webDialog || classicCustom ? -1 : (editing ? 1 : 0);
                item = TreeWalker.ControlViewWalker.GetParent(item);
            }
            return -1;
        }
        static bool SameContentFocus(Shell shell, bool webDialog) {
            bool currentDialog;
            return Focus(shell, out currentDialog) == 0 && currentDialog == webDialog;
        }
        // A closing tab may remain in the accessibility tree for several
        // frames. Track another visible, nonselected tab by identity AND size.
        // No title, page content or address is used to make this token.
        internal static string PeerToken(string id, Rect other, Rect selected, double scale) {
            if (String.IsNullOrEmpty(id) || other.IsEmpty || !(other.Width>=15*scale && other.Width<=800*scale) ||
                !(other.Height>=5 && other.Height<=76*scale) || Math.Abs(other.Top-selected.Top)>16*scale ||
                !(Math.Abs(other.X-selected.X)>5*scale) || !(Math.Abs(other.X)<1000000)) return null;
            return String.Format(CultureInfo.InvariantCulture,"{0}/{1:F0}/{2:F0}/{3:F0}",id,other.Left,other.Top,other.Width);
        }
        static string PeerProof(AutomationElement other, int pid, Rect selected, double scale) {
            if (other==null) return null;
            var state = other.Current;
            if (state.ControlType!=ControlType.TabItem || state.ProcessId!=pid || state.IsOffscreen || !state.IsEnabled ||
                !Object.Equals(other.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty,true),false)) return null;
            return PeerToken(KeyOf(other),state.BoundingRectangle,selected,scale);
        }
        // Ask for the selected tab in one native call when available. Avoid
        // requesting the state of every tab for every active timer sample.
        static AutomationElement SelectedTab(AutomationElement strip, bool needPeer, out int count, out AutomationElement peer) {
            peer = null;
            object pattern;
            if (strip.TryGetCurrentPattern(SelectionPattern.Pattern, out pattern)) {
                var list = strip.FindAll(TreeScope.Children, TabFilter);
                count = list.Count;
                if (count < 1 || count > 250) return null;
                var selected = ((SelectionPattern)pattern).Current.GetSelection();
                if (selected == null || selected.Length != 1) return null;
                var hit = selected[0];
                if (hit.Current.ControlType != ControlType.TabItem || !Object.Equals(
                    hit.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty,true), true)) return null;
                var parent = TreeWalker.ControlViewWalker.GetParent(hit);
                if (parent == null || !Automation.Compare(strip, parent)) return null;
                if (needPeer && count>1) peer = Automation.Compare(list[0],hit) ? list[1] : list[0];
                return hit;
            }
            // Ask the provider for the selection flags in one batch rather
            // than making one cross-process property call per open tab.
            var request = new CacheRequest { TreeScope = TreeScope.Element };
            request.Add(SelectionItemPattern.IsSelectedProperty);
            AutomationElementCollection items;
            using (request.Activate()) items = strip.FindAll(TreeScope.Children, TabFilter);
            count = items.Count;
            if (count < 1 || count > 250) return null;
            AutomationElement tab = null;
            foreach (AutomationElement item in items) {
                var selected = item.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty, true);
                if (!(selected is bool)) return null;
                if (!(bool)selected) {
                    if (needPeer && peer==null) peer=item;
                    continue;
                }
                if (tab != null) return null;
                tab = item;
            }
            return tab != null && Object.Equals(tab.GetCurrentPropertyValue(
                SelectionItemPattern.IsSelectedProperty, true), true) ? tab : null;
        }
        static bool Watches(int mask, int site) {
            return site >= 0 && site < Settings.Sites.Length && (mask & (1 << site)) != 0;
        }
        internal static Snapshot Read(bool fresh, Access scope, Func<bool> current,
                                      int feeds = 31, bool seekClose = true, bool hasVisits = true) {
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
                    if (String.IsNullOrEmpty(addr)) { cached = null; return null; }
                    int classicSite = Feeds.Which(addr, webDialog && focus==0);
                    if (webDialog && classicSite < 0) return null;
                    bool watches = Watches(feeds, classicSite);
                    if (!watches && !hasVisits && !fresh) return new Snapshot { Window=shell.Window, Site=-1 };
                    var candidate = shell.Classic.Read(shell.Window,shell.Pid,box,shell.Scale,
                        classicSite,focus>0,addr,seekClose && watches);
                    if (candidate == null) cached = null;
                    if (candidate == null || !Active(shell.Window) || !current()) return null;
                    candidate.WebDialog = webDialog;
                    if (fresh && !SameContentFocus(shell, webDialog)) return null;
                    // Do not forget another tab's progress on a mid-read navigation.
                    if ((fresh || !watches) && shell.Classic.Address(shell.Window,current)!=addr) return null;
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
                // An editor in a blocked modal still protects the underlying
                // visit. Only a recognized viewer may authorize an action.
                int site = Feeds.Which(address, webDialog && focus==0);
                if (webDialog && site < 0) return null;
                bool watched = Watches(feeds, site);
                // With no record to finish, an unrelated page needs no tab scan.
                if (!watched && !hasVisits && !fresh) return new Snapshot { Window=shell.Window, Site=-1 };
                int count;
                AutomationElement peer;
                var tab = SelectedTab(shell.Strip, seekClose && watched && focus==0, out count, out peer);
                if (tab == null || tab.Current.ProcessId != shell.Pid || tab.Current.IsOffscreen) {
                    cached = null;
                    return null;
                }
                double scale = shell.Scale;
                var pos = tab.Current.BoundingRectangle;
                if (pos.IsEmpty || pos.Top > box.Top + 58 * scale || pos.Height > 70 * scale || pos.Width < 15 * scale) return null;
                bool actionable = seekClose && watched && focus==0 && count>1 && pos.Width>=50*scale;
                var snap = new Snapshot {
                    Window = shell.Window, Scale = scale, Count = count, Site = site, Editing = focus > 0,
                    WebDialog = webDialog,
                    Key = shell.Pid + "/" + shell.Window.ToInt64() + "/" + KeyOf(tab),
                    Right = box.Right, X = pos.Right - 13 * scale, Y = pos.Top + pos.Height * 0.5,
                    Button = "", Address = actionable ? address : null
                };
                if (!actionable) {
                    if (!Active(shell.Window) || !current() || shell.Omnibox.Current.HasKeyboardFocus) return null;
                    if (!watched && ((ValuePattern)value).Current.Value != address) return null;
                    return snap;
                }
                snap.Peer = PeerProof(peer, shell.Pid, pos, scale);
                if (snap.Peer==null) return snap;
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
                    if (button.TryGetCurrentPattern(InvokePattern.Pattern, out value)) {
                        var action = value as InvokePattern;
                        if (action != null) snap.Press = delegate(Func<bool> authorized) {
                            if (snap.Peer!=PeerProof(peer,shell.Pid,pos,scale) ||
                                !Object.Equals(tab.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty, true), true) ||
                                !button.Current.IsEnabled || button.Current.IsOffscreen || !Active(shell.Window) || !authorized()) return false;
                            action.Invoke();
                            return true;
                        };
                    }
                }
                if (!Active(shell.Window) || !current() || shell.Omnibox.Current.HasKeyboardFocus) return null;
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
                var after = Read(true, scope, armed, 1 << before.Site, true, true);
                if (!before.SameTarget(after) || timer.ElapsedMilliseconds > 600 ||
                    !Active(before.Window) || !armed()) return false;
                // Only the exact same tab's own accessible close control, never
                // the window's X, screen coordinates or a keyboard shortcut.
                return after.Press(armed);
            } catch (Exception) { return false; }
        }
    }
}
