using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWPOS { public IntPtr hwnd, after; public int x, y, cx, cy; public uint flags; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string name);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
    [StructLayout(LayoutKind.Sequential)]
    public struct MEMORYSTATUSEX
    {
        public uint length, load;
        public ulong total, free, totalPage, freePage, totalVirtual, freeVirtual, extended;
    }
    [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint mode, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] i, int il, byte[] o, int ol, out int got, IntPtr ov);
    public delegate IntPtr Alloc(int size);
    [DllImport("atiadlxx.dll")] public static extern int ADL2_Main_Control_Create(Alloc a, int connected, out IntPtr ctx);
    [DllImport("atiadlxx.dll")] public static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr ctx, out int n);
    [DllImport("atiadlxx.dll")] public static extern int ADL2_Adapter_Active_Get(IntPtr ctx, int adapter, out int active);
    [DllImport("atiadlxx.dll")] public static extern int ADL2_OverdriveN_Temperature_Get(IntPtr ctx, int adapter, int type, out int value);
}

static class Settings
{
    public static readonly string Dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
    static readonly string FilePath = Path.Combine(Dir, "settings.ini");
    static readonly Dictionary<string, string> map = new Dictionary<string, string>();

    public static void Load()
    {
        map["City"] = "Ташкент";
        map["Latitude"] = "41.31";
        map["Longitude"] = "69.24";
        if (File.Exists(FilePath))
            foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
            {
                int i = line.IndexOf('=');
                if (i > 0) map[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
            }
        else Save();
    }
    public static string Get(string key) { string v; return map.TryGetValue(key, out v) ? v : null; }
    public static void Set(string key, string value) { map[key] = value; }
    public static void Remove(string key) { map.Remove(key); }
    public static void Save()
    {
        try
        {
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> p in map) lines.Add(p.Key + "=" + p.Value);
            File.WriteAllLines(FilePath, lines.ToArray(), Encoding.UTF8);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

static class Web
{
    public static Dictionary<string, object> Json(string url)
    {
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
        req.UserAgent = "Mozilla/5.0";
        req.Timeout = 15000;
        req.ReadWriteTimeout = 15000;
        using (WebResponse resp = req.GetResponse())
        using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(r.ReadToEnd());
    }
    public static Dictionary<string, object> Obj(object o, string key) { return (Dictionary<string, object>)((Dictionary<string, object>)o)[key]; }
    public static object[] Arr(object o, string key) { return (object[])((Dictionary<string, object>)o)[key]; }
    public static double Num(object o) { return Convert.ToDouble(o, CultureInfo.InvariantCulture); }
}

class BlockWindow : Window
{
    const double BlockWidth = Section.Inner + 32, Margins = 12, Pad = 10, Transparency = 0.45;
    readonly Border root;
    readonly Section[] parts;
    readonly Grid[] cells;

    public BlockWindow(params Section[] sections)
    {
        Title = "Виджеты";
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        FontFamily = new FontFamily("Segoe UI");
        WindowStartupLocation = WindowStartupLocation.Manual;
        parts = sections;
        cells = new Grid[sections.Length];
        StackPanel list = new StackPanel();
        for (int i = 0; i < sections.Length; i++)
        {
            if (i > 0) list.Children.Add(new Border { Height = 1, Background = Section.Tint(0xFF, 0.35) });
            sections[i].Margin = new Thickness(16, 0, 16, 0);
            sections[i].VerticalAlignment = VerticalAlignment.Center;
            cells[i] = new Grid();
            cells[i].Children.Add(sections[i]);
            list.Children.Add(cells[i]);
        }
        root = new Border
        {
            Width = BlockWidth,
            Background = Section.Tint(0x0B, 1 - Transparency),
            CornerRadius = new CornerRadius(20),
            Child = list
        };
        Content = root;
        Fit();
        SystemParameters.StaticPropertyChanged += delegate(object s, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "WorkArea") Dispatcher.BeginInvoke((Action)Fit);
        };
        MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            Keyboard.ClearFocus();
            DragMove();
            Settings.Set("Block.X", Left.ToString(CultureInfo.InvariantCulture));
            Settings.Set("Block.Y", Top.ToString(CultureInfo.InvariantCulture));
            Settings.Save();
            Fit();
        };
        ContextMenu = App.BuildMenu();
        SourceInitialized += OnSource;
    }

    // Все блоки одной высоты, вместе занимают экран сверху донизу; если не помещаются, уменьшаются.
    public void Fit()
    {
        TextElementFont();
        root.LayoutTransform = Transform.Identity;
        Rect a = SystemParameters.WorkArea;
        int n = parts.Length;
        double cell = Math.Floor((a.Height - 2 * Margins - (n - 1)) / n);
        foreach (Section s in parts)
        {
            if (s is NotesWidget) continue;
            s.InvalidateMeasure();
            s.Measure(new Size(BlockWidth, double.PositiveInfinity));
            cell = Math.Max(cell, Math.Ceiling(s.DesiredSize.Height) + 2 * Pad);
        }
        for (int i = 0; i < n; i++)
        {
            parts[i].Stretch(cell - 2 * Pad);
            cells[i].Height = cell;
            parts[i].InvalidateMeasure();
            cells[i].InvalidateMeasure();
        }
        Size full = new Size(BlockWidth, n * cell + n - 1);
        double k = Math.Min(1, (a.Height - 2 * Margins) / full.Height);
        root.LayoutTransform = new ScaleTransform(k, k);
        double w = full.Width * k, h = full.Height * k, x, y;
        if (!Read("Block.X", out x) || !Read("Block.Y", out y))
        {
            x = a.Left + Margins;
            y = a.Top + (a.Height - h) / 2;
        }
        if (y < a.Bottom && y + h > a.Top && x < a.Right && x + w > a.Left) y = a.Top + (a.Height - h) / 2;
        double vx = SystemParameters.VirtualScreenLeft, vy = SystemParameters.VirtualScreenTop;
        Left = Math.Max(vx, Math.Min(x, vx + SystemParameters.VirtualScreenWidth - w));
        Top = Math.Max(vy, Math.Min(y, vy + SystemParameters.VirtualScreenHeight - h));
    }
    void TextElementFont() { System.Windows.Documents.TextElement.SetFontFamily(root, FontFamily); }
    static bool Read(string k, out double v)
    {
        return double.TryParse(Settings.Get(k), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }
    public void Reset() { Settings.Remove("Block.X"); Settings.Remove("Block.Y"); Settings.Save(); Fit(); }

    void OnSource(object sender, EventArgs e)
    {
        WindowInteropHelper h = new WindowInteropHelper(this);
        IntPtr desktop = Native.FindWindow("Progman", null);
        if (desktop != IntPtr.Zero) h.Owner = desktop;
        Native.SetWindowLong(h.Handle, -20, Native.GetWindowLong(h.Handle, -20) | 0x80);
        HwndSource.FromHwnd(h.Handle).AddHook(Hook);
        Native.SetWindowPos(h.Handle, new IntPtr(1), 0, 0, 0, 0, 0x13);
    }

    IntPtr Hook(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == 0x46)
        {
            Native.WINDOWPOS p = (Native.WINDOWPOS)Marshal.PtrToStructure(l, typeof(Native.WINDOWPOS));
            p.after = new IntPtr(1);
            p.flags &= ~4u;
            Marshal.StructureToPtr(p, l, false);
        }
        else if (msg == 0x02) App.WindowLost();
        return IntPtr.Zero;
    }
}

abstract class Section : StackPanel
{
    public const double Inner = 312;
    protected static readonly Brush White = Brushes.White;
    protected static readonly Brush Gray = Tint(0xE2, 1);
    protected static readonly Brush Line = Tint(0xFF, 0.25);
    protected static readonly CultureInfo Ru = new CultureInfo("ru-RU");
    protected StackPanel Body { get { return this; } }
    public virtual void Stretch(double height) { }

