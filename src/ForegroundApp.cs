using System;
using System.Collections.Generic;
using System.Text;

namespace G6Tool
{
    // File name (e.g. "ARCHICAD.exe") of the program that owns the foreground window.
    // Called from the hook on every remappable press, so names are cached per process
    // (pid + start time, because pids are reused).
    internal static class ForegroundApp
    {
        static readonly object Gate = new object();
        static readonly Dictionary<uint, KeyValuePair<long, string>> Cache = new Dictionary<uint, KeyValuePair<long, string>>();

        public static string ExeName()
        {
            uint pid;
            Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
            return pid == 0 ? null : ExeName(pid);
        }

        public static string ExeName(uint pid)
        {
            IntPtr h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                long created, exit, kernel, user;
                Native.GetProcessTimes(h, out created, out exit, out kernel, out user);
                lock (Gate)
                {
                    KeyValuePair<long, string> hit;
                    if (Cache.TryGetValue(pid, out hit) && hit.Key == created) return hit.Value;
                }
                var sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                string name = Native.QueryFullProcessImageName(h, 0, sb, ref size) ? System.IO.Path.GetFileName(sb.ToString()) : null;
                lock (Gate)
                {
                    if (Cache.Count > 256) Cache.Clear();
                    Cache[pid] = new KeyValuePair<long, string>(created, name);
                }
                return name;
            }
            finally { Native.CloseHandle(h); }
        }
    }
}
