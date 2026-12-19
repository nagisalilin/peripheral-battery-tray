using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class Tray : ApplicationContext
{
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    readonly Settings settings;
    readonly Flyout panel;
    bool dark;
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly Timer timer = new Timer();
    bool closed, busy;
    Reading lastMouse;
    DateTime lastSeen, lastPoll;

    [STAThread]
    static void Main()
    {
        bool created;
        using (var guard = new System.Threading.Mutex(true, @"Local\G304X_Direwolf4_Battery_Tray", out created))
        {
            if (!created) return;
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Settings options;
            try { options = Settings.Load(); }
            catch (Exception e)
            {
                MessageBox.Show("无法读取 devices.ini。\n" + e.Message, "外设电量", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            using (var app = new Tray(options)) Application.Run(app);
        }
    }

    Tray(Settings options)
    {
        settings = options;
        panel = new Flyout(options);
        menu.ShowImageMargin = false;
        menu.Items.Add("退出", null, delegate { ExitThread(); });
        tray.ContextMenuStrip = menu;
        menu.Opening += delegate { panel.Dismiss(); };
        tray.MouseMove += delegate
        {
            if (!menu.Visible) panel.Present(false);
            if ((DateTime.UtcNow - lastPoll).TotalSeconds > 5) Update();
        };
        tray.MouseClick += delegate(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                panel.Present(false);
                Update();
            }
        };
        dark = Flyout.IsDark();
        tray.Icon = Draw(dark);
        tray.Visible = true;
        // Windows 首次访问会异步枚举手柄。
        if (settings.GamepadEnabled)
        {
            try { Pad.Read(); } catch (Exception) { }
        }
        timer.Interval = 1000;
        timer.Tick += delegate { timer.Interval = settings.RefreshSeconds * 1000; Update(); };
        timer.Start();
    }

    async void Update()
    {
        if (busy || closed) return;
        busy = true;
        lastPoll = DateTime.UtcNow;
        Reading p, m;
        try { p = settings.GamepadEnabled ? Pad.Read() : new Reading("", true); }
        catch (Exception) { p = new Reading("未上报"); }
        try { m = settings.MouseEnabled ? await Task.Run(() => Devices.Read(settings.MouseSlot)) : new Reading("", true); }
        catch (Exception) { m = new Reading("未上报"); }
        if (closed) return;
        if (m.HasBattery)
        {
            lastMouse = m;
            lastSeen = DateTime.UtcNow;
        }
        else if (m.Hidden && m.Label == "休眠或未响应" && lastMouse != null &&
                 DateTime.UtcNow - lastSeen < TimeSpan.FromHours(1))
        {
            m = lastMouse.Cached();
        }
        panel.SetData(m, p);
        bool current = Flyout.IsDark();
        if (current != dark)
        {
            dark = current;
            var old = tray.Icon;
            tray.Icon = Draw(dark);
            old.Dispose();
        }
        busy = false;
    }

    // 波纹表示无线外设，三格电芯是固定标志，不汇总设备电量。
    static Icon Draw(bool dark)
    {
        int size = SystemInformation.SmallIconSize.Width;
        Color ink = dark ? Color.FromArgb(250,252,255) : Color.FromArgb(28,42,51);
        Color green = dark ? Color.FromArgb(101,236,172) : Color.FromArgb(0,138,91);
        using (var bmp = new Bitmap(size, size))
        using (var g = Graphics.FromImage(bmp))
        using (var shape = new GraphicsPath())
        using (var pen = new Pen(ink, 1.8f))
        using (var cell = new SolidBrush(green))
        {
            // 按系统托盘实际尺寸绘制，让 16 像素下的电芯之间仍留有间隙。
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.ScaleTransform(size / 16f, size / 16f);
            pen.StartCap = pen.EndCap = LineCap.Round;
            g.DrawBezier(pen, 2.9f,2.7f, 5.3f,0.45f, 8.7f,0.45f, 11.1f,2.7f);
            g.DrawBezier(pen, 5.05f,4.8f, 6.15f,3.75f, 7.85f,3.75f, 8.95f,4.8f);
            pen.StartCap = pen.EndCap = LineCap.Flat;
            shape.AddArc(.75f,7.25f,3,3,180,90);
            shape.AddArc(10.25f,7.25f,3,3,270,90);
            shape.AddArc(10.25f,11.75f,3,3,0,90);
            shape.AddArc(.75f,11.75f,3,3,90,90);
            shape.CloseFigure();
            g.DrawPath(pen, shape);
            g.DrawLine(pen, 15.2f,9, 15.2f,13);
            for (int i=0; i<3; i++) g.FillRectangle(cell, 3+i*3,9,2,4);
            IntPtr h = bmp.GetHicon();
            try { return (Icon)Icon.FromHandle(h).Clone(); }
            finally { DestroyIcon(h); }
        }
    }

    protected override void ExitThreadCore()
    {
        closed = true;
        timer.Dispose();
        tray.Visible = false;
        var icon = tray.Icon;
        tray.Dispose();
        icon.Dispose();
        panel.Dispose();
        menu.Dispose();
        base.ExitThreadCore();
    }
}