    public static Brush Tint(byte v, double opacity)
    {
        SolidColorBrush b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * opacity), v, v, v));
        b.Freeze();
        return b;
    }
    protected static TextBlock Text(double size, Brush brush, string text)
    {
        return new TextBlock
        {
            Text = text, FontSize = size, Foreground = brush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
    }
    protected static TextBlock Big(double size, string text)
    {
        TextBlock t = Text(size, White, text);
        t.FontWeight = FontWeights.SemiBold;
        t.LineHeight = size * 1.08;
        t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        return t;
    }
    protected static Border Rule(double top, double bottom)
    {
        return new Border { Height = 1, Background = Line, Margin = new Thickness(0, top, 0, bottom) };
    }
    protected static Grid Columns(int n)
    {
        Grid g = new Grid();
        for (int i = 0; i < n; i++) g.ColumnDefinitions.Add(new ColumnDefinition());
        return g;
    }
    protected static TextBlock Right(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Right; return t; }
    protected static Grid Widths(params double[] widths)
    {
        Grid g = new Grid();
        foreach (double w in widths)
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = w > 0 ? new GridLength(w) : new GridLength(1, GridUnitType.Star) });
        return g;
    }
    protected static void Put(Grid g, UIElement e, int c) { Grid.SetColumn(e, c); g.Children.Add(e); }

    protected void Every(int seconds, int retrySeconds, Func<bool> work)
    {
        Thread t = new Thread(delegate()
        {
            while (true)
            {
                bool ok = false;
                try { ok = work(); } catch (Exception ex) { Debug.WriteLine(ex); }
                Thread.Sleep((ok ? seconds : retrySeconds) * 1000);
            }
        });
        t.IsBackground = true;
        t.Start();
    }
    protected void Ui(Action a) { Dispatcher.BeginInvoke(a); }
}

class ClockWidget : Section
{
    static readonly string[] Names = { "Ташкент", "Стамбул", "Дубай", "Нью-Йорк" };
    static readonly string[] Zones = { "West Asia Standard Time", "Turkey Standard Time", "Arabian Standard Time", "Eastern Standard Time" };
    readonly TimeZoneInfo[] tz = new TimeZoneInfo[4];
    readonly TextBlock[] time = new TextBlock[4];
    readonly TextBlock[] note = new TextBlock[4];

    public ClockWidget()
    {
        for (int i = 0; i < 4; i++) tz[i] = TimeZoneInfo.FindSystemTimeZoneById(Zones[i]);
        Grid head = new Grid();
        head.Children.Add(Text(13, Gray, Names[0]));
        head.Children.Add(note[0] = Right(Text(13, White, "")));
        Body.Children.Add(head);
        Grid main = Widths(122, 0);
        main.Margin = new Thickness(0, 6, 0, 0);
        Put(main, time[0] = Big(46, ""), 0);
        StackPanel list = new StackPanel();
        for (int i = 1; i < 4; i++)
        {
            Grid r = Widths(69, 0, 40);
            r.Margin = new Thickness(0, 6, 0, 6);
            Put(r, Text(13, White, Names[i]), 0);
            Put(r, note[i] = Text(11, Gray, ""), 1);
            Put(r, time[i] = Right(Big(15, "")), 2);
            list.Children.Add(r);
        }
        Put(main, list, 1);
        Body.Children.Add(main);
        Tick();
        DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        t.Tick += delegate { Tick(); };
        t.Start();
    }

