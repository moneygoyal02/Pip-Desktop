// Copyright (C) 2026 Pip Desktop contributors
// SPDX-License-Identifier: GPL-3.0-only
// This program comes without warranty. See LICENSE for the full terms.

using System;
using System.Runtime.InteropServices;
using System.Windows;
using Accessibility;

namespace PipDesktop {
    // Some Windows Chrome versions publish only the classic MSAA tab strip.
    // Their UIA runtime IDs are paths (tab positions), not stable tab IDs.
    // Require Chromium's IAccessible2 identity; never use a position as a key.
    internal sealed class ClassicChrome {
        const int Pane=16, Client=10, Group=20, TabList=60, Tab=37, Button=43;
        const int Selected=0x2, Hidden=0x18000, Disabled=0x1;
        const int Toolbar=22, TextField=42, Focused=4, Protected=0x20000000;
        IAccessible strip, field;
        internal bool Regular, PrivateIndicator;
        internal bool Ready { get { return strip != null && field != null; } }
        [DllImport("oleacc.dll")]
        static extern int AccessibleObjectFromWindow(IntPtr w, uint id, ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out IAccessible root);
        [DllImport("oleacc.dll")]
        static extern int AccessibleChildren(IAccessible group, int start, int count,
            [Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=2)] object[] results, out int fetched);

