using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace G6Tool
{
    // Battery over Bluetooth LE (standard Battery Service 0x180F / Battery Level 0x2A19).
    // The G6 answers a plain read with ATT error 0x0A, so we also subscribe to notifications
    // and show the value if the mouse ever pushes one. Nothing is available over 2.4G.
    internal sealed class BatteryWatcher : IDisposable
    {
        readonly SynchronizationContext ui;
        BluetoothLEDevice device;
        GattCharacteristic level; // kept referenced so the subscription stays alive
        string currentPath;
        int busy;

        public int? Percent { get; private set; }
        public string Note { get; private set; }
        public bool Connected { get; private set; }
        // no BT device to talk to (not paired / not found), as opposed to a device that will not report
        public bool NoDevice { get; private set; }
        public event Action Changed;

        public BatteryWatcher()
        {
            ui = SynchronizationContext.Current ?? new SynchronizationContext();
            Note = L.T("ไม่มีข้อมูล", "no data");
            NoDevice = true;
        }

        // called by the UI every few seconds with the current BT HID path (or null)
        public void Update(string btPath)
        {
            if (btPath == null) { if (currentPath != null) { NoDevice = true; Reset(L.T("ไม่ได้ต่อ Bluetooth", "Bluetooth not connected")); } return; }
            if (btPath == currentPath || Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
            currentPath = btPath;
            Task.Run(() => ConnectAsync(btPath)).ContinueWith(t => Interlocked.Exchange(ref busy, 0));
        }

        public static ulong? AddressFromPath(string path)
        {
            var m = Regex.Match(path ?? "", @"_([0-9a-f]{12})(?:&col|#)", RegexOptions.IgnoreCase);
            return m.Success ? Convert.ToUInt64(m.Groups[1].Value, 16) : (ulong?)null;
        }

        async Task ConnectAsync(string path)
        {
            try
            {
                ulong? addr = AddressFromPath(path);
                if (addr == null) { NoDevice = false; Set(null, L.T("อ่านที่อยู่ Bluetooth ไม่ได้", "cannot read the Bluetooth address")); return; }
                Cleanup();
                device = await Await(BluetoothLEDevice.FromBluetoothAddressAsync(addr.Value));
                NoDevice = device == null;
                if (device == null) { Set(null, L.T("ไม่พบอุปกรณ์ BT", "BT device not found")); return; }
                Connected = device.ConnectionStatus == BluetoothConnectionStatus.Connected;
                device.ConnectionStatusChanged += (d, o) =>
                {
                    Connected = d.ConnectionStatus == BluetoothConnectionStatus.Connected;
                    Raise();
                };

                var svc = await Await(device.GetGattServicesForUuidAsync(GattServiceUuids.Battery, BluetoothCacheMode.Uncached));
                if (svc.Status != GattCommunicationStatus.Success || svc.Services.Count == 0) { Set(null, L.T("เมาส์ไม่มีบริการแบต", "mouse has no battery service")); return; }
                var chars = await Await(svc.Services[0].GetCharacteristicsForUuidAsync(GattCharacteristicUuids.BatteryLevel));
                if (chars.Status != GattCommunicationStatus.Success || chars.Characteristics.Count == 0) { Set(null, L.T("เมาส์ไม่มีช่องระดับแบต", "mouse has no battery level")); return; }
                level = chars.Characteristics[0];
                level.ValueChanged += (c, e) => Set(ReadByte(e.CharacteristicValue), null);

                var read = await Await(level.ReadValueAsync(BluetoothCacheMode.Uncached));
                if (read.Status == GattCommunicationStatus.Success) Set(ReadByte(read.Value), null);
                else Log.Write("battery read: " + read.Status + " att=" + read.ProtocolError);

                var sub = await Await(level.WriteClientCharacteristicConfigurationDescriptorAsync(
                    GattClientCharacteristicConfigurationDescriptorValue.Notify));
                Log.Write("battery notify subscribe: " + sub);
                if (Percent == null)
                    Set(null, sub == GattCommunicationStatus.Success ? L.T("รอเมาส์ส่งค่า (BT)", "waiting for the mouse (BT)") : L.T("เมาส์ไม่ให้อ่านแบต", "mouse does not share battery"));
            }
            catch (Exception ex)
            {
                Log.Write("battery: " + ex.Message);
                Set(null, L.T("อ่านแบตไม่ได้", "cannot read battery"));
            }
        }

        // Our own awaiter: the stock one in System.Runtime.WindowsRuntime needs Windows.winmd (SDK only).
        static Task<T> Await<T>(IAsyncOperation<T> op)
        {
            var tcs = new TaskCompletionSource<T>();
            op.Completed = (o, status) =>
            {
                if (status == AsyncStatus.Completed) tcs.TrySetResult(o.GetResults());
                else if (status == AsyncStatus.Error) tcs.TrySetException(o.ErrorCode);
                else tcs.TrySetCanceled();
            };
            return tcs.Task;
        }

        static int? ReadByte(IBuffer b)
        {
            if (b == null || b.Length < 1) return null;
            using (var r = DataReader.FromBuffer(b)) return r.ReadByte();
        }

        void Set(int? percent, string note)
        {
            if (percent != null) Percent = percent;
            Note = percent != null ? null : note;
            Raise();
        }

        void Reset(string note)
        {
            Cleanup();
            currentPath = null;
            Percent = null;
            Connected = false;
            Note = note;
            Raise();
        }

        void Raise()
        {
            var h = Changed;
            if (h != null) ui.Post(_ => h(), null);
        }

        void Cleanup()
        {
            level = null;
            if (device != null) { device.Dispose(); device = null; }
        }

        public void Dispose() { Cleanup(); }
    }
}