    void Tick()
    {
        DateTime utc = DateTime.UtcNow;
        DateTime home = TimeZoneInfo.ConvertTimeFromUtc(utc, tz[0]);
        time[0].Text = home.ToString("HH:mm", CultureInfo.InvariantCulture);
        string d = home.ToString("dddd, d MMMM", Ru);
        note[0].Text = char.ToUpper(d[0], Ru) + d.Substring(1);
        for (int i = 1; i < 4; i++)
        {
            DateTime t = TimeZoneInfo.ConvertTimeFromUtc(utc, tz[i]);
            time[i].Text = t.ToString("HH:mm", CultureInfo.InvariantCulture);
            double diff = (tz[i].GetUtcOffset(utc) - tz[0].GetUtcOffset(utc)).TotalHours;
            string day = t.Date < home.Date ? ", вчера" : t.Date > home.Date ? ", завтра" : "";
            note[i].Text = (diff < 0 ? "−" : "+") + Math.Abs(diff).ToString(Ru) + " ч" + day;
        }
    }
}

class LoadWidget : Section
{
    readonly TextBlock[] value = new TextBlock[3];
    readonly TextBlock[] name = new TextBlock[3];
    readonly Border[] bar = new Border[3];
    const double BarWidth = Inner;
    long idle0, total0;
    Dictionary<string, CounterSample> prev = new Dictionary<string, CounterSample>();

    public LoadWidget()
    {
        string[] labels = { "CPU", "GPU", "RAM" };
        for (int i = 0; i < 3; i++)
        {
            Grid g = Widths(44, 0, 62);
            if (i > 0) g.Margin = new Thickness(0, 13, 0, 0);
            Put(g, Text(15, White, labels[i]), 0);
            Put(g, name[i] = Text(11, Gray, ""), 1);
            Put(g, value[i] = Right(Big(24, "—")), 2);
            Body.Children.Add(g);
            bar[i] = new Border { Background = White, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            Body.Children.Add(new Border { Background = Line, Height = 4, Margin = new Thickness(0, 4, 0, 0), Child = bar[i] });
        }
        Every(3600 * 24, 60, Names);
        Every(2, 2, Sample);
    }

    bool Names()
    {
        string cpu = First("SELECT Name FROM Win32_Processor").Replace("(R)", "").Replace("(TM)", "").Replace(" CPU", "");
        int at = cpu.IndexOf(" @");
        if (at > 0) cpu = cpu.Substring(0, at);
        string gpu = First("SELECT Name FROM Win32_VideoController");
        Ui(delegate { name[0].Text = cpu.Trim(); name[1].Text = gpu.Trim(); });
        return true;
    }
    static string First(string q)
    {
        using (ManagementObjectSearcher s = new ManagementObjectSearcher(q))
            foreach (ManagementBaseObject o in s.Get()) return Convert.ToString(o["Name"]);
        return "";
    }

    bool Sample()
    {
        double cpu = Cpu();
        double gpu;
        try { gpu = Gpu(); } catch (Exception) { gpu = double.NaN; }
        Native.MEMORYSTATUSEX m = new Native.MEMORYSTATUSEX();
        m.length = (uint)Marshal.SizeOf(typeof(Native.MEMORYSTATUSEX));
        bool ram = Native.GlobalMemoryStatusEx(ref m);
        const double GB = 1024.0 * 1024 * 1024;
        Ui(delegate
        {
            Show(0, cpu);
            Show(1, gpu);
            Show(2, ram ? 100.0 * (m.total - m.free) / m.total : double.NaN);
            if (ram) name[2].Text = ((m.total - m.free) / GB).ToString("N1", Ru) + " из " + (m.total / GB).ToString("N0", Ru) + " ГБ";
        });
        return true;
    }
    void Show(int i, double v)
    {
        if (double.IsNaN(v)) { value[i].Text = "—"; bar[i].Width = 0; return; }
        v = Math.Max(0, Math.Min(100, v));
        value[i].Text = Math.Round(v) + "%";
        bar[i].Width = BarWidth * v / 100;
    }
    double Cpu()
    {
        long idle, kernel, user;
        if (!Native.GetSystemTimes(out idle, out kernel, out user)) return double.NaN;
        long total = kernel + user, dt = total - total0, di = idle - idle0;
        bool first = total0 == 0;
        total0 = total; idle0 = idle;
        return first || dt <= 0 ? double.NaN : 100.0 * (dt - di) / dt;
    }
    // Как в диспетчере задач: сумма по процессам для каждого блока GPU, затем самый загруженный блок.
    double Gpu()
    {
        InstanceDataCollection data = new PerformanceCounterCategory("GPU Engine").ReadCategory()["Utilization Percentage"];
        Dictionary<string, CounterSample> now = new Dictionary<string, CounterSample>();
        Dictionary<string, double> engines = new Dictionary<string, double>();
        foreach (InstanceData d in data.Values)
        {
            now[d.InstanceName] = d.Sample;
            CounterSample old;
            if (!prev.TryGetValue(d.InstanceName, out old)) continue;
            int i = d.InstanceName.IndexOf("luid");
            string key = i < 0 ? d.InstanceName : d.InstanceName.Substring(i);
            double sum;
            engines.TryGetValue(key, out sum);
            engines[key] = sum + CounterSample.Calculate(old, d.Sample);
        }
        bool first = prev.Count == 0;
        prev = now;
        if (first) return double.NaN;
        double max = 0;
        foreach (double v in engines.Values) if (v > max) max = v;
        return max;
    }
}

class WeatherWidget : Section
{
    const int Days = 7;
    static readonly FontFamily Emoji = new FontFamily("Segoe UI Emoji");
    static readonly string[] Labels = { "Ощущается", "Влажность", "Ветер", "Осадки", "Давление" };
    readonly TextBlock temp = Big(46, "—");
    readonly TextBlock unit = Text(17, White, "°C");
    readonly TextBlock state = Text(13, White, "Загружаю…");
    readonly TextBlock icon = Text(14, White, "");
    readonly TextBlock[] info = new TextBlock[5];
    readonly TextBlock[] day = new TextBlock[Days], sky = new TextBlock[Days], max = new TextBlock[Days], min = new TextBlock[Days];
    string shown;

