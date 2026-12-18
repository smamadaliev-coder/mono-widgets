using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

static class N
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public RECT rc; public IntPtr lParam; }
    [StructLayout(LayoutKind.Sequential)] public struct MEM { public uint length, load; public ulong a, b, c, d, e, f, g; }
    public delegate bool MonEnum(IntPtr mon, IntPtr hdc, ref RECT r, IntPtr data);
    [DllImport("shell32.dll")] public static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint tid);
    [DllImport("user32.dll")] public static extern bool LockWorkStation();
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonEnum cb, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEM m);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("powrprof.dll")] public static extern bool SetSuspendState(bool hibernate, bool force, bool wakeup);
}

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator { int EnumAudioEndpoints(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice dev); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    int RegisterControlChangeNotify(IntPtr p); int UnregisterControlChangeNotify(IntPtr p); int GetChannelCount(out int c);
    int SetMasterVolumeLevel(float l, ref Guid g); int SetMasterVolumeLevelScalar(float l, ref Guid g);
    int GetMasterVolumeLevel(out float l); int GetMasterVolumeLevelScalar(out float l);
    int SetChannelVolumeLevel(uint c, float l, ref Guid g); int SetChannelVolumeLevelScalar(uint c, float l, ref Guid g);
    int GetChannelVolumeLevel(uint c, out float l); int GetChannelVolumeLevelScalar(uint c, out float l);
    int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}

static class Volume
{
    static Guid none = Guid.Empty;
    static IAudioEndpointVolume Ep()
    {
        try
        {
            IMMDeviceEnumerator en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            IMMDevice dev;
            if (en.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null) return null;
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            object o;
            if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return null;
            return (IAudioEndpointVolume)o;
        }
        catch (Exception) { return null; }
    }
    public static int Get() { IAudioEndpointVolume e = Ep(); float l = 0; if (e != null) e.GetMasterVolumeLevelScalar(out l); return (int)Math.Round(l * 100); }
    public static void Set(int v) { IAudioEndpointVolume e = Ep(); if (e != null) { e.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, v)) / 100f, ref none); if (v > 0) e.SetMute(false, ref none); } }
    public static bool Muted() { IAudioEndpointVolume e = Ep(); bool m = false; if (e != null) e.GetMute(out m); return m; }
    public static void Mute(bool m) { IAudioEndpointVolume e = Ep(); if (e != null) e.SetMute(m, ref none); }
    public static string Glyph()
    {
        if (Muted()) return "";
        int v = Get();
        return v == 0 ? "" : v < 34 ? "" : v < 67 ? "" : "";
    }
}

static class Autorun
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    public class Item { public string Name, Command; public bool On; }

    public static List<Item> List()
    {
        List<Item> list = new List<Item>();
        using (Microsoft.Win32.RegistryKey run = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
        using (Microsoft.Win32.RegistryKey ok = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ApprovedKey))
        {
            if (run == null) return list;
            foreach (string n in run.GetValueNames())
            {
                if (n == "") continue;
                bool on = true;
                byte[] b = ok == null ? null : ok.GetValue(n) as byte[];
                if (b != null && b.Length > 0 && (b[0] & 1) == 1) on = false;
                list.Add(new Item { Name = n, Command = Convert.ToString(run.GetValue(n)), On = on });
            }
        }
        list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return list;
    }

    public static void Switch(string name, bool on)
    {
        using (Microsoft.Win32.RegistryKey ok = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ApprovedKey))
        {
            byte[] b = new byte[12];
            b[0] = (byte)(on ? 2 : 3);
            if (!on) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(b, 4);
            ok.SetValue(name, b, Microsoft.Win32.RegistryValueKind.Binary);
        }
    }

    public static void Add(string file)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension(file);
        using (Microsoft.Win32.RegistryKey run = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
            run.SetValue(name, "\"" + file + "\"");
        Switch(name, true);
    }

    public static void Remove(string name)
    {
        using (Microsoft.Win32.RegistryKey run = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
            if (run != null) run.DeleteValue(name, false);
        using (Microsoft.Win32.RegistryKey ok = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ApprovedKey, true))
            if (ok != null) ok.DeleteValue(name, false);
    }
}

