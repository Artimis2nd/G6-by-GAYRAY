using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace G6Tool
{
    // Low-level mouse/keyboard hooks that swallow a G6 input and run the configured action instead.
    // LL hooks cannot tell which device sent the input, so mouse buttons apply to every mouse and
    // the Desktop button (Win+D) also catches Win+D typed on a keyboard (v3: separate by device).
    internal sealed class InputHook : IDisposable
    {
        const int VK_LWIN = 0x5B, VK_RWIN = 0x5C, VK_D = 0x44;

        readonly Func<AppConfig> config;
        readonly SynchronizationContext ui;
        readonly Native.HookProc mouseProc, keyProc; // keep delegates alive
        IntPtr mouseHook, keyHook;
        Thread thread;
        uint threadId;
        readonly Dictionary<G6Button, ButtonAction> held = new Dictionary<G6Button, ButtonAction>();
        bool desktopSwallowing;

        // paused temporarily while an internal overlay (e.g. Artimis-Snap) is open
        public volatile bool Paused;

        // (button, isDown, action) after an input was remapped; raised on the UI thread
        public event Action<G6Button, bool, ButtonAction> Remapped;

        public InputHook(Func<AppConfig> config)
        {
            this.config = config;
            ui = SynchronizationContext.Current ?? new SynchronizationContext();
            mouseProc = MouseProc;
            keyProc = KeyProc;
        }

        // Hooks run on their own thread: when they shared the UI thread, key events were lost
        // while our own window had focus. Actions are posted back to the UI thread.
        public void Start()
        {
            var ready = new ManualResetEvent(false);
            thread = new Thread(() =>
            {
                threadId = Native.GetCurrentThreadId();
                IntPtr mod = Native.GetModuleHandle(null);
                mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, mouseProc, mod, 0);
                keyHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, keyProc, mod, 0);
                Log.Write("hooks: mouse=" + mouseHook + " key=" + keyHook + " thread=" + threadId);
                ready.Set();
                Native.MSG msg;
                while (Native.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
                {
                    Native.TranslateMessage(ref msg);
                    Native.DispatchMessage(ref msg);
                }
                Native.UnhookWindowsHookEx(mouseHook);
                Native.UnhookWindowsHookEx(keyHook);
            }) { IsBackground = true, Name = "G6 hooks", Priority = ThreadPriority.AboveNormal };
            thread.Start();
            ready.WaitOne(3000);
        }

        public void Dispose()
        {
            if (thread == null) return;
            Native.PostThreadMessage(threadId, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            thread.Join(1000);
            thread = null;
        }

        IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                var s = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                if ((s.flags & Native.LLMHF_INJECTED) == 0 && !Paused && config().RemapEnabled)
                {
                    int msg = wParam.ToInt32();
                    if (msg == Native.WM_MOUSEWHEEL)
                    {
                        short delta = (short)(s.mouseData >> 16);
                        if (TapSource(delta > 0 ? G6Button.WheelUp : G6Button.WheelDown)) return (IntPtr)1;
                    }
                    else
                    {
                        G6Button b; bool down;
                        if (MapMouse(msg, s.mouseData, out b, out down) && Handle(b, down)) return (IntPtr)1;
                    }
                }
            }
            return Native.CallNextHookEx(mouseHook, nCode, wParam, lParam);
        }

        IntPtr KeyProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                var s = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                int msg = wParam.ToInt32();
                bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                bool injected = (s.flags & Native.LLKHF_INJECTED) != 0;
                // never log keys: only Win+D (the Desktop button) is looked at, see DesktopKey
                // the Web button arrives as WM_APPCOMMAND, not as a key: see WebButton
                if (!injected && !Paused && s.vkCode == VK_D && config().RemapEnabled && DesktopKey(down)) return (IntPtr)1;
            }
            return Native.CallNextHookEx(keyHook, nCode, wParam, lParam);
        }

        // The G6 sends Win+D as one quick burst; swallow the D and keep Win from opening Start.
        bool DesktopKey(bool down)
        {
            if (down)
            {
                // ask Windows for the real Win state; remembering it ourselves got stuck when a
                // release was missed, and then plain D (Thai "ก") was swallowed
                bool win = ((Native.GetAsyncKeyState(VK_LWIN) | Native.GetAsyncKeyState(VK_RWIN)) & 0x8000) != 0;
                if (!win) return false;
                Log.Write("Win+D");
                var a = config().Resolve(G6Button.Desktop, ForegroundApp.ExeName);
                if (a.Kind == ActionKind.Default) return false;
                desktopSwallowing = true;
                KeyCombo.MaskWin(); // synchronous: must land before the Win release
                Post(() => { ActionRunner.Tap(a); Raise(G6Button.Desktop, true, a); });
                return true;
            }
            if (!desktopSwallowing) return false;
            desktopSwallowing = false;
            return true;
        }

        // wheel notches have no release: run the whole action at once
        bool TapSource(G6Button b)
        {
            var a = config().Resolve(b, ForegroundApp.ExeName);
            if (a.Kind == ActionKind.Default) return false;
            Post(() => { ActionRunner.Tap(a); Raise(b, true, a); });
            return true;
        }

        bool Handle(G6Button b, bool down)
        {
            if (down)
            {
                var a = config().Resolve(b, ForegroundApp.ExeName);
                if (a.Kind == ActionKind.Default) { held.Remove(b); return false; }
                held[b] = a;
                Post(() => { ActionRunner.Down(a); Raise(b, true, a); });
                return true;
            }
            ButtonAction h;
            if (!held.TryGetValue(b, out h)) return false; // press was not swallowed
            held.Remove(b);
            Post(() => { ActionRunner.Up(h); Raise(b, false, h); });
            return true;
        }

        static bool MapMouse(int msg, uint data, out G6Button b, out bool down)
        {
            down = true;
            b = G6Button.Left;
            switch (msg)
            {
                case Native.WM_LBUTTONDOWN: b = G6Button.Left; return true;
                case Native.WM_LBUTTONUP: b = G6Button.Left; down = false; return true;
                case Native.WM_RBUTTONDOWN: b = G6Button.Right; return true;
                case Native.WM_RBUTTONUP: b = G6Button.Right; down = false; return true;
                case Native.WM_MBUTTONDOWN: b = G6Button.Middle; return true;
                case Native.WM_MBUTTONUP: b = G6Button.Middle; down = false; return true;
                case Native.WM_XBUTTONDOWN:
                case Native.WM_XBUTTONUP:
                    b = (data >> 16) == 1 ? G6Button.Back : G6Button.Forward;
                    down = msg == Native.WM_XBUTTONDOWN;
                    return true;
            }
            return false;
        }

        void Post(Action a) { ui.Post(_ => a(), null); }

        void Raise(G6Button b, bool down, ButtonAction a)
        {
            var h = Remapped;
            if (h != null) h(b, down, a);
        }
    }
}
