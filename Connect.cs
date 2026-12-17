using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Radio = Windows.Devices.Radios.Radio;
using RadioKind = Windows.Devices.Radios.RadioKind;
using RadioState = Windows.Devices.Radios.RadioState;
using RadioAccess = Windows.Devices.Radios.RadioAccessStatus;
using DeviceInformation = Windows.Devices.Enumeration.DeviceInformation;
using BluetoothDevice = Windows.Devices.Bluetooth.BluetoothDevice;
using BluetoothLEDevice = Windows.Devices.Bluetooth.BluetoothLEDevice;
using BluetoothStatus = Windows.Devices.Bluetooth.BluetoothConnectionStatus;
using WinNet = Windows.Networking.Connectivity;

static class Audio
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class Enumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr list);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        [PreserveSig] int OpenPropertyStore(int access, out IStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out Key key);
        [PreserveSig] int GetValue(ref Key key, out Variant value);
    }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr p);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr p);
        [PreserveSig] int GetChannelCount(out int n);
        [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float db);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(int channel, float db, ref Guid context);
        [PreserveSig] int SetChannelVolumeLevelScalar(int channel, float level, ref Guid context);
        [PreserveSig] int GetChannelVolumeLevel(int channel, out float db);
        [PreserveSig] int GetChannelVolumeLevelScalar(int channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct Key { public Guid Id; public int Pid; }
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct Variant { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public IntPtr Pointer; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant v);

    static IEnumerator all;
    static IVolume volume;
    static string id;
    static Guid none = Guid.Empty;
    public static string Name = "";

    // Находит устройство, выбранное в Windows для вывода звука.
    public static bool Find()
    {
        if (all == null) all = (IEnumerator)new Enumerator();
        IDevice d;
        if (all.GetDefaultAudioEndpoint(0, 1, out d) != 0 || d == null) { Drop(); return false; }
        try
        {
            string now;
            if (d.GetId(out now) != 0) { Drop(); return false; }
            if (now == id && volume != null) return true;
            Drop();
            Guid iid = typeof(IVolume).GUID;
            object o;
            if (d.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return false;
            volume = (IVolume)o;
            id = now;
            Name = Title(d);
            return true;
        }
        finally { Marshal.ReleaseComObject(d); }
    }
    static void Drop()
    {
        if (volume != null) Marshal.ReleaseComObject(volume);
        volume = null; id = null; Name = "";
    }
    static string Title(IDevice d)
    {
        IStore s;
        if (d.OpenPropertyStore(0, out s) != 0) return "";
        try
        {
            Key k = new Key { Id = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 14 };
            Variant v;
            if (s.GetValue(ref k, out v) != 0) return "";
            string t = v.Type == 31 ? Marshal.PtrToStringUni(v.Pointer) : "";
            PropVariantClear(ref v);
            return t;
        }
        finally { Marshal.ReleaseComObject(s); }
    }
    public static bool Get(out double level, out bool mute)
    {
        float f = 0;
        mute = false;
        bool ok = volume != null && volume.GetMasterVolumeLevelScalar(out f) == 0 && volume.GetMute(out mute) == 0;
        level = f;
        return ok;
    }
    public static void Set(double level)
    {
        if (volume != null) volume.SetMasterVolumeLevelScalar((float)Math.Max(0, Math.Min(1, level)), ref none);
    }
    public static void Mute(bool on) { if (volume != null) volume.SetMute(on, ref none); }
}

class SoundWidget : Section
{
    const double BarWidth = Inner - 34 - 70;
    readonly TextBlock device = Right(Text(11, Gray, ""));
    readonly TextBlock icon = Text(20, White, "");
    readonly TextBlock value = Right(Big(24, "—"));
    readonly Border fill = new Border { Background = White, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
    readonly Grid track = new Grid { Height = 28, Width = BarWidth, Background = Brushes.Transparent, Cursor = Cursors.Hand };
    int tick;

    public SoundWidget()
    {
        Grid head = Widths(60, 0);
        Put(head, Text(13, Gray, "Звук"), 0);
        Put(head, device, 1);
        Body.Children.Add(head);

        icon.FontFamily = new FontFamily("Segoe MDL2 Assets");
        Border button = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = icon, ToolTip = "Включить или выключить звук" };
        button.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            e.Handled = true;
            double v; bool m;
            if (Audio.Get(out v, out m)) Audio.Mute(!m);
            Show();
        };
        track.Children.Add(new Border { Background = Line, Height = 6, Child = fill, VerticalAlignment = VerticalAlignment.Center });
        track.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; track.CaptureMouse(); Move(e); };
        track.MouseMove += delegate(object s, MouseEventArgs e) { if (track.IsMouseCaptured) Move(e); };
        track.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; track.ReleaseMouseCapture(); };
        track.MouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
            e.Handled = true;
            double v; bool m;
            if (Audio.Get(out v, out m)) Audio.Set(v + (e.Delta > 0 ? 0.02 : -0.02));
            Show();
        };
        Grid g = Widths(34, BarWidth, 70);
        g.Margin = new Thickness(0, 2, 0, 0);
        Put(g, button, 0);
        Put(g, track, 1);
        Put(g, value, 2);
        Body.Children.Add(g);

        Tick();
        DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        t.Tick += delegate { Tick(); };
        t.Start();
    }
    void Move(MouseEventArgs e) { Audio.Set(e.GetPosition(track).X / BarWidth); Show(); }
    void Tick()
    {
        try
        {
            if (tick++ % 5 == 0) { Audio.Find(); device.Text = Audio.Name; }
            Show();
        }
        catch (COMException) { }
        catch (InvalidCastException) { }
    }
    void Show()
    {
        double v; bool mute;
        bool ok = Audio.Get(out v, out mute);
        value.Text = ok ? Math.Round(v * 100) + "%" : "—";
        icon.Text = !ok || mute ? "" : "";
        fill.Width = ok ? BarWidth * v : 0;
        fill.Opacity = value.Opacity = mute ? 0.4 : 1;
        if (!ok) device.Text = "Нет устройства";
    }
}