static class Ui
{
    public static readonly FontFamily Text = new FontFamily("Segoe UI");
    public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
    public static readonly FontFamily Emoji = new FontFamily("Segoe UI Emoji");
    public static Brush C(byte a, byte r, byte g, byte b) { SolidColorBrush s = new SolidColorBrush(Color.FromArgb(a, r, g, b)); s.Freeze(); return s; }
    public static readonly Brush Fg = C(255, 236, 236, 236), Dim = C(140, 236, 236, 236), Hover = C(36, 255, 255, 255),
        CardBg = C(238, 30, 32, 40), Line = C(28, 255, 255, 255), Blue = C(255, 47, 111, 224), BarBg = C(150, 16, 18, 24);

    public static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch (Exception) { }
    }
    public static void Keys(params byte[] vks)
    {
        foreach (byte k in vks) N.keybd_event(k, 0, 0, UIntPtr.Zero);
        for (int i = vks.Length - 1; i >= 0; i--) N.keybd_event(vks[i], 0, 2, UIntPtr.Zero);
    }

    public static Border Item(UIElement child, Action click)
    {
        Border b = new Border { Child = child, Padding = new Thickness(8, 1, 8, 2), Margin = new Thickness(2, 0, 2, 0), CornerRadius = new CornerRadius(5),
            Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center };
        b.MouseEnter += delegate { b.Background = Hover; };
        b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
        if (click != null) b.MouseLeftButtonUp += delegate { click(); };
        return b;
    }
    public static TextBlock T(string s, bool bold = false)
    {
        return new TextBlock { Text = s, Foreground = Fg, FontFamily = Text, FontSize = 13.5, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
    }
    public static TextBlock I(string glyph)
    {
        return new TextBlock { Text = glyph, Foreground = Fg, FontFamily = Icons, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
    }

    public static Popup Card(UIElement target, UIElement content, bool right)
    {
        Popup p = new Popup { PlacementTarget = target, Placement = right ? PlacementMode.Custom : PlacementMode.Bottom, StaysOpen = false,
            AllowsTransparency = true, VerticalOffset = 4, PopupAnimation = PopupAnimation.Fade };
        if (right)
            p.CustomPopupPlacementCallback = (popup, t, off) => new[] { new CustomPopupPlacement(new Point(t.Width - popup.Width, t.Height + 4), PopupPrimaryAxis.Horizontal) };
        p.Child = new Border { Child = content, Background = CardBg, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(6) };
        return p;
    }

    public class Entry { public string Name, Key; public Action Do; public Entry(string n, string k, Action d) { Name = n; Key = k; Do = d; } }

    public static Popup Menu(UIElement target, params Entry[] items)
    {
        StackPanel list = new StackPanel { MinWidth = 240 };
        Popup p = Card(target, list, false);
        foreach (Entry e in items)
        {
            if (e == null) { list.Children.Add(new Border { Height = 1, Background = Line, Margin = new Thickness(4, 5, 4, 5) }); continue; }
            DockPanel row = new DockPanel();
            if (e.Key != null) { TextBlock k = T(e.Key); k.Foreground = Dim; k.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(k, Dock.Right); row.Children.Add(k); }
            row.Children.Add(T(e.Name));
            Border b = new Border { Child = row, Padding = new Thickness(10, 4, 10, 5), CornerRadius = new CornerRadius(6), Background = Brushes.Transparent };
            b.MouseEnter += delegate { b.Background = Blue; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            Action act = e.Do;
            b.MouseLeftButtonUp += delegate { p.IsOpen = false; if (act != null) act(); };
            list.Children.Add(b);
        }
        return p;
    }
}

static class State
{
    public static string AppName = "Рабочий стол", Lang = "", Weather = "", Load = "";
    public static IntPtr LastWindow = IntPtr.Zero;
    public static string NetGlyph = "";
    public static bool NetUp = true;
    static long pIdle, pTotal;
    static readonly Dictionary<uint, string> names = new Dictionary<uint, string>();
    static readonly int myPid = Process.GetCurrentProcess().Id;

    public static void Tick()
    {
        IntPtr fg = N.GetForegroundWindow();
        if (fg != IntPtr.Zero)
        {
            uint pid; uint tid = N.GetWindowThreadProcessId(fg, out pid);
            if (pid != myPid)
            {
                StringBuilder cls = new StringBuilder(64); N.GetClassName(fg, cls, 64);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") { AppName = "Рабочий стол"; LastWindow = IntPtr.Zero; }
                else { AppName = Name(pid); LastWindow = fg; }
                int lcid = (int)((long)N.GetKeyboardLayout(tid) & 0xFFFF);
                try { Lang = new CultureInfo(lcid).TwoLetterISOLanguageName.ToUpperInvariant(); } catch (Exception) { }
            }
        }
    }

    static string Name(uint pid)
    {
        string n;
        if (names.TryGetValue(pid, out n)) return n;
        n = "Программа";
        try
        {
            Process p = Process.GetProcessById((int)pid);
            n = p.ProcessName;
            try
            {
                string d = p.MainModule.FileVersionInfo.FileDescription;
                if (!string.IsNullOrWhiteSpace(d)) n = d.Trim();
            }
            catch (Exception) { }
            if (n.Equals("explorer", StringComparison.OrdinalIgnoreCase) || n == "Windows Explorer" || n == "Проводник") n = "Проводник";
            if (n.Length > 40) n = n.Substring(0, 40);
        }
        catch (Exception) { }
        names[pid] = n;
        return n;
    }

    public static void Slow()
    {
        long idle, kernel, user;
        int cpu = 0;
        if (N.GetSystemTimes(out idle, out kernel, out user))
        {
            long total = kernel + user, dt = total - pTotal, di = idle - pIdle;
            if (pTotal != 0 && dt > 0) cpu = (int)Math.Round(100.0 * (dt - di) / dt);
            pIdle = idle; pTotal = total;
        }
        N.MEM m = new N.MEM(); m.length = (uint)Marshal.SizeOf(typeof(N.MEM));
        int ram = N.GlobalMemoryStatusEx(ref m) ? (int)m.load : 0;
        Load = "CPU " + Math.Max(0, Math.Min(100, cpu)) + "% · RAM " + ram + "%";

        bool eth = false, wifi = false;
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.Description.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0
                    || ni.Description.IndexOf("TAP", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet) eth = true;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) wifi = true;
            }
        }
        catch (Exception) { }
        NetUp = eth || wifi;
        NetGlyph = eth ? "" : "";
    }

    static readonly string Dir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

    public static void FetchWeather()
    {
        try
        {
            string city = "Ташкент", lat = "41.31", lon = "69.24";
            string ini = System.IO.Path.Combine(Dir, "settings.ini");
            if (File.Exists(ini))
                foreach (string line in File.ReadAllLines(ini, Encoding.UTF8))
                {
                    int i = line.IndexOf('='); if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim().TrimStart('﻿'), v = line.Substring(i + 1).Trim();
                    if (k == "City") city = v; else if (k == "Latitude") lat = v; else if (k == "Longitude") lon = v;
                }
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://api.open-meteo.com/v1/forecast?latitude=" + lat + "&longitude=" + lon + "&current=temperature_2m,weather_code&timezone=auto");
            req.UserAgent = "Mozilla/5.0"; req.Timeout = 15000;
            string body;
            using (WebResponse r = req.GetResponse()) using (StreamReader s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) body = s.ReadToEnd();
            Dictionary<string, object> j = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(body);
            Dictionary<string, object> cur = (Dictionary<string, object>)j["current"];
            double t = Convert.ToDouble(cur["temperature_2m"], CultureInfo.InvariantCulture);
            int code = Convert.ToInt32(cur["weather_code"], CultureInfo.InvariantCulture);
            int ti = (int)Math.Round(t);
            Weather = Sky(code) + " " + (ti > 0 ? "+" : "") + ti + "° " + city;
        }
        catch (Exception) { }
    }

    static string Sky(int c)
    {
        if (c == 0) return "☀";
        if (c <= 2) return "⛅";
        if (c == 3) return "☁";
        if (c <= 48) return "🌫";
        if (c <= 67 || (c >= 80 && c <= 82)) return "🌧";
        if (c <= 77 || c == 85 || c == 86) return "❄";
        return "⛈";
    }
}

