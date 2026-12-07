using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

// shown in Explorer → Properties → Details; a named publisher and description help antivirus/SmartScreen trust
[assembly: System.Reflection.AssemblyTitle("G6 by GAYRAY")]
[assembly: System.Reflection.AssemblyDescription("Button settings for the ATTACK SHARK G6 mouse")]
[assembly: System.Reflection.AssemblyCompany("GAYRAY")]
[assembly: System.Reflection.AssemblyProduct("G6 by GAYRAY")]
[assembly: System.Reflection.AssemblyCopyright("© 2026 GAYRAY")]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.1.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.1.0")]

namespace G6Tool
{
    internal static class Program
    {
        // G6Tool.exe [--tray] [--debug] [--selftest] [--after <pid>]
        [STAThread]
        static int Main(string[] args)
        {
            bool Has(string a) { return args.Any(x => string.Equals(x, a, StringComparison.OrdinalIgnoreCase)); }
            string Arg(string a) { int i = Array.FindIndex(args, x => string.Equals(x, a, StringComparison.OrdinalIgnoreCase)); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }

            if (Has("--noop")) return 0; // launched by Explorer for the Web button (see WebButton)
            Log.Enabled = Has("--debug");
            if (Has("--selftest")) return SelfTest.Run();
            int snap = Array.FindIndex(args, x => string.Equals(x, "--snapshot", StringComparison.OrdinalIgnoreCase));
            if (snap >= 0 && snap + 1 < args.Length)
            {
                L.En = Arg("--lang") == "en";
                G6Button sel;
                int si = Array.FindIndex(args, x => string.Equals(x, "--select", StringComparison.OrdinalIgnoreCase));
                return Snapshot(args[snap + 1], si >= 0 && si + 1 < args.Length && Enum.TryParse(args[si + 1], out sel) ? sel : (G6Button?)null);
            }

            // restarted by the language switch: let the old copy finish exiting first
            int oldPid;
            if (int.TryParse(Arg("--after"), out oldPid))
                try { using (var old = System.Diagnostics.Process.GetProcessById(oldPid)) old.WaitForExit(5000); }
                catch (ArgumentException) { } // already gone

            bool created;
            using (var single = new Mutex(true, "G6Tool_SingleInstance", out created))
            {
                if (!created)
                {
                    // already running: ask that copy to show its window
                    Native.PostMessage(Native.HWND_BROADCAST, MainForm.ShowMeMessage, IntPtr.Zero, IntPtr.Zero);
                    return 0;
                }
                try { Native.SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var cfg = AppConfig.Load(AppConfig.DefaultPath);
                L.En = cfg.Language == "en";
                var form = new MainForm(cfg);
                if (Has("--tray"))
                {
                    // create the window handle without showing it
                    form.WindowState = FormWindowState.Minimized;
                    form.ShowInTaskbar = false;
                    form.Load += (s, e) => { form.Hide(); form.WindowState = FormWindowState.Normal; form.ShowInTaskbar = true; };
                }
                Application.Run(form);
            }
            return 0;
        }

        // render the main window to a PNG without showing it (used to check the layout) · --lang en for English
        static int Snapshot(string path, G6Button? select)
        {
            Application.EnableVisualStyles();
            var cfg = new AppConfig { StartupDefaultApplied = true }; // no registry side effects
            MainForm.NoSave = true;
            if (select.HasValue) cfg.Set(select.Value, new ButtonAction(ActionKind.SwitchLanguage));
            using (var form = new MainForm(cfg) { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-3000, -3000), ShowInTaskbar = false })
            {
                form.Show();
                if (select.HasValue) form.SelectButton(select.Value);
                Application.DoEvents();
                using (var bmp = new System.Drawing.Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, form.Width, form.Height));
                    bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
                form.ExitNow();
            }
            return 0;
        }
    }
}