    public WeatherWidget()
    {
        icon.FontFamily = Emoji;
        icon.Margin = new Thickness(0, 0, 5, 0);
        Grid head = new Grid();
        head.Children.Add(Text(13, Gray, Settings.Get("City")));
        StackPanel sign = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        sign.Children.Add(icon);
        sign.Children.Add(state);
        head.Children.Add(sign);
        Body.Children.Add(head);

        Grid top = Widths(104, 0, 10, 98);
        top.Margin = new Thickness(0, 4, 0, 0);
        StackPanel now = new StackPanel { Orientation = Orientation.Horizontal };
        now.Children.Add(temp);
        unit.VerticalAlignment = VerticalAlignment.Top;
        unit.Margin = new Thickness(2, 5, 0, 0);
        now.Children.Add(unit);
        Put(top, now, 0);
        StackPanel[] side = { new StackPanel(), new StackPanel() };
        for (int i = 0; i < 5; i++)
        {
            Grid r = new Grid { Margin = new Thickness(0, 1, 0, 1) };
            r.Children.Add(Text(11, Gray, Labels[i]));
            r.Children.Add(info[i] = Right(Text(11, White, "—")));
            side[i < 3 ? 0 : 1].Children.Add(r);
        }
        side[0].VerticalAlignment = side[1].VerticalAlignment = VerticalAlignment.Center;
        Put(top, side[0], 1);
        Put(top, side[1], 3);
        Body.Children.Add(top);
        Body.Children.Add(Rule(4, 4));
        Grid g = Columns(Days);
        for (int i = 0; i < Days; i++)
        {
            StackPanel p = new StackPanel();
            p.Children.Add(day[i] = Text(11, Gray, ""));
            p.Children.Add(sky[i] = Text(15, White, ""));
            p.Children.Add(max[i] = Text(13, White, ""));
            p.Children.Add(min[i] = Text(11, Gray, ""));
            sky[i].FontFamily = Emoji;
            foreach (UIElement e in p.Children) ((TextBlock)e).HorizontalAlignment = HorizontalAlignment.Center;
            Put(g, p, i);
        }
        Body.Children.Add(g);
        Every(900, 60, Load);
    }

    bool Load()
    {
        try
        {
            Dictionary<string, object> j = Web.Json("https://api.open-meteo.com/v1/forecast?latitude=" + Settings.Get("Latitude")
                + "&longitude=" + Settings.Get("Longitude")
                + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,surface_pressure,weather_code,is_day"
                + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max"
                + "&forecast_days=7&wind_speed_unit=ms&timezone=auto");
            Dictionary<string, object> c = Web.Obj(j, "current"), d = Web.Obj(j, "daily");
            object[] dates = Web.Arr(d, "time"), hi = Web.Arr(d, "temperature_2m_max"), lo = Web.Arr(d, "temperature_2m_min");
            object[] codes = Web.Arr(d, "weather_code"), rain = Web.Arr(d, "precipitation_probability_max");
            double t = Web.Num(c["temperature_2m"]);
            int code = (int)Web.Num(c["weather_code"]);
            bool light = Web.Num(c["is_day"]) == 1;
            string[] values =
            {
                Deg(Web.Num(c["apparent_temperature"])) + "C",
                Math.Round(Web.Num(c["relative_humidity_2m"])) + "%",
                Math.Round(Web.Num(c["wind_speed_10m"])) + " м/с",
                rain[0] == null ? "—" : Math.Round(Web.Num(rain[0])) + "%",
                Math.Round(Web.Num(c["surface_pressure"]) * 0.750062) + " мм"
            };
            Ui(delegate
            {
                temp.Text = Deg(t).TrimEnd('°');
                shown = Describe(code);
                state.Text = shown;
                icon.Text = Glyph(code, light);
                for (int i = 0; i < 5; i++) info[i].Text = values[i];
                for (int i = 0; i < Days; i++)
                {
                    DateTime dt = DateTime.ParseExact((string)dates[i], "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    string n = dt.ToString("ddd", Ru);
                    day[i].Text = char.ToUpper(n[0], Ru) + n.Substring(1);
                    sky[i].Text = Glyph((int)Web.Num(codes[i]), true);
                    max[i].Text = Deg(Web.Num(hi[i]));
                    min[i].Text = Deg(Web.Num(lo[i]));
                }
            });
            return true;
        }
        catch (Exception)
        {
            Ui(delegate { state.Text = shown == null ? "Нет связи" : shown + " · нет связи"; });
            return false;
        }
    }
    static string Deg(double v)
    {
        int r = (int)Math.Round(v);
        return (r > 0 ? "+" : r < 0 ? "−" : "") + Math.Abs(r) + "°";
    }
    static string Describe(int c)
    {
        if (c == 0) return "Ясно";
        if (c == 1) return "Почти ясно";
        if (c == 2) return "Переменная облачность";
        if (c == 3) return "Пасмурно";
        if (c <= 48) return "Туман";
        if (c <= 57) return "Морось";
        if (c <= 67) return "Дождь";
        if (c <= 77) return "Снег";
        if (c <= 82) return "Ливень";
        if (c <= 86) return "Снегопад";
        return "Гроза";
    }
    static string Glyph(int c, bool light)
    {
        if (c <= 1) return light ? "☀" : "\U0001F319";
        if (c == 2) return light ? "⛅" : "☁";
        if (c == 3) return "☁";
        if (c <= 48) return "\U0001F32B";
        if (c <= 67) return "\U0001F327";
        if (c <= 77) return "\U0001F328";
        if (c <= 82) return "\U0001F327";
        if (c <= 86) return "\U0001F328";
        return "⛈";
    }
}

class MarketWidget : Section
{
    static readonly string[] Names = { "Золото", "Биткоин", "Нефть Brent" };
    static readonly string[] Codes = { "GC=F", "BTC-USD", "BZ=F" };
    readonly TextBlock[] price = new TextBlock[3], change = new TextBlock[3];
    readonly TextBlock foot = Text(11, Gray, "Загружаю…");
    string updated;

