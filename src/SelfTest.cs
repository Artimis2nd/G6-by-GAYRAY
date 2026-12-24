using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace G6Tool
{
    // G6Tool.exe --selftest → writes G6Tool.selftest.txt next to the exe, exit code 0 = all passed.
    // Covers the logic that does not need the real mouse; button behaviour is tested by hand.
    internal static class SelfTest
    {
        static readonly List<string> Lines = new List<string>();
        static int failed;

        public static int Run()
        {
            Check("parse Ctrl+Shift+V", Seq(KeyCombo.Parse("Ctrl+Shift+V")) == "LControlKey,LShiftKey,V");
            Check("parse digit/F-key", Seq(KeyCombo.Parse("Alt+5+F5")) == "LMenu,D5,F5");
            Check("parse junk ignored", KeyCombo.Parse("Ctrl+NotAKey").Count == 1);
            Check("parse typed Win+Shift+S", Seq(KeyCombo.Parse(" win + shift + s ")) == "LWin,LShiftKey,S");
            Check("parse aliases", Seq(KeyCombo.Parse("Del+PgUp+PrtSc+Backspace")) == "Delete,PageUp,PrintScreen,Back");
            Check("unknown names listed", string.Join(",", KeyCombo.Unknown("Win+Shift+Ss+65+S")) == "Ss,65");
            Check("unknown none", KeyCombo.Unknown("Ctrl+Alt+Delete").Count == 0);
            Check("format Ctrl+Shift+V", KeyCombo.Format(Keys.Control | Keys.Shift | Keys.V) == "Ctrl+Shift+V");
            Check("format digit", KeyCombo.Format(Keys.Control | Keys.D1) == "Ctrl+1");
            foreach (var k in new[] { Keys.Control | Keys.C, Keys.Alt | Keys.Tab, Keys.F5, Keys.Shift | Keys.D9, Keys.Control | Keys.Home })
                Check("round trip " + KeyCombo.Format(k), KeyCombo.Parse(KeyCombo.Format(k)).Count == KeyCombo.Format(k).Split('+').Length);

            string tmp = Path.Combine(Path.GetTempPath(), "g6tool_selftest.json");
            var c = new AppConfig { RemapEnabled = false };
            c.Set(G6Button.Web, new ButtonAction(ActionKind.Keys, "Ctrl+C"));
            c.Set(G6Button.Desktop, new ButtonAction(ActionKind.Run, @"C:\Windows\notepad.exe"));
            c.Set(G6Button.WheelUp, new ButtonAction(ActionKind.Text, "สวัสดี \"G6\""));
            c.Set(G6Button.Back, new ButtonAction(ActionKind.Screenshot));
            c.Save(tmp);
            var r = AppConfig.Load(tmp);
            Check("config RemapEnabled", r.RemapEnabled == false);
            Check("config Web keys", r.Get(G6Button.Web).Kind == ActionKind.Keys && r.Get(G6Button.Web).Value == "Ctrl+C");
            Check("config Desktop run", r.Get(G6Button.Desktop).Kind == ActionKind.Run && r.Get(G6Button.Desktop).Value == @"C:\Windows\notepad.exe");
            Check("config Thai text", r.Get(G6Button.WheelUp).Value == "สวัสดี \"G6\"");
            Check("config Screenshot action", r.Get(G6Button.Back).Kind == ActionKind.Screenshot);
            Check("config unset = Default", r.Get(G6Button.Left).Kind == ActionKind.Default);
            Check("kind stored by name", File.ReadAllText(tmp).Contains("\"Kind\":\"Keys\"") || File.ReadAllText(tmp).Contains("\"Kind\": \"Keys\""));
            File.WriteAllText(tmp, "{\"Version\":1,\"RemapEnabled\":true,\"Buttons\":{\"Web\":{\"Kind\":\"Bogus\"}}}");
            Check("unknown kind → Default", AppConfig.Load(tmp).Get(G6Button.Web).Kind == ActionKind.Default);
            File.WriteAllText(tmp, "not json");
            Check("broken file → defaults", AppConfig.Load(tmp).RemapEnabled);
            File.Delete(tmp);

            // always exactly 5 profiles named "Profile 1".."Profile 5"
            var fresh = new AppConfig();
            Check("5 profiles", fresh.Profiles.Count == AppConfig.ProfileCount && fresh.ActiveProfile == 0);
            Check("profile names", fresh.Profiles.Select(p => p.Name).SequenceEqual(new[] { "Profile 1", "Profile 2", "Profile 3", "Profile 4", "Profile 5" }));

            // v1 file (buttons at top level) → profile 1, backup kept
            string dir = Path.Combine(Path.GetTempPath(), "g6tool_selftest_v1");
            Directory.CreateDirectory(dir);
            string v1 = Path.Combine(dir, "G6Tool.json");
            File.WriteAllText(v1, "{\"Version\":1,\"RemapEnabled\":true,\"Buttons\":{\"Web\":{\"Kind\":\"VolumeMute\"},\"Desktop\":{\"Kind\":\"MouseLeft\"}},\"StartupDefaultApplied\":true}");
            var m = AppConfig.Load(v1);
            Check("v1 → 5 profiles", m.Profiles.Count == AppConfig.ProfileCount && m.Version == 3 && m.Buttons == null);
            Check("v1 buttons → profile 1", m.Profiles[0].Get(G6Button.Web).Kind == ActionKind.VolumeMute && m.Profiles[0].Get(G6Button.Desktop).Kind == ActionKind.MouseLeft);
            Check("v1 backup written", File.Exists(Path.Combine(dir, "G6Tool.v1.bak.json")));
            m.Save(v1);
            Check("v3 saved and reloaded", AppConfig.Load(v1).Profiles[0].Get(G6Button.Web).Kind == ActionKind.VolumeMute && !File.ReadAllText(v1).Contains("\"Buttons\":{\"Web\""));
            Directory.Delete(dir, true);

            // v2 file (named profiles tied to programs) → first 5 kept in order, extras dropped
            string tmp2 = Path.Combine(Path.GetTempPath(), "g6tool_selftest2.json");
            var v2 = new System.Text.StringBuilder("{\"Version\":2,\"ManualProfile\":\"Notepad\",\"Profiles\":[");
            for (int i = 0; i < 7; i++)
                v2.Append((i > 0 ? "," : "") + "{\"Name\":\"p" + i + "\",\"Exes\":[\"x.exe\"],\"Buttons\":{\"Web\":{\"Kind\":\"Keys\",\"Value\":\"F" + (i + 1) + "\"}}}");
            v2.Append("]}");
            File.WriteAllText(tmp2, v2.ToString());
            var c2 = AppConfig.Load(tmp2);
            Check("v2 → 5 profiles", c2.Profiles.Count == AppConfig.ProfileCount && c2.Profiles[4].Get(G6Button.Web).Value == "F5");
            Check("v2 order kept", c2.Profiles[1].Get(G6Button.Web).Value == "F2" && c2.Profiles[1].Name == "Profile 2");
            File.WriteAllText(tmp2, "{\"Version\":3,\"ActiveProfile\":9}");
            Check("bad active index → 0", AppConfig.Load(tmp2).ActiveProfile == 0);

            // active profile drives Get; copy; export/import
            var pc = new AppConfig();
            pc.Profiles[2].Set(G6Button.Web, new ButtonAction(ActionKind.Keys, "R"));
            pc.ActiveProfile = 2;
            Check("Get uses active profile", pc.Get(G6Button.Web).Value == "R" && pc.Profiles[0].Get(G6Button.Web).Kind == ActionKind.Default);
            pc.Profiles[4].CopyFrom(pc.Profiles[2]);
            pc.Profiles[2].Set(G6Button.Web, new ButtonAction(ActionKind.VolumeUp));
            Check("copy is independent", pc.Profiles[4].Get(G6Button.Web).Value == "R" && pc.Profiles[2].Get(G6Button.Web).Kind == ActionKind.VolumeUp);
            pc.Profiles[2].Set(G6Button.Web, new ButtonAction());
            Check("set Default removes entry", !pc.Profiles[2].Buttons.ContainsKey("Web"));
            pc.Save(tmp2);
            var target = new AppConfig();
            target.StartupDefaultApplied = true;
            Check("import ok", target.ImportFrom(tmp2));
            Check("import copies profiles + active", target.Profiles[4].Get(G6Button.Web).Value == "R" && target.ActiveProfile == 2);
            Check("import keeps own settings", target.StartupDefaultApplied);
            File.WriteAllText(tmp2, "not json");
            Check("import bad file refused", !target.ImportFrom(tmp2) && target.Profiles[4].Get(G6Button.Web).Value == "R");
            File.Delete(tmp2);

            Check("BT address from path", BatteryWatcher.AddressFromPath(
                @"\\?\hid#{00001812-0000-1000-8000-00805f9b34fb}_dev_vid&021235_pid&aa22_rev&0001_a1b2c3d4e5f6&col01#9&80355b8&0&0000") == 0xA1B2C3D4E5F6UL);
            Check("BT address none", BatteryWatcher.AddressFromPath(@"\\?\hid#vid_3151&pid_3020&mi_01") == null);

            Check("holdable keys", ActionRunner.IsHoldable(ActionKind.Keys) && ActionRunner.IsHoldable(ActionKind.MouseLeft));
            Check("not holdable run", !ActionRunner.IsHoldable(ActionKind.Run) && !ActionRunner.IsHoldable(ActionKind.WheelUp));
            Check("every kind has a Thai name", Enum.GetValues(typeof(ActionKind)).Cast<ActionKind>().All(k => ActionRunner.DisplayName(k) != k.ToString()));

            MacroTests();
            AppTests();
            LanguageTests();
            LayoutFixerTests();

            Lines.Add(failed == 0 ? "ALL PASSED" : failed + " FAILED");
            File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "G6Tool.selftest.txt"), Lines);
            return failed == 0 ? 0 : 1;
        }

        // macros: storage, step checks, and the player with a recorder in place of SendInput
        static void MacroTests()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "g6tool_selftest_macro.json");
            var c = new AppConfig();
            c.Set(G6Button.Back, Macro(true, Step(StepKind.KeyDown, "Shift"), Step(StepKind.Wait, "50"), Step(StepKind.Text, "สวัสดี"), Step(StepKind.KeyUp, "Shift")));
            c.Save(tmp);
            var back = AppConfig.Load(tmp).Get(G6Button.Back);
            Check("macro saved and reloaded", back.Kind == ActionKind.Macro && back.RepeatWhileHeld && back.Steps.Count == 4
                && back.Steps[0].Kind == StepKind.KeyDown && back.Steps[1].WaitMs == 50 && back.Steps[2].Value == "สวัสดี");
            Check("macro step kind stored by name", File.ReadAllText(tmp).Contains("KeyDown"));
            File.Delete(tmp);

            c.Profiles[1].CopyFrom(c.Profiles[0]);
            c.Profiles[0].Get(G6Button.Back).Steps.Clear();
            Check("macro copy is independent", c.Profiles[1].Get(G6Button.Back).Steps.Count == 4);

            Check("macro step checks", Step(StepKind.Keys, "Ctrl+C").Problem() == null && Step(StepKind.Keys, "Ctrl+Cc").Problem() != null
                && Step(StepKind.Wait, "100").Problem() == null && Step(StepKind.Wait, "abc").Problem() != null && Step(StepKind.Wait, "0").Problem() != null
                && Step(StepKind.Text, "").Problem() != null);

            var log = new List<string>();
            var saved = MacroPlayer.Execute;
            MacroPlayer.Execute = s => { lock (log) log.Add(s.Kind + " " + s.Value); };
            try
            {
                Func<string> got = () => { lock (log) return string.Join("|", log); };
                Action reset = () => { lock (log) log.Clear(); };

                var once = Macro(false, Step(StepKind.Keys, "A"), Step(StepKind.Wait, "30"), Step(StepKind.Keys, "B"));
                MacroPlayer.Press(once, true);
                Check("once: plays one pass", WaitDone(once) && got() == "Keys A|Keys B");

                reset();
                var slow = Macro(false, Step(StepKind.Keys, "A"), Step(StepKind.Wait, "3000"), Step(StepKind.Keys, "B"));
                MacroPlayer.Press(slow, true);
                System.Threading.Thread.Sleep(100);
                MacroPlayer.Press(slow, true);
                Check("once: second press stops", !MacroPlayer.IsRunning(slow) && got() == "Keys A");
                MacroPlayer.Press(slow, true);
                System.Threading.Thread.Sleep(100);
                Check("once: third press starts again", MacroPlayer.IsRunning(slow) && got() == "Keys A|Keys A");                MacroPlayer.StopAll();

                reset();
                var hold = Macro(true, Step(StepKind.Keys, "A"), Step(StepKind.Wait, "20"));
                MacroPlayer.Press(hold, true);
                System.Threading.Thread.Sleep(200);
                MacroPlayer.Release(hold);
                int n = got().Split('|').Length;
                System.Threading.Thread.Sleep(100);
                Check("hold: loops while held", n >= 4 && !MacroPlayer.IsRunning(hold));
                Check("hold: stops on release", got().Split('|').Length == n);

                reset();
                var holdSlow = Macro(true, Step(StepKind.Keys, "A"), Step(StepKind.Wait, "3000"), Step(StepKind.Keys, "B"));
                MacroPlayer.Press(holdSlow, true);
                System.Threading.Thread.Sleep(100);
                MacroPlayer.Release(holdSlow);
                MacroPlayer.Press(holdSlow, true);
                System.Threading.Thread.Sleep(100);
                Check("hold: new press restarts at step 1", got() == "Keys A|Keys A");
                MacroPlayer.Release(holdSlow);

                reset();
                var keyDown = Macro(false, Step(StepKind.KeyDown, "Ctrl+Shift"), Step(StepKind.Wait, "3000"), Step(StepKind.KeyUp, "Ctrl+Shift"));
                MacroPlayer.Press(keyDown, true);
                System.Threading.Thread.Sleep(100);
                MacroPlayer.StopAll();
                Check("stop releases held keys", got() == "KeyDown Ctrl+Shift|KeyUp Ctrl+Shift");

                reset();
                var noRelease = Macro(true, Step(StepKind.Keys, "A"), Step(StepKind.Wait, "20"));
                MacroPlayer.Press(noRelease, false); // wheel / Win+D source
                Check("hold on button without release: one pass", WaitDone(noRelease) && got() == "Keys A");
            }
            finally
            {
                MacroPlayer.StopAll();
                MacroPlayer.Execute = saved;
            }
        }

        // profile 5 per-program overrides
        static void AppTests()
        {
            var c = new AppConfig();
            var p5 = c.Profiles[AppConfig.AppProfile];
            p5.Set(G6Button.Back, new ButtonAction(ActionKind.Keys, "Ctrl+Z"));
            p5.Set(G6Button.Forward, new ButtonAction(ActionKind.Keys, "Ctrl+Y"));
            var rule = new AppRule("ARCHICAD.exe");
            rule.Set(G6Button.Back, new ButtonAction(ActionKind.Keys, "Esc"));
            p5.Apps = new List<AppRule> { rule };
            Func<string> archicad = () => "archicad.EXE", notepad = () => "notepad.exe";
            int asked = 0;
            Func<string> counted = () => { asked++; return "ARCHICAD.exe"; };

            c.ActiveProfile = AppConfig.AppProfile;
            Check("apps off: profile 5 for every program", c.Resolve(G6Button.Back, archicad).Value == "Ctrl+Z");
            p5.PerApp = true;
            Check("apps on: program override (any case)", c.Resolve(G6Button.Back, archicad).Value == "Esc");
            Check("apps on: unset button follows profile 5", c.Resolve(G6Button.Forward, archicad).Value == "Ctrl+Y");
            Check("apps on: other program uses profile 5", c.Resolve(G6Button.Back, notepad).Value == "Ctrl+Z");
            Check("apps on: unknown program (null) uses profile 5", c.Resolve(G6Button.Back, () => null).Value == "Ctrl+Z");
            c.ActiveProfile = 0;
            c.Resolve(G6Button.Back, counted);
            Check("other profile: program not even looked up", asked == 0 && c.Resolve(G6Button.Back, archicad).Kind == ActionKind.Default);
            c.ActiveProfile = AppConfig.AppProfile;

            Check("Web block needed when a program sets Web", !WebButton.Needed(c) && Set(rule, G6Button.Web, ActionKind.VolumeMute) && WebButton.Needed(c));

            string tmp = Path.Combine(Path.GetTempPath(), "g6tool_selftest_apps.json");
            c.Save(tmp);
            var r = AppConfig.Load(tmp);
            Check("apps saved and reloaded", r.Profiles[AppConfig.AppProfile].PerApp && r.Resolve(G6Button.Back, archicad).Value == "Esc"
                && r.Resolve(G6Button.Forward, archicad).Value == "Ctrl+Y");

            File.WriteAllText(tmp, "{\"Version\":3,\"ActiveProfile\":4,\"Profiles\":[{\"PerApp\":true,\"Apps\":[{\"Exe\":\"x.exe\"}]},{},{},{},"
                + "{\"PerApp\":true,\"Apps\":[{\"Exe\":\"A.exe\"},{\"Exe\":\"a.EXE\"},{\"Exe\":\"\"},null]}]}");
            var n = AppConfig.Load(tmp);
            Check("apps only kept on profile 5", !n.Profiles[0].PerApp && n.Profiles[0].Apps == null);
            Check("apps: blank/duplicate programs dropped", n.Profiles[4].Apps.Count == 1 && n.Profiles[4].Apps[0].Buttons != null);

            var target = new AppConfig();
            c.Save(tmp);
            Check("import brings programs", target.ImportFrom(tmp) && target.Resolve(G6Button.Back, archicad).Value == "Esc");
            rule.Set(G6Button.Back, new ButtonAction(ActionKind.Keys, "F1"));
            Check("import is a copy", target.Resolve(G6Button.Back, archicad).Value == "Esc");
            target.Profiles[AppConfig.AppProfile].CopyFrom(target.Profiles[0]);
            Check("copy profile keeps programs", target.Profiles[AppConfig.AppProfile].Apps.Count == 1);
            File.Delete(tmp);
        }

        // English texts exist for everything that is built from a list; the setting survives save/import
        static void LanguageTests()
        {
            Func<string, bool> thai = s => s.Any(ch => ch >= '฀' && ch <= '๿');
            bool was = L.En;
            try
            {
                L.En = true;
                Check("English: action names", Enum.GetValues(typeof(ActionKind)).Cast<ActionKind>().All(k => !thai(ActionRunner.DisplayName(k)) && ActionRunner.DisplayName(k) != k.ToString()));
                Check("English: button names", Enum.GetValues(typeof(G6Button)).Cast<G6Button>().All(b => !thai(MainForm.ButtonName(b))));
                Check("English: macro steps", Enum.GetValues(typeof(StepKind)).Cast<StepKind>().All(k => !thai(MacroStep.StepName(k)))
                    && !thai(new MacroStep(StepKind.Wait, "x").Problem()) && !thai(ActionRunner.Describe(new ButtonAction(ActionKind.Macro))));
                L.En = false;
                Check("Thai: names", thai(ActionRunner.DisplayName(ActionKind.Keys)) && thai(MainForm.ButtonName(G6Button.Left)));
            }
            finally { L.En = was; }

            string tmp = Path.Combine(Path.GetTempPath(), "g6tool_selftest_lang.json");
            var c = new AppConfig { Language = "en" };
            c.Save(tmp);
            Check("language saved and reloaded", AppConfig.Load(tmp).Language == "en");
            var mine = new AppConfig();
            Check("import keeps own language", mine.ImportFrom(tmp) && mine.Language == null);
            File.Delete(tmp);
            Check("new config is Thai", new AppConfig().Language == null);
        }

        static void LayoutFixerTests()
        {
            var r1 = LayoutFixer.Fix("dkimf]v'mujme.shgik,uxyPsk.odkirb,rN'kogik0tcdhw-,yopy'w'");
            Check("layout EN->TH long Thai", r1.Changed && r1.Mode == FixMode.EnToTh && r1.FixedText == "การทดลองที่ทำให้เรามีปัญหาในการพิมพ์งานเราจะแก้ไขมันยังไง");

            var r2 = LayoutFixer.Fix("DKIMF]V'MUJME.SHGIK,UXYpSK.ODKIRB,Rn'KOGIK0TCDHW-,YOPY'W'");
            Check("layout EN+Caps->TH long Thai", r2.Changed && r2.Mode == FixMode.EnCapsToTh && r2.FixedText == "การทดลองที่ทำให้เรามีปัญหาในการพิมพ์งานเราจะแก้ไขมันยังไง");

            var r3 = LayoutFixer.Fix("้ำสสน ำอำพันืำ");
            Check("layout TH->EN", r3.Changed && r3.Mode == FixMode.ThToEn && r3.FixedText == "hello everyone");

            var r4 = LayoutFixer.Fix("ศซํศโ๊๕ณํฐ");
            Check("layout TH+Caps->TH", r4.Changed && r4.Mode == FixMode.ThCapsToTh && r4.FixedText == "สวัสดีครับ");

            var r5 = LayoutFixer.Fix("hELLO wORLD");
            Check("layout EN+Caps->EN", r5.Changed && r5.Mode == FixMode.EnCapsFix && r5.FixedText == "Hello World");

            var r6 = LayoutFixer.Fix("สวัสดีครับ ทดสอบการใช้งานปกติ");
            Check("layout valid Thai unchanged", !r6.Changed);

            var r7 = LayoutFixer.Fix("Hello world, this is a normal sentence.");
            Check("layout valid English unchanged", !r7.Changed);

            var r8 = LayoutFixer.Fix("สวัสดีครับ วันนี้คุยเรื่อง dkimf]v'");
            Check("layout mixed Thai + EN tail", r8.Changed && r8.FixedText == "สวัสดีครับ วันนี้คุยเรื่อง การทดลอง" && r8.TargetLayout == TargetLayout.Thai);

            var r9 = LayoutFixer.Fix("สวัสดีครับ ใช้ Windows 11 อยู่");
            Check("layout mixed valid Thai + valid English unchanged", !r9.Changed);

            var r10 = LayoutFixer.Fix("วันนี้เป้นวันททดดสอบ เเบบน้ีท่ีเป็็น ก้ได้");
            Check("typo Thai 3-layer fix", r10.Changed && r10.FixedText == "วันนี้เป็นวันทดสอบ แบบนี้ที่เป็น ก็ได้");

            var r11 = LayoutFixer.Fix("ทททดสอบ ปปรระะชุม โทรศัพท");
            Check("typo Thai stutter + context", r11.Changed && r11.FixedText == "ทดสอบ ประชุม โทรศัพท์");

            var r12 = LayoutFixer.Fix("กรรม บรรทัด ถนน ออกกำลังกาย ก้มหน้า ก้น มากกก จ้าา โทรศัพท์");
            Check("typo safety guards preserve valid Thai", !r12.Changed);
        }

        static bool Set(AppRule r, G6Button b, ActionKind k) { r.Set(b, new ButtonAction(k)); return true; }

        static MacroStep Step(StepKind k, string v) { return new MacroStep(k, v); }

        static ButtonAction Macro(bool hold, params MacroStep[] steps)
        {
            return new ButtonAction(ActionKind.Macro) { RepeatWhileHeld = hold, Steps = steps.ToList() };
        }

        static bool WaitDone(ButtonAction a)
        {
            for (int i = 0; i < 100 && MacroPlayer.IsRunning(a); i++) System.Threading.Thread.Sleep(20);
            return !MacroPlayer.IsRunning(a);
        }

        static string Seq(List<Keys> keys) { return string.Join(",", keys); }

        static void Check(string name, bool ok)
        {
            if (!ok) failed++;
            Lines.Add((ok ? "PASS  " : "FAIL  ") + name);
        }
    }
}
