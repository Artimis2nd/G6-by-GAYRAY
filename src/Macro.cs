using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows.Forms;

namespace G6Tool
{
    public enum StepKind { Keys, KeyDown, KeyUp, Text, Wait }

    // One macro step. Keys/KeyDown/KeyUp: "Ctrl+C" · Text: text to type · Wait: milliseconds
    [DataContract]
    public class MacroStep
    {
        public StepKind Kind = StepKind.Keys;

        [DataMember(Order = 1, Name = "Kind")]
        string KindName
        {
            get { return Kind.ToString(); }
            set { StepKind k; Kind = Enum.TryParse(value, out k) ? k : StepKind.Wait; }
        }

        [DataMember(Order = 2)] public string Value;

        public MacroStep() { }
        public MacroStep(StepKind kind, string value) { Kind = kind; Value = value; }

        public const int MaxWait = 600000;

        // null = ok, otherwise a Thai message saying what is wrong
        public string Problem()
        {
            switch (Kind)
            {
                case StepKind.Keys:
                case StepKind.KeyDown:
                case StepKind.KeyUp:
                    var bad = KeyCombo.Unknown(Value);
                    if (bad.Count > 0) return L.T("ไม่รู้จักชื่อคีย์: ", "Unknown key name: ") + string.Join(", ", bad);
                    if (KeyCombo.Parse(Value).Count == 0) return L.T("ยังไม่ได้ใส่คีย์", "No key entered");
                    return null;
                case StepKind.Text:
                    return string.IsNullOrEmpty(Value) ? L.T("ยังไม่ได้ใส่ข้อความ", "No text entered") : null;
                case StepKind.Wait:
                    int ms;
                    return int.TryParse((Value ?? "").Trim(), out ms) && ms >= 1 && ms <= MaxWait ? null : L.T("เวลารอต้องเป็นตัวเลข 1–" + MaxWait + " (มิลลิวินาที)", "Wait must be a number 1–" + MaxWait + " (milliseconds)");
            }
            return L.T("ไม่รู้จักชนิดขั้น", "Unknown step type");
        }

        public int WaitMs { get { int ms; return int.TryParse((Value ?? "").Trim(), out ms) ? Math.Max(0, Math.Min(ms, MaxWait)) : 0; } }

        public static string StepName(StepKind k)
        {
            switch (k)
            {
                case StepKind.Keys: return L.T("กดคีย์", "Press keys");
                case StepKind.KeyDown: return L.T("กดค้างคีย์", "Hold keys");
                case StepKind.KeyUp: return L.T("ปล่อยคีย์", "Release keys");
                case StepKind.Text: return L.T("พิมพ์ข้อความ", "Type text");
                case StepKind.Wait: return L.T("รอ (ms)", "Wait (ms)");
            }
            return k.ToString();
        }

        public override string ToString()
        {
            if (Kind == StepKind.Wait) return L.T("รอ ", "Wait ") + WaitMs + " ms";
            if (Kind == StepKind.Text) return L.T("พิมพ์ \"", "Type \"") + Value + "\"";
            return StepName(Kind) + " " + Value;
        }
    }

    // Plays macros on worker threads so waits never block the UI or the hooks.
    // Once mode: press = play one pass, press again while playing = stop.
    // Hold mode: press = start from step 1 and loop, release = stop.
    // Keys still held by a stopped macro (KeyDown without KeyUp) are released.
    internal static class MacroPlayer
    {
        // runs one step; swapped by the self test to record instead of sending input
        internal static Action<MacroStep> Execute = Send;

        static readonly object Gate = new object();
        static readonly Dictionary<ButtonAction, Run> Runs = new Dictionary<ButtonAction, Run>();

