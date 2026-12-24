using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace G6Tool
{
    // Turns a ButtonAction into synthetic input. Everything sent carries Native.OurExtraInfo.
    internal static class ActionRunner
    {
        public static readonly ActionKind[] Holdable =
        {
            ActionKind.MouseLeft, ActionKind.MouseRight, ActionKind.MouseMiddle,
            ActionKind.MouseBack, ActionKind.MouseForward, ActionKind.Keys
        };

        public static bool IsHoldable(ActionKind k) { return Array.IndexOf(Holdable, k) >= 0; }

        // raised on the UI thread when a button is set to "next profile", "screenshot", or "fix language"
        public static event Action NextProfileRequested;
        public static event Action ScreenshotRequested;
        public static event Action FixLanguageRequested;

        // source button pressed
        public static void Down(ButtonAction a)
        {
            switch (a.Kind)
            {
                case ActionKind.Default:
                case ActionKind.Disable: return;
                case ActionKind.MouseLeft: Mouse(Native.MOUSEEVENTF_LEFTDOWN, 0); return;
                case ActionKind.MouseRight: Mouse(Native.MOUSEEVENTF_RIGHTDOWN, 0); return;
                case ActionKind.MouseMiddle: Mouse(Native.MOUSEEVENTF_MIDDLEDOWN, 0); return;
                case ActionKind.MouseBack: Mouse(Native.MOUSEEVENTF_XDOWN, 1); return;
                case ActionKind.MouseForward: Mouse(Native.MOUSEEVENTF_XDOWN, 2); return;
                case ActionKind.Keys: KeyCombo.Send(KeyCombo.Parse(a.Value), true); return;
                case ActionKind.Macro: MacroPlayer.Press(a, true); return;
                default: Once(a); return;
            }
        }

        // source button released (only meaningful for holdable actions)
        public static void Up(ButtonAction a)
        {
            switch (a.Kind)
            {
                case ActionKind.MouseLeft: Mouse(Native.MOUSEEVENTF_LEFTUP, 0); return;
                case ActionKind.MouseRight: Mouse(Native.MOUSEEVENTF_RIGHTUP, 0); return;
                case ActionKind.MouseMiddle: Mouse(Native.MOUSEEVENTF_MIDDLEUP, 0); return;
                case ActionKind.MouseBack: Mouse(Native.MOUSEEVENTF_XUP, 1); return;
                case ActionKind.MouseForward: Mouse(Native.MOUSEEVENTF_XUP, 2); return;
                case ActionKind.Keys: KeyCombo.Send(KeyCombo.Parse(a.Value), false); return;
                case ActionKind.Macro: MacroPlayer.Release(a); return;
            }
        }

        // for sources that have no separate release (wheel notches, the Win+D burst)
        public static void Tap(ButtonAction a)
        {
            if (a.Kind == ActionKind.Macro) { MacroPlayer.Press(a, false); return; } // no release: hold mode plays once
            Down(a);
            if (IsHoldable(a.Kind)) Up(a);
        }

        static void Once(ButtonAction a)
        {
            switch (a.Kind)
            {
                case ActionKind.DoubleClick:
                    for (int i = 0; i < 2; i++)
                    {
                        Mouse(Native.MOUSEEVENTF_LEFTDOWN, 0);
                        Mouse(Native.MOUSEEVENTF_LEFTUP, 0);
                    }
                    break;
                case ActionKind.WheelUp: Mouse(Native.MOUSEEVENTF_WHEEL, 120); break;
                case ActionKind.WheelDown: Mouse(Native.MOUSEEVENTF_WHEEL, unchecked((uint)-120)); break;
                case ActionKind.ShowDesktop: KeyCombo.Tap(Keys.LWin, Keys.D); break;
                case ActionKind.BrowserHome: KeyCombo.Tap(Keys.BrowserHome); break;
                case ActionKind.MediaPlayPause: KeyCombo.Tap(Keys.MediaPlayPause); break;
                case ActionKind.MediaNext: KeyCombo.Tap(Keys.MediaNextTrack); break;
                case ActionKind.MediaPrev: KeyCombo.Tap(Keys.MediaPreviousTrack); break;
                case ActionKind.VolumeUp: KeyCombo.Tap(Keys.VolumeUp); break;
                case ActionKind.VolumeDown: KeyCombo.Tap(Keys.VolumeDown); break;
                case ActionKind.VolumeMute: KeyCombo.Tap(Keys.VolumeMute); break;
                // Win+Space works whatever key the user set for switching layouts
                case ActionKind.SwitchLanguage: KeyCombo.Tap(Keys.LWin, Keys.Space); break;
                case ActionKind.FixLanguage:
                    var fh = FixLanguageRequested;
                    if (fh != null) fh();
                    break;
                case ActionKind.NextProfile:
                    var h = NextProfileRequested;
                    if (h != null) h();
                    break;
                case ActionKind.Screenshot:
                    var sh = ScreenshotRequested;
                    if (sh != null) sh();
                    break;
                case ActionKind.Text: TypeText(a.Value); break;
                case ActionKind.Run:
                    if (string.IsNullOrWhiteSpace(a.Value)) break;
                    try { Process.Start(new ProcessStartInfo(a.Value.Trim()) { UseShellExecute = true }); }
                    catch (Exception ex) { Log.Write("run failed: " + ex.Message); }
                    break;
            }
        }

        static void Mouse(uint flags, uint data)
        {
            var inp = new Native.INPUT { type = Native.INPUT_MOUSE };
            inp.u.mi = new Native.MOUSEINPUT { dwFlags = flags, mouseData = data, dwExtraInfo = Native.OurExtraInfo };
            Native.SendInput(1, new[] { inp }, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        internal static void TypeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var list = new List<Native.INPUT>();
            foreach (char c in text.Replace("\r\n", "\r").Replace('\n', '\r'))
                foreach (uint up in new uint[] { 0, Native.KEYEVENTF_KEYUP })
                {
                    var inp = new Native.INPUT { type = Native.INPUT_KEYBOARD };
                    inp.u.ki = new Native.KEYBDINPUT
                    {
                        wScan = c, dwFlags = Native.KEYEVENTF_UNICODE | up, dwExtraInfo = Native.OurExtraInfo
                    };
                    list.Add(inp);
                }
            Native.SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(Native.INPUT)));
        }

        public static string DisplayName(ActionKind k)
        {
            switch (k)
            {
                case ActionKind.Default: return L.T("ค่าเดิมของเมาส์", "Mouse default");
                case ActionKind.Disable: return L.T("ปิดปุ่มนี้", "Disable this button");
                case ActionKind.MouseLeft: return L.T("คลิกซ้าย", "Left click");
                case ActionKind.MouseRight: return L.T("คลิกขวา", "Right click");
                case ActionKind.MouseMiddle: return L.T("คลิกกลาง", "Middle click");
                case ActionKind.MouseBack: return L.T("ย้อนกลับ (Back)", "Back");
                case ActionKind.MouseForward: return L.T("เดินหน้า (Forward)", "Forward");
                case ActionKind.DoubleClick: return L.T("ดับเบิลคลิก", "Double click");
                case ActionKind.WheelUp: return L.T("เลื่อนขึ้น", "Scroll up");
                case ActionKind.WheelDown: return L.T("เลื่อนลง", "Scroll down");
                case ActionKind.Keys: return L.T("คีย์ลัด…", "Shortcut keys…");
                case ActionKind.ShowDesktop: return L.T("แสดงเดสก์ท็อป (Win+D)", "Show desktop (Win+D)");
                case ActionKind.BrowserHome: return L.T("เปิดเบราว์เซอร์ (Home)", "Open browser (Home)");
                case ActionKind.MediaPlayPause: return L.T("เล่น/หยุดเพลง", "Play/pause");
                case ActionKind.MediaNext: return L.T("เพลงถัดไป", "Next track");
                case ActionKind.MediaPrev: return L.T("เพลงก่อนหน้า", "Previous track");
                case ActionKind.VolumeUp: return L.T("เพิ่มเสียง", "Volume up");
                case ActionKind.VolumeDown: return L.T("ลดเสียง", "Volume down");
                case ActionKind.VolumeMute: return L.T("ปิด/เปิดเสียง", "Mute/unmute");
                case ActionKind.SwitchLanguage: return L.T("เปลี่ยนภาษาคีย์บอร์ด", "Switch keyboard language");
                case ActionKind.FixLanguage: return L.T("แก้ข้อความพิมพ์ผิดภาษา / CapsLock", "Fix wrong layout / CapsLock");
                case ActionKind.NextProfile: return L.T("สลับ profile ถัดไป", "Next profile");
                case ActionKind.Screenshot: return L.T("แคปหน้าจอ (Artimis-Snap)", "Screenshot (Artimis-Snap)");
                case ActionKind.Run: return L.T("เปิดโปรแกรม/ไฟล์/เว็บ…", "Open program/file/website…");
                case ActionKind.Text: return L.T("พิมพ์ข้อความ…", "Type text…");
                case ActionKind.Macro: return L.T("มาโคร…", "Macro…");
            }
            return k.ToString();
        }

        public static string Describe(ButtonAction a)
        {
            switch (a.Kind)
            {
                case ActionKind.Keys: return string.IsNullOrEmpty(a.Value) ? L.T("คีย์ลัด (ยังไม่ได้ตั้ง)", "Shortcut (not set)") : a.Value;
                case ActionKind.Run: return L.T("เปิด: ", "Open: ") + (string.IsNullOrEmpty(a.Value) ? L.T("(ยังไม่ได้ตั้ง)", "(not set)") : System.IO.Path.GetFileName(a.Value.TrimEnd('\\', '/')));
                case ActionKind.Macro:
                    int n = a.Steps == null ? 0 : a.Steps.Count;
                    return L.T("มาโคร " + n + " ขั้น · ", "Macro, " + n + " steps · ")
                         + (a.RepeatWhileHeld ? L.T("กดค้างวนซ้ำ", "repeat while held") : L.T("กด 1 ครั้ง เล่น 1 รอบ", "one pass per press"));
                case ActionKind.Text:
                    string t = a.Value ?? "";
                    return L.T("พิมพ์: \"", "Type: \"") + (t.Length > 18 ? t.Substring(0, 18) + "…" : t) + "\"";
            }
            return DisplayName(a.Kind);
        }
    }

    // "Ctrl+Shift+V" <-> list of virtual keys
    internal static class KeyCombo
    {
        // shown to the user wherever key names are typed
        public const string Names = "Ctrl Shift Alt Win A–Z 0–9 F1–F12 Enter Esc Tab Space Del Home End PgUp PgDn Left Right Up Down PrtSc";

        static readonly Keys[] Extended =
        {
            Keys.Insert, Keys.Delete, Keys.Home, Keys.End, Keys.PageUp, Keys.PageDown,
            Keys.Left, Keys.Right, Keys.Up, Keys.Down, Keys.LWin, Keys.RWin, Keys.Apps,
            Keys.NumLock, Keys.Divide, Keys.RControlKey, Keys.RMenu, Keys.PrintScreen,
            Keys.BrowserHome, Keys.BrowserBack, Keys.BrowserForward, Keys.BrowserRefresh, Keys.BrowserSearch,
            Keys.MediaPlayPause, Keys.MediaNextTrack, Keys.MediaPreviousTrack, Keys.MediaStop,
            Keys.VolumeUp, Keys.VolumeDown, Keys.VolumeMute, Keys.LaunchMail
        };

        public static List<Keys> Parse(string text)
        {
            var keys = new List<Keys>();
            if (string.IsNullOrWhiteSpace(text)) return keys;
            foreach (string raw in text.Split('+'))
            {
                string t = raw.Trim();
                Keys k;
                if (t.Length == 0 || !TryKey(t, out k)) continue;
                if (!keys.Contains(k)) keys.Add(k);
            }
            return keys;
        }

        // Names in typed text that Parse would drop, e.g. "Win+Shift+Ss" → ["Ss"].
        public static List<string> Unknown(string text)
        {
            var bad = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return bad;
            foreach (string raw in text.Split('+'))
            {
                string t = raw.Trim();
                Keys k;
                if (t.Length > 0 && !TryKey(t, out k)) bad.Add(t);
            }
            return bad;
        }

        static bool TryKey(string t, out Keys k)
        {
            switch (t.ToLowerInvariant())
            {
                case "ctrl": case "control": k = Keys.LControlKey; return true;
                case "shift": k = Keys.LShiftKey; return true;
                case "alt": k = Keys.LMenu; return true;
                case "win": case "windows": k = Keys.LWin; return true;
                case "enter": k = Keys.Enter; return true;
                case "esc": k = Keys.Escape; return true;
                case "del": k = Keys.Delete; return true;
                case "ins": k = Keys.Insert; return true;
                case "backspace": k = Keys.Back; return true;
                case "pgup": k = Keys.PageUp; return true;
                case "pgdn": k = Keys.PageDown; return true;
                case "prtsc": case "printscreen": k = Keys.PrintScreen; return true;
            }
            if (t.Length == 1 && char.IsDigit(t[0])) { k = Keys.D0 + (t[0] - '0'); return true; }
            // Reject numbers ("65") and modifier flags ("Control") that Enum.TryParse would accept.
            if (char.IsDigit(t[0]) || !Enum.TryParse(t, true, out k) || (k & Keys.Modifiers) != 0 || !Enum.IsDefined(typeof(Keys), k))
            {
                k = Keys.None;
                return false;
            }
            return true;
        }

        public static string Format(Keys keyData)
        {
            var parts = new List<string>();
            if ((keyData & Keys.Control) != 0) parts.Add("Ctrl");
            if ((keyData & Keys.Shift) != 0) parts.Add("Shift");
            if ((keyData & Keys.Alt) != 0) parts.Add("Alt");
            Keys code = keyData & Keys.KeyCode;
            if (code == Keys.LWin || code == Keys.RWin) { parts.Add("Win"); return string.Join("+", parts); }
            if (code != Keys.ControlKey && code != Keys.ShiftKey && code != Keys.Menu && code != Keys.None)
                parts.Add(code >= Keys.D0 && code <= Keys.D9 ? ((char)('0' + (code - Keys.D0))).ToString() : code.ToString());
            return string.Join("+", parts);
        }

        public static void Send(List<Keys> keys, bool down)
        {
            if (keys.Count == 0) return;
            IEnumerable<Keys> order = down ? keys : Enumerable.Reverse(keys);
            var list = order.Select(k => Key(k, down)).ToArray();
            Native.SendInput((uint)list.Length, list, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        public static void Tap(params Keys[] keys)
        {
            var l = keys.ToList();
            Send(l, true);
            Send(l, false);
        }

        // An unassigned key (0xE8) between Win down/up stops the Start menu from opening.
        public static void MaskWin()
        {
            var list = new[] { Key((Keys)0xE8, true), Key((Keys)0xE8, false) };
            Native.SendInput(2, list, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        static Native.INPUT Key(Keys k, bool down)
        {
            var inp = new Native.INPUT { type = Native.INPUT_KEYBOARD };
            uint flags = down ? 0 : Native.KEYEVENTF_KEYUP;
            if (Array.IndexOf(Extended, k) >= 0) flags |= Native.KEYEVENTF_EXTENDEDKEY;
            inp.u.ki = new Native.KEYBDINPUT
            {
                wVk = (ushort)k, wScan = (ushort)Native.MapVirtualKey((uint)k, 0),
                dwFlags = flags, dwExtraInfo = Native.OurExtraInfo
            };
            return inp;
        }
    }
}
