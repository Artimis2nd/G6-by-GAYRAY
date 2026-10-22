using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace G6Tool
{
    public enum G6Mode { None, Wired, Dongle, Bluetooth }

    // Watches which G6 interfaces are present and what the mouse sends (Raw Input, read-only).
    // Raw Input reports the real device, so it drives the button highlight and "last active" mode.
    internal sealed class G6Monitor : NativeWindow, IDisposable
    {
        public const string WiredId = "vid_1d57&pid_130f";
        public const string DongleId = "vid_3151&pid_3020";
        public const string BluetoothId = "vid&021235_pid&aa22";
        const ushort UsageAcHome = 0x0223;

        readonly Dictionary<IntPtr, G6Mode> deviceModes = new Dictionary<IntPtr, G6Mode>();
        readonly Timer pollTimer = new Timer { Interval = 2000 };
        readonly IntPtr buffer = Marshal.AllocHGlobal(2048);
        readonly int headerSize = Marshal.SizeOf(typeof(Native.RAWINPUTHEADER));
        bool webDown;

        public bool WiredPresent { get; private set; }
        public bool DonglePresent { get; private set; }
        public bool BluetoothPresent { get; private set; }
        public string BluetoothPath { get; private set; }
        public G6Mode LastActive { get; private set; }
        public DateTime LastActiveTime { get; private set; }

        public event Action<G6Button, bool, G6Mode> ButtonChanged;
        public event Action StatusChanged;

        public G6Monitor()
        {
            CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // message-only window
            var rid = new[]
            {
                Dev(0x01, 0x02), // mouse
                Dev(0x01, 0x06), // keyboard (Desktop button = Win+D)
                Dev(0x0C, 0x01), // consumer control (Web button = AC Home)
            };
            if (!Native.RegisterRawInputDevices(rid, (uint)rid.Length, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICE))))
                Log.Write("RegisterRawInputDevices failed " + Marshal.GetLastWin32Error());
            pollTimer.Tick += (s, e) => Poll();
            pollTimer.Start();
            Poll();
        }

        Native.RAWINPUTDEVICE Dev(ushort page, ushort usage)
        {
            return new Native.RAWINPUTDEVICE { usUsagePage = page, usUsage = usage, dwFlags = Native.RIDEV_INPUTSINK, hwndTarget = Handle };
        }

        public G6Mode CurrentMode
        {
            get
            {
                if (WiredPresent) return G6Mode.Wired;
                bool recent = (DateTime.Now - LastActiveTime).TotalMinutes < 15;
                if (recent && LastActive == G6Mode.Dongle && DonglePresent) return G6Mode.Dongle;
                if (recent && LastActive == G6Mode.Bluetooth && BluetoothPresent) return G6Mode.Bluetooth;
                if (DonglePresent && !BluetoothPresent) return G6Mode.Dongle;
                if (BluetoothPresent && !DonglePresent) return G6Mode.Bluetooth;
                return G6Mode.None;
            }
        }

        public string ModeText
        {
            get
            {
                switch (CurrentMode)
                {
                    case G6Mode.Wired: return L.T("เสียบสาย USB", "USB cable");
                    case G6Mode.Dongle: return L.T("ไร้สาย 2.4G", "2.4G wireless");
                    case G6Mode.Bluetooth: return "Bluetooth";
                }
                if (DonglePresent && BluetoothPresent) return L.T("2.4G หรือ BT (ขยับเมาส์เพื่อระบุ)", "2.4G or BT (move the mouse)");
                return L.T("ไม่พบเมาส์ G6", "G6 not found");
            }
        }

        void Poll()
        {
            bool w = false, d = false, b = false;
            string btPath = null;
            foreach (string p in HidPaths())
            {
                string l = p.ToLowerInvariant();
                if (l.Contains(WiredId)) w = true;
                else if (l.Contains(DongleId)) d = true;
                else if (l.Contains(BluetoothId)) { b = true; btPath = l; }
            }
            if (w != WiredPresent || d != DonglePresent || b != BluetoothPresent)
            {
                WiredPresent = w; DonglePresent = d; BluetoothPresent = b; BluetoothPath = btPath;
                deviceModes.Clear();
                Changed();
            }
        }

        static IEnumerable<string> HidPaths()
        {
            Guid g;
            Native.HidD_GetHidGuid(out g);
            IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            var list = new List<string>();
            try
            {
                var data = new Native.SP_DEVICE_INTERFACE_DATA { cbSize = (uint)Marshal.SizeOf(typeof(Native.SP_DEVICE_INTERFACE_DATA)) };
                for (uint i = 0; Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref data); i++)
                {
                    uint need;
                    Native.SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out need, IntPtr.Zero);
                    IntPtr detail = Marshal.AllocHGlobal((int)need);
                    try
                    {
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6); // cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W
                        if (Native.SetupDiGetDeviceInterfaceDetail(set, ref data, detail, need, out need, IntPtr.Zero))
                            list.Add(Marshal.PtrToStringUni(detail + 4));
                    }
                    finally { Marshal.FreeHGlobal(detail); }
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return list;
        }

        G6Mode ModeOf(IntPtr hDevice)
        {
            G6Mode m;
            if (deviceModes.TryGetValue(hDevice, out m)) return m;
            uint size = 512;
            var sb = new StringBuilder((int)size);
            Native.GetRawInputDeviceInfo(hDevice, Native.RIDI_DEVICENAME, sb, ref size);
            string name = sb.ToString().ToLowerInvariant();
            m = name.Contains(WiredId) ? G6Mode.Wired
              : name.Contains(DongleId) ? G6Mode.Dongle
              : name.Contains(BluetoothId) ? G6Mode.Bluetooth : G6Mode.None;
            deviceModes[hDevice] = m;
            return m;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_INPUT) OnInput(m.LParam);
            base.WndProc(ref m);
        }

        void OnInput(IntPtr hRaw)
        {
            uint size = 2048;
            if (Native.GetRawInputData(hRaw, Native.RID_INPUT, buffer, ref size, (uint)headerSize) == uint.MaxValue) return;
            var hdr = (Native.RAWINPUTHEADER)Marshal.PtrToStructure(buffer, typeof(Native.RAWINPUTHEADER));
            G6Mode mode = ModeOf(hdr.hDevice);
            if (mode == G6Mode.None) return;
            IntPtr body = buffer + headerSize;

            if (mode != LastActive || (DateTime.Now - LastActiveTime).TotalSeconds > 5)
            {
                bool modeChanged = mode != LastActive;
                LastActive = mode;
                LastActiveTime = DateTime.Now;
                if (modeChanged) Changed();
            }
            else LastActiveTime = DateTime.Now;

            if (hdr.dwType == Native.RIM_TYPEMOUSE)
            {
                ushort f = (ushort)Marshal.ReadInt16(body, 4);
                short wheel = Marshal.ReadInt16(body, 6);
                Bit(f, 0x0001, 0x0002, G6Button.Left, mode);
                Bit(f, 0x0004, 0x0008, G6Button.Right, mode);
                Bit(f, 0x0010, 0x0020, G6Button.Middle, mode);
                Bit(f, 0x0040, 0x0080, G6Button.Back, mode);
                Bit(f, 0x0100, 0x0200, G6Button.Forward, mode);
                if ((f & 0x0400) != 0) Fire(wheel > 0 ? G6Button.WheelUp : G6Button.WheelDown, true, mode);
            }
            else if (hdr.dwType == Native.RIM_TYPEKEYBOARD)
            {
                ushort flags = (ushort)Marshal.ReadInt16(body, 2);
                ushort vk = (ushort)Marshal.ReadInt16(body, 6);
                // keys are never logged; only the Win key (sent by the G6 Desktop button) matters here
                if (vk == 0x5B || vk == 0x5C) Fire(G6Button.Desktop, (flags & 1) == 0, mode);
            }
            else if (hdr.dwType == Native.RIM_TYPEHID)
            {
                int each = Marshal.ReadInt32(body, 0), count = Marshal.ReadInt32(body, 4);
                for (int i = 0; i < count; i++)
                {
                    var rep = new byte[each];
                    Marshal.Copy(body + 8 + i * each, rep, 0, each);
                    bool home = false;
                    for (int j = 0; j + 1 < rep.Length; j++)
                        if ((rep[j] | rep[j + 1] << 8) == UsageAcHome) home = true;
                    if (home != webDown) { webDown = home; Fire(G6Button.Web, home, mode); }
                }
            }
        }

        void Bit(ushort flags, ushort downBit, ushort upBit, G6Button b, G6Mode mode)
        {
            if ((flags & downBit) != 0) Fire(b, true, mode);
            if ((flags & upBit) != 0) Fire(b, false, mode);
        }

        void Fire(G6Button b, bool down, G6Mode mode)
        {
            var h = ButtonChanged;
            if (h != null) h(b, down, mode);
        }

        void Changed()
        {
            var h = StatusChanged;
            if (h != null) h();
        }

        public void Dispose()
        {
            pollTimer.Dispose();
            DestroyHandle();
            Marshal.FreeHGlobal(buffer);
        }
    }
}