        // canHold = the source button reports its release (wheel notches and the Win+D burst do not)
        public static void Press(ButtonAction a, bool canHold)
        {
            if (a.Steps == null || a.Steps.Count == 0) return;
            Run old;
            lock (Gate) Runs.TryGetValue(a, out old);
            bool running = old != null && !old.Done;
            bool hold = a.RepeatWhileHeld && canHold;
            if (running) old.Stop();
            if (running && !hold) return; // once mode: second press stops
            var r = new Run(a.Steps.Select(s => new MacroStep(s.Kind, s.Value)).ToList(), hold);
            lock (Gate) Runs[a] = r;
            r.Start();
        }

        public static void Release(ButtonAction a)
        {
            if (!a.RepeatWhileHeld) return;
            Run r;
            lock (Gate) Runs.TryGetValue(a, out r);
            if (r != null) r.Stop();
        }

        public static void StopAll()
        {
            List<Run> all;
            lock (Gate) { all = Runs.Values.ToList(); Runs.Clear(); }
            foreach (var r in all) r.Stop();
        }

        public static bool IsRunning(ButtonAction a)
        {
            Run r;
            lock (Gate) Runs.TryGetValue(a, out r);
            return r != null && !r.Done;
        }

        static void Send(MacroStep s)
        {
            switch (s.Kind)
            {
                case StepKind.Keys: KeyCombo.Tap(KeyCombo.Parse(s.Value).ToArray()); break;
                case StepKind.KeyDown: KeyCombo.Send(KeyCombo.Parse(s.Value), true); break;
                case StepKind.KeyUp: KeyCombo.Send(KeyCombo.Parse(s.Value), false); break;
                case StepKind.Text: ActionRunner.TypeText(s.Value); break;
            }
        }

        sealed class Run
        {
            readonly List<MacroStep> steps;
            readonly bool loop;
            readonly ManualResetEvent cancel = new ManualResetEvent(false);
            readonly List<Keys> pressed = new List<Keys>();
            Thread thread;
            public volatile bool Done;

            public Run(List<MacroStep> steps, bool loop) { this.steps = steps; this.loop = loop; }

            public void Start()
            {
                thread = new Thread(Body) { IsBackground = true, Name = "G6 macro" };
                thread.Start();
            }

            public void Stop()
            {
                cancel.Set();
                if (thread != null && thread != Thread.CurrentThread) thread.Join(1000);
            }

            void Body()
            {
                try
                {
                    do
                    {
                        bool waited = false;
                        foreach (var s in steps)
                        {
                            if (cancel.WaitOne(0)) return;
                            if (s.Kind == StepKind.Wait)
                            {
                                if (cancel.WaitOne(s.WaitMs)) return;
                                waited = true;
                                continue;
                            }
                            Execute(s);
                            Track(s);
                        }
                        // a loop with no waits would flood the target with input
                        if (loop && !waited && cancel.WaitOne(15)) return;
                    } while (loop);
                }
                catch (Exception ex) { Log.Write("macro failed: " + ex.Message); }
                finally
                {
                    if (pressed.Count > 0)
                    {
                        try { Execute(new MacroStep(StepKind.KeyUp, string.Join("+", pressed.Select(KeyName)))); }
                        catch (Exception ex) { Log.Write("macro release failed: " + ex.Message); }
                    }
                    Done = true;
                }
            }

            void Track(MacroStep s)
            {
                if (s.Kind != StepKind.KeyDown && s.Kind != StepKind.KeyUp) return;
                foreach (var k in KeyCombo.Parse(s.Value))
                {
                    pressed.Remove(k);
                    if (s.Kind == StepKind.KeyDown) pressed.Add(k);
                }
            }

            // a name KeyCombo.Parse reads back to the same key
            static string KeyName(Keys k)
            {
                switch (k)
                {
                    case Keys.LControlKey: return "Ctrl";
                    case Keys.LShiftKey: return "Shift";
                    case Keys.LMenu: return "Alt";
                    case Keys.LWin: return "Win";
                }
                return k >= Keys.D0 && k <= Keys.D9 ? ((char)('0' + (k - Keys.D0))).ToString() : k.ToString();
            }
        }
    }
}