    public MarketWidget()
    {
        for (int i = 0; i < 3; i++)
        {
            if (i > 0) Body.Children.Add(Rule(6, 6));
            Grid g = Widths(88, 0, 74);
            Put(g, Text(13, Gray, Names[i]), 0);
            Put(g, price[i] = Right(Big(24, "—")), 1);
            Put(g, change[i] = Right(Text(13, White, "")), 2);
            Body.Children.Add(g);
        }
        foot.Margin = new Thickness(0, 6, 0, 0);
        Body.Children.Add(foot);
        Every(60, 60, Load);
    }

    bool Load()
    {
        int good = 0;
        for (int i = 0; i < 3; i++)
        {
            try
            {
                Dictionary<string, object> j = Web.Json("https://query1.finance.yahoo.com/v8/finance/chart/" + Codes[i] + "?range=1d&interval=1h");
                Dictionary<string, object> m = Web.Obj(Web.Arr(Web.Obj(j, "chart"), "result")[0], "meta");
                double p = Web.Num(m["regularMarketPrice"]);
                double old = Web.Num(m["chartPreviousClose"]);
                double pc = old == 0 ? 0 : (p - old) / old * 100;
                int n = i;
                Ui(delegate
                {
                    price[n].Text = "$" + p.ToString(p >= 1000 ? "N0" : "N2", Ru);
                    change[n].Text = (pc >= 0 ? "▲ " : "▼ ") + Math.Abs(pc).ToString("N1", Ru) + "%";
                });
                good++;
            }
            catch (Exception ex) { Debug.WriteLine(ex); }
        }
        bool all = good == 3;
        Ui(delegate
        {
            if (all) updated = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
            foot.Text = all ? "Обновлено в " + updated : "Нет связи" + (updated == null ? "" : ", цены на " + updated);
        });
        return all;
    }
}

class PairWidget : Section
{
    public PairWidget(Section top, Section bottom)
    {
        Body.Children.Add(top);
        Body.Children.Add(Rule(12, 10));
        Body.Children.Add(bottom);
    }
}

class NetWidget : Section
{
    readonly TextBlock[] value = new TextBlock[2], unit = new TextBlock[2];
    readonly TextBlock link = Right(Text(11, Gray, ""));
    string id;
    long down0, up0;
    readonly Stopwatch watch = new Stopwatch();

    public NetWidget()
    {
        Grid head = new Grid();
        head.Children.Add(Text(13, Gray, "Интернет"));
        head.Children.Add(link);
        Body.Children.Add(head);
        Grid g = Columns(2);
        g.Margin = new Thickness(0, 2, 0, 0);
        for (int i = 0; i < 2; i++)
        {
            StackPanel p = new StackPanel { Orientation = Orientation.Horizontal };
            TextBlock arrow = Text(15, White, i == 0 ? "↓" : "↑");
            arrow.Margin = new Thickness(0, 0, 6, 0);
            p.Children.Add(arrow);
            p.Children.Add(value[i] = Big(24, "—"));
            p.Children.Add(unit[i] = Text(11, Gray, "Мбит/с"));
            unit[i].Margin = new Thickness(5, 5, 0, 0);
            Put(g, p, i);
        }
        Body.Children.Add(g);
        Every(1, 2, Sample);
    }