class Bar : Window
{
    const int H = 30;
    readonly N.RECT mon;
    readonly bool main;
    IntPtr hwnd;
    uint cbMsg, taskbarCreated;
    bool registered;
    TextBlock app, load, weather, lang, clock, net, sound;
    int soundTick;
    Border appItem;

    public Bar(N.RECT monitor, bool primary)
    {
        mon = monitor; main = primary;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true;
        Background = Ui.BarBg; ShowInTaskbar = false; ShowActivated = false; Topmost = true;
        Title = "Верхнее меню"; Left = -32000; Top = -32000; Width = 800; Height = H;
        FontFamily = Ui.Text;
        Build();
        SourceInitialized += delegate { Dock(); };
        Closed += delegate { Undock(); };
    }

    void Build()
    {
        Grid g = new Grid();
        g.Children.Add(new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(0, 0, 0, 1) });
        DockPanel dp = new DockPanel { Margin = new Thickness(8, 0, 8, 0), LastChildFill = false };

        StackPanel left = new StackPanel { Orientation = Orientation.Horizontal };
        System.Windows.Shapes.Path logo = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0H7V7H0Z M8,0H15V7H8Z M0,8H7V15H0Z M8,8H15V15H8Z"), Fill = Ui.Fg, Width = 13, Height = 13, Stretch = Stretch.Uniform };
        Border logoItem = null;
        logoItem = Ui.Item(logo, () => WinMenu(logoItem).IsOpen = true);
        left.Children.Add(logoItem);
        app = Ui.T(State.AppName, true);
        appItem = Ui.Item(app, () => WindowMenu(appItem).IsOpen = true);
        left.Children.Add(appItem);
        Border winItem = null;
        winItem = Ui.Item(Ui.T("Окно"), () => WindowMenu(winItem).IsOpen = true);
        left.Children.Add(winItem);
        Border autoItem = null;
        autoItem = Ui.Item(Ui.T("Автозагрузка"), () => AutoCard(autoItem).IsOpen = true);
        left.Children.Add(autoItem);
        DockPanel.SetDock(left, System.Windows.Controls.Dock.Left);
        dp.Children.Add(left);

