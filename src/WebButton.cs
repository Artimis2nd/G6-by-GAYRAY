using System;
using System.Linq;
using Microsoft.Win32;

namespace G6Tool
{
    // The G6 Web button is HID consumer usage 0x0223 (AC Home). Windows turns it into
    // WM_APPCOMMAND / APPCOMMAND_BROWSER_HOME, which low-level hooks never see, and Explorer
    // opens the browser. So: the press is detected from Raw Input (G6 only, see G6Monitor), and
    // while a custom action is set, Explorer's AppKey 7 is pointed at "G6Tool.exe --noop" so
    // the browser stays closed. The key is removed again when not needed or on exit.
    internal static class WebButton
    {
        const string AppKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\AppKey\7";

        static string NoopCommand
        {
            get { return "\"" + System.Windows.Forms.Application.ExecutablePath + "\" --noop"; }
        }

        // a custom Web action exists in the active profile, or in one of profile 5's programs
        public static bool Needed(AppConfig c)
        {
            if (c.Get(G6Button.Web).Kind != ActionKind.Default) return true;
            return c.UsesApps && c.Active.Apps.Any(r => r.Get(G6Button.Web).Kind != ActionKind.Default);
        }

        public static void Apply(AppConfig c)
        {
            bool needed = c.RemapEnabled && Needed(c);
            try
            {
                if (needed)
                    using (var k = Registry.CurrentUser.CreateSubKey(AppKey))
                    {
                        string cur = k.GetValue("ShellExecute") as string;
                        if (cur != null && !IsOurs(cur)) return; // someone else's setting: leave it
                        if (cur != NoopCommand) k.SetValue("ShellExecute", NoopCommand);
                    }
                else Remove();
            }
            catch (Exception ex) { Log.Write("AppKey: " + ex.Message); }
        }

        public static void Remove()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(AppKey))
                    if (k == null || !IsOurs(k.GetValue("ShellExecute") as string)) return;
                Registry.CurrentUser.DeleteSubKey(AppKey, false);
            }
            catch (Exception ex) { Log.Write("AppKey remove: " + ex.Message); }
        }

        // What Explorer would have done: start the default browser on its home page.
        // (Sending the Browser Home key would hit our own AppKey block again.)
        public static void OpenBrowser()
        {
            try
            {
                string progId;
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice"))
                    progId = k == null ? null : k.GetValue("ProgId") as string;
                string cmd = null;
                if (progId != null)
                    using (var k = Registry.ClassesRoot.OpenSubKey(progId + @"\shell\open\command"))
                        cmd = k == null ? null : k.GetValue(null) as string;
                if (string.IsNullOrWhiteSpace(cmd)) { System.Diagnostics.Process.Start("https://www.google.com"); return; }
                // command line looks like "C:\…\chrome.exe" --single-argument %1 → keep only the exe
                cmd = cmd.Trim();
                string exe = cmd.StartsWith("\"") ? cmd.Substring(1, cmd.IndexOf('"', 1) - 1) : cmd.Split(' ')[0];
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true });
            }
            catch (Exception ex) { Log.Write("open browser: " + ex.Message); }
        }

        static bool IsOurs(string cmd)
        {
            return cmd != null && cmd.IndexOf("G6Tool.exe\" --noop", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