    // Адаптер, через который сейчас идёт интернет. Connect у UDP ничего не отправляет.
    static NetworkInterface Current()
    {
        IPAddress own;
        using (Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
        {
            s.Connect(new IPEndPoint(IPAddress.Parse("1.1.1.1"), 53));
            own = ((IPEndPoint)s.LocalEndPoint).Address;
        }
        foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            foreach (UnicastIPAddressInformation a in n.GetIPProperties().UnicastAddresses)
                if (a.Address.Equals(own)) return n;
        return null;
    }

    bool Sample()
    {
        NetworkInterface n = null;
        try { n = Current(); } catch (SocketException) { }
        if (n == null)
        {
            id = null;
            Ui(delegate { link.Text = "Нет сети"; value[0].Text = value[1].Text = "—"; });
            return false;
        }
        IPInterfaceStatistics st = n.GetIPStatistics();
        double sec = watch.Elapsed.TotalSeconds;
        bool first = id != n.Id || sec <= 0;
        double down = (st.BytesReceived - down0) * 8 / 1e6 / sec, up = (st.BytesSent - up0) * 8 / 1e6 / sec;
        id = n.Id; down0 = st.BytesReceived; up0 = st.BytesSent;
        watch.Restart();
        string kind = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi"
            : n.Description.IndexOf("TAP", StringComparison.OrdinalIgnoreCase) >= 0 || n.NetworkInterfaceType == NetworkInterfaceType.Ppp ? "VPN"
            : n.NetworkInterfaceType == NetworkInterfaceType.Ethernet || n.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet ? "Кабель" : n.Name;
        Ui(delegate
        {
            link.Text = kind;
            if (first) return;
            value[0].Text = Speed(down);
            value[1].Text = Speed(up);
        });
        return true;
    }
    static string Speed(double v) { v = Math.Max(0, v); return v.ToString(v >= 100 ? "N0" : "N1", Ru); }
}

class HeatWidget : Section
{
    readonly TextBlock[] value = new TextBlock[2];
    static readonly Native.Alloc Memory = Marshal.AllocCoTaskMem;
    IntPtr adl;

    public HeatWidget()
    {
        Body.Children.Add(Text(13, Gray, "Температура"));
        Grid g = Columns(2);
        g.Margin = new Thickness(0, 2, 0, 0);
        string[] names = { "GPU", "SSD" };
        for (int i = 0; i < 2; i++)
        {
            StackPanel p = new StackPanel { Orientation = Orientation.Horizontal };
            TextBlock t = Text(15, White, names[i]);
            t.Margin = new Thickness(0, 0, 10, 0);
            p.Children.Add(t);
            p.Children.Add(value[i] = Big(24, "—"));
            Put(g, p, i);
        }
        Body.Children.Add(g);
        Every(5, 5, Sample);
    }

