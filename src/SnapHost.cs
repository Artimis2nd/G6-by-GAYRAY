using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using ArtimisSnap;

namespace G6Tool
{
    // Hosts the embedded Artimis-Snap capture overlay inside G6Tool.
    // Pauses the G6 input hook while capturing so left-drag, right-click mode toggle,
    // and middle-click quick copy work natively without triggering remapped actions.
    internal static class SnapHost
    {
        static bool active;
        public static bool IsActive { get { return active; } }
        public static string Version { get { return SnapInfo.AppVersion; } }

        public static void Capture(InputHook hook, int delayMs = 0)
        {
            if (active) return;
            active = true;
            if (hook != null) hook.Paused = true;
            try
            {
                if (delayMs > 0)
                {
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(delayMs);
                }
                using (var form = new CaptureOverlayForm())
                {
                    form.ShowDialog();
                }
            }
            catch (Exception ex)
            {
                Log.Write("snap failed: " + ex.Message);
            }
            finally
            {
                if (hook != null) hook.Paused = false;
                active = false;
            }
        }

        public static void OpenCapturesFolder()
        {
            try
            {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Captures");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Write("open captures failed: " + ex.Message);
            }
        }
    }
}