class RadioWidget : Section
{
    class Item
    {
        public RadioKind Kind;
        public TextBlock Note;
        public Border Switch, Dot;
        public bool On, Busy;
    }
    readonly Item wifi, blue;

    public RadioWidget()
    {
        Grid g = Columns(2);
        wifi = Add(g, 0, "Wi-Fi", RadioKind.WiFi);
        blue = Add(g, 1, "Bluetooth", RadioKind.Bluetooth);
        Body.Children.Add(g);
        Every(4, 4, Sample);
    }

    Item Add(Grid parent, int column, string name, RadioKind kind)
    {
        Item it = new Item { Kind = kind, Note = Text(11, Gray, "…") };
        it.Dot = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Margin = new Thickness(3, 0, 3, 0), VerticalAlignment = VerticalAlignment.Center };
        it.Switch = new Border { Width = 36, Height = 20, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1),
            BorderBrush = White, Child = it.Dot, Cursor = Cursors.Hand, Visibility = Visibility.Hidden };
        it.Switch.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Toggle(it); };
        Grid head = Widths(0, 36);
        Put(head, Text(15, White, name), 0);
        Put(head, it.Switch, 1);
        StackPanel p = new StackPanel { Margin = column == 0 ? new Thickness(0, 0, 14, 0) : new Thickness(14, 0, 0, 0) };
        p.Children.Add(head);
        it.Note.Margin = new Thickness(0, 2, 0, 0);
        p.Children.Add(it.Note);
        Put(parent, p, column);
        Paint(it, false);
        return it;
    }
    static void Paint(Item it, bool on)
    {
        it.On = on;
        it.Switch.Background = on ? White : Brushes.Transparent;
        it.Dot.Background = on ? Brushes.Black : White;
        it.Dot.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }

    static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op)
    {
        while (op.Status == Windows.Foundation.AsyncStatus.Started) Thread.Sleep(15);
        return op.GetResults();
    }

    void Toggle(Item it)
    {
        if (it.Busy) return;
        it.Busy = true;
        bool want = !it.On;
        it.Note.Text = want ? "Включаю…" : "Выключаю…";
        Thread t = new Thread(delegate()
        {
            string fail = null;
            try
            {
                if (Wait(Radio.RequestAccessAsync()) != RadioAccess.Allowed) fail = "Windows не разрешает";
                else
                    foreach (Radio r in Wait(Radio.GetRadiosAsync()))
                        if (r.Kind == it.Kind && Wait(r.SetStateAsync(want ? RadioState.On : RadioState.Off)) != RadioAccess.Allowed)
                            fail = "Не получилось";
            }
            catch (Exception) { fail = "Не получилось"; }
            Ui(delegate
            {
                if (fail == null) { Paint(it, want); it.Note.Text = want ? "Включён" : "Выключен"; }
                else it.Note.Text = fail;
                it.Busy = false;
            });
        });
        t.IsBackground = true;
        t.Start();
    }

    bool Sample()
    {
        Radio w = null, b = null;
        foreach (Radio r in Wait(Radio.GetRadiosAsync()))
            if (r.Kind == RadioKind.WiFi) w = r; else if (r.Kind == RadioKind.Bluetooth) b = r;
        Apply(wifi, w, w != null && w.State == RadioState.On ? Network() : null);
        Apply(blue, b, b != null && b.State == RadioState.On ? Devices() : null);
        return true;
    }
    void Apply(Item it, Radio r, string note)
    {
        bool on = r != null && r.State == RadioState.On;
        Ui(delegate
        {
            if (it.Busy) return;
            it.Switch.Visibility = r == null ? Visibility.Hidden : Visibility.Visible;
            Paint(it, on);
            it.Note.Text = r == null ? "Нет адаптера" : on ? note : "Выключен";
        });
    }
    static string Network()
    {
        try
        {
            foreach (WinNet.ConnectionProfile p in WinNet.NetworkInformation.GetConnectionProfiles())
                if (p.IsWlanConnectionProfile && p.GetNetworkConnectivityLevel() != WinNet.NetworkConnectivityLevel.None) return p.ProfileName;
        }
        catch (Exception) { return "Включён"; }
        return "Не подключён";
    }
    static string Devices()
    {
        List<string> names = new List<string>();
        string[] queries = { BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothStatus.Connected),
            BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothStatus.Connected) };
        foreach (string q in queries)
            foreach (DeviceInformation d in Wait(DeviceInformation.FindAllAsync(q)))
                if (!string.IsNullOrEmpty(d.Name) && !names.Contains(d.Name)) names.Add(d.Name);
        return names.Count == 0 ? "Нет устройств" : string.Join(", ", names.ToArray());
    }
}