    bool Sample()
    {
        int gpu = int.MinValue, ssd = int.MinValue;
        try { gpu = Gpu(); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        ssd = Drive();
        Ui(delegate { value[0].Text = Show(gpu); value[1].Text = Show(ssd); });
        return true;
    }
    static string Show(int v) { return v == int.MinValue ? "—" : v + "°C"; }

    int Gpu()
    {
        if (adl == IntPtr.Zero && Native.ADL2_Main_Control_Create(Memory, 1, out adl) != 0) { adl = IntPtr.Zero; return int.MinValue; }
        int n, on, t;
        if (Native.ADL2_Adapter_NumberOfAdapters_Get(adl, out n) != 0) return int.MinValue;
        for (int i = 0; i < n; i++)
            if (Native.ADL2_Adapter_Active_Get(adl, i, out on) == 0 && on != 0
                && Native.ADL2_OverdriveN_Temperature_Get(adl, i, 1, out t) == 0 && t > 0)
                return (int)Math.Round(t / 1000.0);
        return int.MinValue;
    }

    // StorageDeviceTemperatureProperty: работает без прав администратора.
    static int Drive()
    {
        using (SafeFileHandle h = Native.CreateFile(@"\\.\" + Environment.SystemDirectory.Substring(0, 2), 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
        {
            if (h.IsInvalid) return int.MinValue;
            byte[] q = new byte[12], r = new byte[512];
            q[0] = 52;
            int got;
            if (!Native.DeviceIoControl(h, 0x2D1400, q, q.Length, r, r.Length, out got, IntPtr.Zero) || got < 40) return int.MinValue;
            if (BitConverter.ToUInt16(r, 12) == 0) return int.MinValue;
            short t = BitConverter.ToInt16(r, 26);
            return t > 0 && t < 150 ? t : int.MinValue;
        }
    }
}

class DiskWidget : Section
{
    class Row { public string Name, Kind, Note, Percent; public double Used; }
    string shown, letters;
    int age;
    Dictionary<string, string> kinds = new Dictionary<string, string>();

    public DiskWidget()
    {
        Body.Children.Add(Text(13, Gray, "Диски"));
        Every(3, 3, Load);
    }

    static List<ManagementBaseObject> Ask(string query)
    {
        List<ManagementBaseObject> list = new List<ManagementBaseObject>();
        using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", query))
            foreach (ManagementBaseObject o in s.Get()) list.Add(o);
        return list;
    }
    // Как в Проводнике: три значащие цифры, лишнее отбрасывается.
    static string Size(double bytes)
    {
        string[] units = { " КБ", " МБ", " ГБ", " ТБ" };
        double v = bytes / 1024;
        int u = 0;
        while (v >= 1000 && u < 3) { v /= 1024; u++; }
        double cut = v >= 100 ? 1 : v >= 10 ? 10 : 100;
        return (Math.Floor(v * cut) / cut).ToString("0.##", Ru) + units[u];
    }
    static Dictionary<string, string> Kinds()
    {
        Dictionary<string, string> media = new Dictionary<string, string>(), result = new Dictionary<string, string>();
        try
        {
            foreach (ManagementBaseObject o in Ask("SELECT DeviceId, MediaType, BusType FROM MSFT_PhysicalDisk"))
            {
                int m = Convert.ToInt32(o["MediaType"]), bus = Convert.ToInt32(o["BusType"]);
                media[Convert.ToString(o["DeviceId"])] = bus == 7 ? "USB" : m == 4 ? "SSD" : m == 3 ? "HDD" : "";
            }
            foreach (ManagementBaseObject p in Ask("SELECT DiskNumber, DriveLetter FROM MSFT_Partition"))
            {
                char c = Convert.ToChar(p["DriveLetter"]);
                string kind;
                if (c != '\0' && media.TryGetValue(Convert.ToString(p["DiskNumber"]), out kind)) result[c + ":"] = kind;
            }
        }
        catch (ManagementException) { }
        return result;
    }

    // Буквы проверяем каждые 3 секунды, место на дисках - раз в 30, чтобы не будить переносной диск.
    bool Load()
    {
        List<DriveInfo> drives = new List<DriveInfo>();
        string now = "";
        foreach (DriveInfo d in DriveInfo.GetDrives())
        {
            if (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable) continue;
            if (!d.IsReady) continue;
            drives.Add(d);
            now += d.Name;
        }
        if (now == letters && ++age < 10) return true;
        if (now != letters) kinds = Kinds();
        List<Row> rows = new List<Row>();
        foreach (DriveInfo d in drives)
        {
            try
            {
                string name = d.Name.TrimEnd('\\'), kind;
                if (!kinds.TryGetValue(name, out kind)) kind = d.DriveType == DriveType.Removable ? "USB" : "";
                double used = 100.0 * (d.TotalSize - d.TotalFreeSpace) / d.TotalSize;
                rows.Add(new Row { Name = name, Kind = kind, Used = used, Percent = Math.Round(used) + "%",
                    Note = "свободно " + Size(d.TotalFreeSpace) + " из " + Size(d.TotalSize) });
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        letters = now;
        age = 0;
        Ui(delegate { Draw(rows); });
        return true;
    }
    void Draw(List<Row> rows)
    {
        string key = "";
        foreach (Row r in rows) key += r.Name + r.Kind + r.Note + r.Percent + "|";
        if (key == shown) return;
        shown = key;
        while (Body.Children.Count > 1) Body.Children.RemoveAt(1);
        bool one = rows.Count == 1, many = rows.Count > 3;
        foreach (Row r in rows)
        {
            Grid g = one ? Widths(52, 0, 92) : Widths(44, 36, 0, 52);
            g.Margin = new Thickness(0, one ? 8 : many ? 2 : 7, 0, 0);
            Put(g, Text(one ? 24 : 15, White, r.Name), 0);
            if (one)
            {
                StackPanel p = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                p.Children.Add(Text(13, White, r.Kind));
                p.Children.Add(Text(11, Gray, r.Note));
                Put(g, p, 1);
            }
            else
            {
                Put(g, Text(11, Gray, r.Kind), 1);
                Put(g, Text(11, Gray, r.Note), 2);
            }
            Put(g, Right(Big(one ? 40 : many ? 15 : 20, r.Percent)), one ? 2 : 3);
            Body.Children.Add(g);
            Body.Children.Add(new Border { Background = Line, Height = one ? 8 : many ? 3 : 4, Margin = new Thickness(0, one ? 8 : many ? 1 : 3, 0, 0),
                Child = new Border { Background = White, HorizontalAlignment = HorizontalAlignment.Left, Width = Inner * r.Used / 100 } });
        }        App.Refit();
    }
}

class CalendarWidget : Section
{
    readonly TextBlock month = Text(13, White, "");
    readonly TextBlock[] num = new TextBlock[42];
    readonly Border[] cell = new Border[42];
    DateTime shown;

    public CalendarWidget()
    {
        month.FontWeight = FontWeights.SemiBold;
        Body.Children.Add(month);
        string[] names = { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" };
        Grid head = Columns(7);
        head.Margin = new Thickness(0, 3, 0, 1);
        for (int i = 0; i < 7; i++)
        {
            TextBlock t = Text(11, Gray, names[i]);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            Put(head, t, i);
        }
        Body.Children.Add(head);
        for (int r = 0; r < 6; r++)
        {
            Grid g = Columns(7);
            for (int c = 0; c < 7; c++)
            {
                int i = r * 7 + c;
                num[i] = Text(13, White, "");
                num[i].HorizontalAlignment = HorizontalAlignment.Center;
                cell[i] = new Border { Width = 28, Height = 18, CornerRadius = new CornerRadius(9), Child = num[i] };
                Put(g, cell[i], c);
            }
            Body.Children.Add(g);
        }
        Tick();
        DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        timer.Tick += delegate { Tick(); };
        timer.Start();
    }

    void Tick()
    {
        DateTime today = DateTime.Today;
        if (today == shown) return;
        shown = today;
        string m = today.ToString("MMMM yyyy", Ru);
        month.Text = char.ToUpper(m[0], Ru) + m.Substring(1);
        DateTime first = new DateTime(today.Year, today.Month, 1);
        DateTime d = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));
        for (int i = 0; i < 42; i++, d = d.AddDays(1))
        {
            bool now = d == today;
            num[i].Text = d.Day.ToString();
            num[i].Foreground = now ? Brushes.Black : White;
            num[i].FontWeight = now ? FontWeights.Bold : FontWeights.Normal;
            num[i].Opacity = d.Month == today.Month ? 1 : 0.4;
            cell[i].Background = now ? White : null;
        }
    }
}

class NotesWidget : Section
{
    static readonly string FilePath = Path.Combine(Settings.Dir, "notes.txt");
    readonly TextBox box = new TextBox();
    readonly TextBlock hint = Text(13, Gray, "Нажмите и пишите…");
    readonly DispatcherTimer wait = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    bool dirty;

    public NotesWidget()
    {
        Body.Children.Add(Text(13, Gray, "Заметки"));
        box.AcceptsReturn = true;
        box.TextWrapping = TextWrapping.Wrap;
        box.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        box.Background = Brushes.Transparent;
        box.BorderThickness = new Thickness(0);
        box.Foreground = White;
        box.CaretBrush = White;
        box.SelectionBrush = White;
        box.FontSize = 14;
        box.Padding = new Thickness(0);
        hint.VerticalAlignment = VerticalAlignment.Top;
        hint.Margin = new Thickness(3, 0, 0, 0);
        hint.IsHitTestVisible = false;
        hint.Opacity = 0.7;
        Grid g = new Grid();
        g.Children.Add(box);
        g.Children.Add(hint);
        Body.Children.Add(new Border { Background = Tint(0xFF, 0.12), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8, 7, 8, 7), Margin = new Thickness(0, 6, 0, 2), Child = g });
        try { if (File.Exists(FilePath)) box.Text = File.ReadAllText(FilePath, Encoding.UTF8); }
        catch (Exception)
        {
            // Старый текст прочитать не вышло: не даём писать поверх него.
            box.IsReadOnly = true;
            hint.Text = "Не удалось открыть notes.txt";
        }
        Hint();
        wait.Tick += delegate { Store(); };
        box.TextChanged += delegate { dirty = true; Hint(); wait.Stop(); wait.Start(); };
        box.LostKeyboardFocus += delegate { Store(); };
    }

    public override void Stretch(double height) { box.Height = Math.Max(60, height - 40); }
    void Hint() { hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; }

    public void Store()
    {
        wait.Stop();
        if (!dirty) return;
        try
        {
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, box.Text, Encoding.UTF8);
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, null); else File.Move(temp, FilePath);
            dirty = false;
        }
        catch (IOException) { wait.Start(); }
        catch (UnauthorizedAccessException) { wait.Start(); }
    }
}

static class App
{    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "MonoWidgets";
    static BlockWindow block;
    static NotesWidget notes;
    public static void Refit() { if (block != null) block.Fit(); }
    static bool closing;
    static Mutex mutex;