        StackPanel right = new StackPanel { Orientation = Orientation.Horizontal };
        load = Ui.T(""); right.Children.Add(Ui.Item(load, () => Ui.Open("taskmgr.exe")));
        weather = Ui.T(""); weather.FontFamily = new FontFamily("Segoe UI, Segoe UI Emoji");
        right.Children.Add(Ui.Item(weather, () => Ui.Open("https://www.google.com/search?q=" + Uri.EscapeDataString("погода"))));
        lang = Ui.T(""); right.Children.Add(Ui.Item(lang, null));
        right.Children.Add(Ui.Item(Ui.I(""), () => Ui.Open("ms-settings:bluetooth")));
        net = Ui.I(State.NetGlyph); right.Children.Add(Ui.Item(net, () => Ui.Keys(0x5B, 0x41)));
        sound = Ui.I(Volume.Glyph());
        Border soundItem = null;
        soundItem = Ui.Item(sound, () => SoundCard(soundItem).IsOpen = true);
        soundItem.ToolTip = "Громкость: колёсико мыши";
        soundItem.MouseWheel += (s, e) => { Volume.Set(Volume.Get() + (e.Delta > 0 ? 2 : -2)); sound.Text = Volume.Glyph(); };
        right.Children.Add(soundItem);
        right.Children.Add(Ui.Item(Ui.I(""), () => Ui.Keys(0x5B, 0x53)));
        clock = Ui.T("");
        clock.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        Border clockItem = null;
        clockItem = Ui.Item(clock, () => ClockCard(clockItem).IsOpen = true);
        right.Children.Add(clockItem);
        DockPanel.SetDock(right, System.Windows.Controls.Dock.Right);
        dp.Children.Add(right);