        // Public IAccessible2, after IDispatch and IAccessible. These calls
        // read the editable state and stable control IDs, not field contents.
        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAccServices {
            [PreserveSig] int QueryService(ref Guid service, ref Guid iid,
                [MarshalAs(UnmanagedType.Interface)] out IAccessible2Id instance);
        }
        [ComImport, Guid("E89F726E-C4F4-4C19-BB19-B647D7FA8478"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAccessible2Id {
            // 25 inherited entries + 7 IA2 entries before states, then 5 to skip.
            void _VtblGap1_32();
            [PreserveSig] int get_states(out int flags);
            void _VtblGap2_5();
            [PreserveSig] int get_uniqueID(out int identity);
        }
        // The classic API maps alerts and dialogs to the same MSAA role.
        // Query only the semantic role, never the full attribute collection.
        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IRoleServices {
            [PreserveSig] int QueryRole(ref Guid service, ref Guid iid,
                [MarshalAs(UnmanagedType.Interface)] out IAccRole instance);
        }
        [ComImport, Guid("6C9430E9-299D-4E6F-BD01-A82A1E88D3FF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAccRole {
            void _VtblGap1_43();
            [PreserveSig] int get_attribute([MarshalAs(UnmanagedType.BStr)] string name,
                [MarshalAs(UnmanagedType.Struct)] out object value);
        }
        static bool PlainDialog(IAccessible obj) {
            var provider = obj as IRoleServices;
            if (provider == null) return false;
            var sid = typeof(IAccessible).GUID;
            var iid = typeof(IAccRole).GUID;
            IAccRole role;
            object value;
            if (provider.QueryRole(ref sid, ref iid, out role)!=0 || role==null) return false;
            if (role.get_attribute("xml-roles",out value)!=0) return false;
            return String.Equals(value as string,"dialog",StringComparison.OrdinalIgnoreCase);
        }
        static IAccessible2Id Metadata(IAccessible obj) {
            var services = obj as IAccServices;
            if (services == null) return null;
            var sid = typeof(IAccessible).GUID;
            var iid = typeof(IAccessible2Id).GUID;
            IAccessible2Id ia;
            return services.QueryService(ref sid, ref iid, out ia) == 0 ? ia : null;
        }
        static int ObjectId(IAccessible obj) {
            var ia = Metadata(obj);
            int identity;
            return ia != null && ia.get_uniqueID(out identity) == 0 ? identity : 0;
        }
        // Legacy UIA collapses dialogs and contenteditable controls to Custom.
        // Follow only focus and its ancestors, never the document's children.
        internal static int CustomFocus(IntPtr document, bool editing, out bool webDialog) {
            const int Document=15, Dialog=18, Window=9, Menu=11, MenuItem=12, ComboBox=46;
            const int Editable=0x8; // IA2_STATE_EDITABLE
            webDialog = false;
            var id = typeof(IAccessible).GUID;
            IAccessible root;
            if (AccessibleObjectFromWindow(document,0xfffffffc,ref id,out root) != 0 ||
                root == null || (int)root.get_accRole(0) != Document) return -1;
            var focused = root.accFocus as IAccessible;
            if (focused == null || ((int)focused.get_accState(0) & Focused) == 0) return -1;
            for (int depth=0; focused!=null && depth<24; depth++) {
                int role = (int)focused.get_accRole(0);
                if (role==Document) return editing ? 1 : 0;
                if (role==Window || role==Menu || role==MenuItem || role==Toolbar || role==Tab) return -1;
                if (role==Dialog) {
                    if (webDialog || !PlainDialog(focused)) return -1;
                    webDialog = true;
                }
                if (role==TextField || role==ComboBox) editing = true;
                if (!editing && (depth==0 || role==Group)) {
                    var metadata = Metadata(focused);
                    int state;
                    if (metadata==null || metadata.get_states(out state)!=0) return -1;
                    if ((state & Editable)!=0) editing = true;
                }
                focused = focused.accParent as IAccessible;
            }
            return -1;
        }

        static object[] Children(IAccessible node) {
            int count = node.accChildCount;
            if (count < 0 || count > 260) throw new InvalidOperationException();
            object[] result = new object[count];
            int fetched;
            if (count > 0 && (AccessibleChildren(node, 0, count, result, out fetched) != 0 || fetched != count)) {
                throw new InvalidOperationException();
            }
            return result;
        }
        static Rect Box(IAccessible obj) {
            int l, t, w, h;
            obj.accLocation(out l, out t, out w, out h, 0);
            return new Rect(l,t,w,h);
        }
        // Only follow browser frame containers. Do not enter page documents.
        // The classless MSAA provider is supported only with an unambiguous
        // address-bar label. Other languages are not guessed by geometry.
        void Discover(IAccessible node, double limit, bool inBar, int depth, ref int budget) {
            if (node == null || depth>12 || --budget<0) return;
            int role = (int)node.get_accRole(0);
            // Classic Chrome exposes no class for its profile control. Only a
            // visible English toolbar marker is recognized. Unknowns are skipped.
            if (inBar && role == Button && ((int)node.get_accState(0) & Hidden) == 0 && Box(node).Top <= limit) {
                string marker = node.get_accName(0);
                if (marker == "You") Regular = true;
                if (Privacy.PrivateLabel(marker)) PrivateIndicator = true;
                return;
            }
            if (role != Pane && role != Client && role != Group && role != TabList &&
                role != Toolbar && role != TextField) return;
            if (Box(node).Top > limit || ((int)node.get_accState(0) & Hidden) != 0) return;
            if (role == TabList) {
                if (strip != null || inBar) throw new InvalidOperationException();
                strip = node;
                return;
            }
            if (role == TextField) {
                if (inBar && node.get_accName(0)=="Address and search bar") {
                    if (field != null) throw new InvalidOperationException();
                    field = node;
                }
                return;
            }
            foreach (object item in Children(node)) {
                Discover(item as IAccessible,limit,inBar || role==Toolbar,depth+1,ref budget);
                if (budget<0) throw new InvalidOperationException();
            }
        }
        internal ClassicChrome(IntPtr window, double top, double scale) {
            var id = typeof(IAccessible).GUID;
            IAccessible root;
            if (AccessibleObjectFromWindow(window,0xfffffffc,ref id,out root) != 0) return;
            int budget=150;
            Discover(root,top+130*scale,false,0,ref budget);
        }
        internal string Address(IntPtr window, Func<bool> current) {
            if (!Ready || (int)field.get_accRole(0)!=TextField ||
                ((int)field.get_accState(0) & (Focused|Protected|Hidden|Disabled)) != 0 ||
                field.get_accName(0)!="Address and search bar") return null;
            return Browser.Active(window) && current() ? field.get_accValue(0) : null;
        }
        static void InspectChildren(IAccessible node, int depth, ref int budget, ref int count,
                                    ref IAccessible chosen, ref IAccessible peer) {
            if (depth > 5) throw new InvalidOperationException();
            foreach (object item in Children(node)) {
                if (--budget < 0) throw new InvalidOperationException();
                var child = item as IAccessible;
                if (child == null) throw new InvalidOperationException();
                int role = (int)child.get_accRole(0);
                if (role == Pane || role == Group) {
                    InspectChildren(child,depth+1,ref budget,ref count,ref chosen,ref peer);
                } else if (role == Tab) {
                    count++;
                    if (((int)child.get_accState(0) & Selected) == 0) {
                        if (peer==null) peer=child;
                        continue;
                    }
                    if (chosen != null) throw new InvalidOperationException();
                    chosen = child;
                }
            }
        }
        static string PeerProof(IAccessible peer, int selected, Rect rect, double scale) {
            if (peer==null || (int)peer.get_accRole(0)!=Tab ||
                ((int)peer.get_accState(0) & (Selected|Hidden|Disabled))!=0) return null;
            int id=ObjectId(peer);
            return id==0 || id==selected ? null : Browser.PeerToken("ia2/"+id,Box(peer),rect,scale);
        }
        static bool IsClose(IAccessible control) {
            if (control == null || (int)control.get_accRole(0) != Button ||
                ((int)control.get_accState(0) & (Hidden | Disabled)) != 0) return false;
            // Only a button directly inside a selected native tab. An
            // unrecognized localization is a nudge, not permission to guess.
            string label = control.get_accName(0);
            return label == "Close" || label == "Close tab";
        }
        internal Snapshot Read(IntPtr w, int pid, Rect window, double scale, int site, bool editing, string address, bool seekClose) {
            if (strip == null || Box(strip).Height > 76*scale || ((int)strip.get_accState(0)&Hidden) != 0) return null;
            IAccessible chosen = null, peer = null;
            int count = 0, budget = 360;
            InspectChildren(strip,0,ref budget,ref count,ref chosen,ref peer);
            if (count < 1 || count > 250 || chosen == null || ((int)chosen.get_accState(0)&Hidden)!=0) return null;
            int tabId = ObjectId(chosen);
            Rect rect = Box(chosen);
            if (tabId == 0 || rect.Width<15*scale || rect.Height<5 || rect.Height>70*scale || rect.Top>window.Top+58*scale) return null;
            bool actionable = seekClose && site>=0 && !editing && count>1 && rect.Width>=50*scale;
            var result = new Snapshot {
                Window=w, Count=count, Key=pid+"/"+w.ToInt64()+"/ia2/"+tabId, Button="",
                Address=actionable ? address : null, Site=site, Editing=editing,
                X=rect.Right-13*scale, Y=rect.Top+rect.Height*0.5, Right=window.Right, Scale=scale
            };
            if (!actionable) return result;
            result.Peer = PeerProof(peer,tabId,rect,scale);
            if (result.Peer==null) return result;
            foreach (object item in Children(chosen)) {
                var control = item as IAccessible;
                if (!IsClose(control)) continue;
                var b = Box(control);
                double x=b.Left+0.5*b.Width, y=b.Top+0.5*b.Height;
                if (!rect.Contains(x,y) || x>=window.Right-78*scale || y<window.Top || y>window.Top+72*scale ||
                    b.Width<5 || b.Height<5 || b.Width>52*scale || b.Height>52*scale) continue;
                if (result.Button.Length>0) return null;
                int buttonId = ObjectId(control);
                if (buttonId == 0 || buttonId == tabId) return null;
                result.Button = "ia2/" + buttonId;
                result.X = x;
                result.Y = y;
                result.Press = delegate(Func<bool> authorized) {
                    if (result.Peer!=PeerProof(peer,tabId,rect,scale) || !IsClose(control) ||
                        ObjectId(control)!=buttonId || ObjectId(chosen)!=tabId ||
                        ((int)chosen.get_accState(0) & (Selected|Hidden|Disabled)) != Selected ||
                        !Browser.Active(w) || !authorized()) return false;
                    control.accDoDefaultAction(0);
                    return true;
                };
            }
            return result;
        }
    }
}