    static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }

    [STAThread]
    static void Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0] : "";
        if (mode != "--shot")
        {
            mutex = new Mutex(false, "MonoWidgets.Single");
            bool mine;
            try { mine = mutex.WaitOne(mode == "--restart" ? 15000 : 0); } catch (AbandonedMutexException) { mine = true; }
            if (!mine) return;
        }
        if (mode == "--restart") Thread.Sleep(5000);
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        Settings.Load();
        Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.SessionEnding += delegate { closing = true; if (notes != null) notes.Store(); };
        block = new BlockWindow(new ClockWidget(), new WeatherWidget(), new LoadWidget(), new MarketWidget(),
            new PairWidget(new NetWidget(), new HeatWidget()), new PairWidget(new SoundWidget(), new RadioWidget()), new DiskWidget(), new CalendarWidget(), notes = new NotesWidget());
        block.Show();
        if (mode == "--shot")
        {
            DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
            t.Tick += delegate { Shot(args[1]); Quit(); };
            t.Start();
        }
        app.Run();
    }

    static void Shot(string file)
    {
        double w = block.ActualWidth, h = block.ActualHeight;
        DrawingVisual v = new DrawingVisual();
        using (DrawingContext dc = v.RenderOpen())
        {
            string wall = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
            string own = file + ".bg.png";
            if (File.Exists(own)) wall = Path.GetFullPath(own);
            if (File.Exists(wall))
            {
                BitmapFrame pic = BitmapFrame.Create(new Uri(wall), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
                double k = Math.Max(sw / pic.PixelWidth, sh / pic.PixelHeight), pw = pic.PixelWidth * k, ph = pic.PixelHeight * k;
                dc.DrawImage(pic, new Rect((sw - pw) / 2 - block.Left + 24, (sh - ph) / 2 - block.Top + 24, pw, ph));
            }
            dc.DrawRectangle(new VisualBrush((Visual)block.Content), null, new Rect(24, 24, w, h));
        }
        File.WriteAllText(file + ".txt", w + " x " + h + " at " + block.Left + ", " + block.Top);
        RenderTargetBitmap b = new RenderTargetBitmap((int)(2 * (w + 48)), (int)(2 * (h + 48)), 192, 192, PixelFormats.Pbgra32);
        b.Render(v);
        PngBitmapEncoder enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(b));
        using (FileStream f = File.Create(file)) enc.Save(f);
    }

    static void Quit() { closing = true; notes.Store(); Application.Current.Shutdown(); }

    // Проводник при перезапуске закрывает окна рабочего стола: поднимаем виджеты заново.
    public static void WindowLost()
    {
        if (closing) return;
        closing = true;
        notes.Store();
        Process.Start(Exe, "--restart");
        Environment.Exit(0);
    }

    public static ContextMenu BuildMenu()
    {
        ContextMenu m = new ContextMenu();
        MenuItem auto = new MenuItem { Header = "Запускать вместе с Windows", IsCheckable = true };
        auto.Click += delegate
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                if (auto.IsChecked) k.SetValue(RunName, "\"" + Exe + "\""); else k.DeleteValue(RunName, false);
        };
        MenuItem reset = new MenuItem { Header = "Вернуть на место" };
        reset.Click += delegate { block.Reset(); };
        MenuItem quit = new MenuItem { Header = "Закрыть виджеты" };
        quit.Click += delegate { Quit(); };
        m.Items.Add(auto); m.Items.Add(reset); m.Items.Add(new Separator()); m.Items.Add(quit);
        m.Opened += delegate
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                auto.IsChecked = k != null && k.GetValue(RunName) != null;
        };
        return m;
    }
}