        g.Children.Add(dp);
        Content = g;
        Refresh();
    }

    public void Refresh()
    {
        app.Text = State.AppName;
        load.Text = State.Load;
        weather.Text = State.Weather;
        weather.Visibility = State.Weather == "" ? Visibility.Collapsed : Visibility.Visible;
        lang.Text = State.Lang;
        net.Text = State.NetGlyph;
        net.Opacity = State.NetUp ? 1 : 0.35;
        if (++soundTick % 4 == 0) sound.Text = Volume.Glyph();
        CultureInfo ru = new CultureInfo("ru-RU");
        DateTime now = DateTime.Now;
        string day = ru.DateTimeFormat.GetAbbreviatedDayName(now.DayOfWeek);
        day = char.ToUpper(day[0]) + day.Substring(1);
        clock.Text = day + " " + now.ToString("d MMM", ru) + "   " + now.ToString("HH:mm");
    }

    Popup WinMenu(UIElement t)
    {
        return Ui.Menu(t,
            new Ui.Entry("О компьютере", null, () => Ui.Open("ms-settings:about")),
            null,
            new Ui.Entry("Параметры Windows", "Win+I", () => Ui.Open("ms-settings:")),
            new Ui.Entry("Диспетчер задач", "Ctrl+Shift+Esc", () => Ui.Open("taskmgr.exe")),
            new Ui.Entry("Проводник", "Win+E", () => Ui.Open("explorer.exe")),
            null,
            new Ui.Entry("Завершить программу…", null, () => Ui.Open("taskmgr.exe")),
            null,
            new Ui.Entry("Сон", null, () => N.SetSuspendState(false, false, false)),
            new Ui.Entry("Перезагрузка…", null, () => Ask("Перезагрузить компьютер?", "shutdown.exe", "/r /t 0")),
            new Ui.Entry("Выключение…", null, () => Ask("Выключить компьютер?", "shutdown.exe", "/s /t 0")),
            null,
            new Ui.Entry("Заблокировать экран", "Win+L", () => N.LockWorkStation()),
            null,
            new Ui.Entry("Закрыть верхнее меню", null, () => Application.Current.Shutdown()));
    }

    static void Ask(string q, string exe, string args)
    {
        if (MessageBox.Show(q + " Несохранённые файлы могут пропасть.", "Верхнее меню", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            try { Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true }); } catch (Exception) { }
    }

    Popup WindowMenu(UIElement t)
    {
        IntPtr w = State.LastWindow;
        bool ok = w != IntPtr.Zero && N.IsWindow(w);
        if (!ok)
            return Ui.Menu(t, new Ui.Entry("Нет открытого окна", null, null), null, new Ui.Entry("Показать рабочий стол", "Win+D", () => Ui.Keys(0x5B, 0x44)));
        return Ui.Menu(t,
            new Ui.Entry("Свернуть", null, () => N.ShowWindow(w, 6)),
            new Ui.Entry(N.IsZoomed(w) ? "Восстановить" : "Развернуть", null, () => N.ShowWindow(w, N.IsZoomed(w) ? 9 : 3)),
            null,
            new Ui.Entry("Закрыть окно", null, () => N.PostMessage(w, 0x10, IntPtr.Zero, IntPtr.Zero)),
            null,
            new Ui.Entry("Показать рабочий стол", "Win+D", () => Ui.Keys(0x5B, 0x44)));
    }

    static Border Row(UIElement content, Action click, Brush hover)
    {
        Border b = new Border { Child = content, Padding = new Thickness(10, 4, 10, 5), CornerRadius = new CornerRadius(6), Background = Brushes.Transparent };
        b.MouseEnter += delegate { b.Background = hover; };
        b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
        if (click != null) b.MouseLeftButtonUp += delegate { click(); };
        return b;
    }

    Popup SoundCard(UIElement t)
    {
        StackPanel s = new StackPanel { Width = 270, Margin = new Thickness(4) };
        Popup p = Ui.Card(t, s, true);
        p.Width = 292;
        TextBlock head = Ui.T("Звук", true); head.Margin = new Thickness(6, 2, 0, 8); s.Children.Add(head);
        DockPanel line = new DockPanel { Margin = new Thickness(6, 0, 6, 6) };
        TextBlock pct = Ui.T(Volume.Get() + "%"); pct.Width = 42; pct.TextAlignment = TextAlignment.Right; DockPanel.SetDock(pct, System.Windows.Controls.Dock.Right);
        TextBlock ic = Ui.I(""); ic.Margin = new Thickness(0, 0, 8, 0); DockPanel.SetDock(ic, System.Windows.Controls.Dock.Left);
        Slider sl = new Slider { Minimum = 0, Maximum = 100, Value = Volume.Get(), IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.Blue };
        sl.ValueChanged += (o, e) => { Volume.Set((int)Math.Round(sl.Value)); pct.Text = (int)Math.Round(sl.Value) + "%"; sound.Text = Volume.Glyph(); };
        line.Children.Add(pct); line.Children.Add(ic); line.Children.Add(sl);
        s.Children.Add(line);
        TextBlock mute = Ui.T((Volume.Muted() ? "✓  " : "     ") + "Без звука");
        s.Children.Add(Row(mute, () => { bool m = !Volume.Muted(); Volume.Mute(m); mute.Text = (m ? "✓  " : "     ") + "Без звука"; sound.Text = Volume.Glyph(); }, Ui.Hover));
        s.Children.Add(new Border { Height = 1, Background = Ui.Line, Margin = new Thickness(4, 5, 4, 5) });
        s.Children.Add(Row(Ui.T("Устройства и настройки звука…"), () => { p.IsOpen = false; Ui.Open("ms-settings:sound"); }, Ui.Blue));
        s.Children.Add(Row(Ui.T("Микшер громкости…"), () => { p.IsOpen = false; Ui.Open("ms-settings:apps-volume"); }, Ui.Blue));
        return p;
    }

    Popup AutoCard(UIElement t)
    {
        StackPanel s = new StackPanel { MinWidth = 320, MaxWidth = 460, Margin = new Thickness(2) };
        Popup p = Ui.Card(t, s, false);
        TextBlock head = Ui.T("Автозагрузка", true); head.Margin = new Thickness(10, 2, 0, 2); s.Children.Add(head);
        TextBlock hint = Ui.T("Нажмите на программу, чтобы включить или выключить"); hint.Foreground = Ui.Dim; hint.FontSize = 12; hint.Margin = new Thickness(10, 0, 10, 6);
        s.Children.Add(hint);
        foreach (Autorun.Item it in Autorun.List())
        {
            Autorun.Item item = it;
            DockPanel row = new DockPanel();
            TextBlock del = Ui.I(""); del.FontSize = 11; del.Foreground = Ui.Dim; del.Margin = new Thickness(16, 0, 0, 0); del.ToolTip = "Убрать из автозагрузки";
            del.Cursor = Cursors.Hand;
            DockPanel.SetDock(del, System.Windows.Controls.Dock.Right);
            TextBlock mark = Ui.T(item.On ? "✓" : ""); mark.Width = 20; DockPanel.SetDock(mark, System.Windows.Controls.Dock.Left);
            TextBlock name = Ui.T(item.Name); name.Opacity = item.On ? 1 : 0.5; name.TextTrimming = TextTrimming.CharacterEllipsis; name.ToolTip = item.Command;
            row.Children.Add(del); row.Children.Add(mark); row.Children.Add(name);
            del.MouseLeftButtonUp += (o, e) =>
            {
                e.Handled = true; p.IsOpen = false;
                if (MessageBox.Show("Убрать «" + item.Name + "» из автозагрузки? Сама программа останется на компьютере.", "Автозагрузка", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    try { Autorun.Remove(item.Name); } catch (Exception) { }
            };
            s.Children.Add(Row(row, () =>
            {
                item.On = !item.On;
                try { Autorun.Switch(item.Name, item.On); } catch (Exception) { item.On = !item.On; }
                mark.Text = item.On ? "✓" : ""; name.Opacity = item.On ? 1 : 0.5;
            }, Ui.Hover));
        }
        s.Children.Add(new Border { Height = 1, Background = Ui.Line, Margin = new Thickness(4, 5, 4, 5) });
        s.Children.Add(Row(Ui.T("＋  Добавить программу…"), () =>
        {
            p.IsOpen = false;
            Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog { Title = "Какую программу запускать при входе в Windows?", Filter = "Программы и ярлыки (*.exe;*.lnk)|*.exe;*.lnk", DereferenceLinks = false };
            if (d.ShowDialog() == true) try { Autorun.Add(d.FileName); } catch (Exception) { }
        }, Ui.Blue));
        s.Children.Add(Row(Ui.T("Все программы автозагрузки Windows…"), () => { p.IsOpen = false; Ui.Open("ms-settings:startupapps"); }, Ui.Blue));
        return p;
    }

    Popup ClockCard(UIElement t)
    {
        CultureInfo ru = new CultureInfo("ru-RU");
        DateTime now = DateTime.Now;
        StackPanel s = new StackPanel { Width = 280, Margin = new Thickness(6, 4, 6, 4) };
        string month = now.ToString("MMMM yyyy", ru);
        month = char.ToUpper(month[0]) + month.Substring(1);
        TextBlock head = Ui.T(month, true); head.Margin = new Thickness(2, 0, 0, 8); s.Children.Add(head);
        UniformGrid cal = new UniformGrid { Columns = 7 };
        foreach (string d in new[] { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" })
        { TextBlock h = Ui.T(d); h.Foreground = Ui.Dim; h.FontSize = 12; h.HorizontalAlignment = HorizontalAlignment.Center; h.Margin = new Thickness(0, 2, 0, 4); cal.Children.Add(h); }
        DateTime first = new DateTime(now.Year, now.Month, 1);
        int shift = ((int)first.DayOfWeek + 6) % 7;
        for (int i = 0; i < shift; i++) cal.Children.Add(new TextBlock());
        for (int d = 1; d <= DateTime.DaysInMonth(now.Year, now.Month); d++)
        {
            TextBlock n = Ui.T(d.ToString()); n.FontSize = 12.5; n.HorizontalAlignment = HorizontalAlignment.Center;
            Border c = new Border { Child = n, Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Margin = new Thickness(0, 1, 0, 1) };
            if (d == now.Day) c.Background = Ui.Blue;
            cal.Children.Add(c);
        }
        s.Children.Add(cal);
        s.Children.Add(new Border { Height = 1, Background = Ui.Line, Margin = new Thickness(0, 8, 0, 6) });
        string[][] zones = { new[] { "Ташкент", "West Asia Standard Time" }, new[] { "Стамбул", "Turkey Standard Time" },
            new[] { "Дубай", "Arabian Standard Time" }, new[] { "Нью-Йорк", "Eastern Standard Time" } };
        foreach (string[] z in zones)
        {
            string time = "";
            try { time = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, z[1]).ToString("HH:mm"); } catch (Exception) { }
            DockPanel row = new DockPanel { Margin = new Thickness(4, 2, 4, 2) };
            TextBlock tm = Ui.T(time); tm.Foreground = Ui.Dim; DockPanel.SetDock(tm, System.Windows.Controls.Dock.Right);
            row.Children.Add(tm); row.Children.Add(Ui.T(z[0]));
            s.Children.Add(row);
        }
        Popup p = Ui.Card(t, s, true);
        p.Width = 304;
        return p;
    }

    void Dock()
    {
        hwnd = new WindowInteropHelper(this).Handle;
        int ex = N.GetWindowLong(hwnd, -20);
        N.SetWindowLong(hwnd, -20, ex | 0x80 | 0x08000000);
        cbMsg = N.RegisterWindowMessage("MonoMenuBar.AppBar");
        taskbarCreated = N.RegisterWindowMessage("TaskbarCreated");
        HwndSource.FromHwnd(hwnd).AddHook(Hook);
        N.APPBARDATA d = Data();
        N.SHAppBarMessage(0, ref d);
        registered = true;
        Place();
    }

    N.APPBARDATA Data()
    {
        N.APPBARDATA d = new N.APPBARDATA();
        d.cbSize = Marshal.SizeOf(typeof(N.APPBARDATA)); d.hWnd = hwnd; d.uCallbackMessage = cbMsg; d.uEdge = 1;
        return d;
    }

    void Place()
    {
        uint dpi = 96;
        try { dpi = N.GetDpiForWindow(hwnd); } catch (Exception) { }
        if (dpi == 0) dpi = 96;
        int h = (int)Math.Round(H * dpi / 96.0);
        N.APPBARDATA d = Data();
        d.rc = mon; d.rc.bottom = mon.top + h;
        N.SHAppBarMessage(2, ref d);
        d.rc.bottom = d.rc.top + h;
        N.SHAppBarMessage(3, ref d);
        double k = 96.0 / dpi;
        Left = d.rc.left * k; Top = d.rc.top * k; Width = (d.rc.right - d.rc.left) * k; Height = H;
        N.SetWindowPos(hwnd, new IntPtr(-1), d.rc.left, d.rc.top, d.rc.right - d.rc.left, h, 0x0010 | 0x0040);
    }

    void Undock()
    {
        if (!registered) return;
        N.APPBARDATA d = Data();
        N.SHAppBarMessage(1, ref d);
        registered = false;
    }

    IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == cbMsg && cbMsg != 0)
        {
            int code = w.ToInt32();
            if (code == 1) Place();
            else if (code == 2) N.SetWindowPos(hwnd, l != IntPtr.Zero ? new IntPtr(1) : new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            handled = true;
        }
        else if (msg == 0x02E0 || msg == 0x007E) Dispatcher.BeginInvoke(new Action(Place), DispatcherPriority.Background);
        else if (msg == taskbarCreated && taskbarCreated != 0)
        {
            N.APPBARDATA d = Data();
            N.SHAppBarMessage(0, ref d);
            registered = true;
            Place();
        }
        return IntPtr.Zero;
    }
}

static class Program
{
    static Mutex mutex;
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);
    static readonly List<Bar> bars = new List<Bar>();

    [STAThread]
    static void Main()
    {
        try { N.SetProcessDPIAware(); } catch (Exception) { }
        string[] args = Environment.GetCommandLineArgs();
        if (args.Length > 1 && args[1] == "--quit")
        {
            for (int i = 0; i < 10; i++)
            {
                IntPtr w = FindWindow(null, "Верхнее меню");
                if (w == IntPtr.Zero) break;
                N.PostMessage(w, 0x10, IntPtr.Zero, IntPtr.Zero);
                Thread.Sleep(300);
            }
            return;
        }
        mutex = new Mutex(false, "MonoMenuBar.Single");
        bool mine;
        try { mine = mutex.WaitOne(0); } catch (AbandonedMutexException) { mine = true; }
        if (!mine) return;
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Exit += delegate { foreach (Bar b in bars.ToArray()) try { b.Close(); } catch (Exception) { } };

        List<N.RECT> mons = new List<N.RECT>();
        N.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate (IntPtr m, IntPtr dc, ref N.RECT r, IntPtr data) { mons.Add(r); return true; }, IntPtr.Zero);
        State.Slow(); State.Tick();
        foreach (N.RECT r in mons)
        {
            Bar b = new Bar(r, r.left == 0 && r.top == 0); bars.Add(b);
            b.Closed += delegate { bars.Remove(b); if (bars.Count == 0) app.Shutdown(); };
            b.Show();
        }

        DispatcherTimer fast = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        fast.Tick += delegate { State.Tick(); foreach (Bar b in bars) b.Refresh(); };
        fast.Start();
        DispatcherTimer slow = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        slow.Tick += delegate { State.Slow(); };
        slow.Start();
        ThreadPool.QueueUserWorkItem(delegate { while (true) { State.FetchWeather(); Thread.Sleep(TimeSpan.FromMinutes(15)); } });
        app.Run();
    }
}
