using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

sealed class Flyout : Form
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int key, ref int value, int size);

    readonly Timer hideTimer = new Timer();
    Point anchor;
    Reading mouse, pad;
    const int BatterySpace = 38;
    bool dark;
    readonly float scale;
    readonly Font nameFont, valueFont;

    public static bool IsDark()
    {
        try
        {
            return Convert.ToInt32(Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "SystemUsesLightTheme", 0)) == 0;
        }
        catch { return true; }
    }

    readonly Settings settings;

    public Flyout(Settings options)
    {
        settings = options;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
        nameFont = new Font("Microsoft YaHei UI", 13 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        valueFont = new Font("Microsoft YaHei UI", 13 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
        hideTimer.Interval = 100;
        hideTimer.Tick += delegate
        {
            Point cur = Cursor.Position;
            if (Math.Abs(cur.X-anchor.X) > 9 * scale || Math.Abs(cur.Y-anchor.Y) > 9 * scale)
                Dismiss();
        };
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000080; // 工具窗口，不抢占当前应用焦点。
            cp.ClassStyle |= 0x20000;
            return cp;
        }
    }

    public void SetData(Reading m, Reading p)
    {
        mouse = m.Hidden ? null : m;
        pad = p.Hidden ? null : p;
        if (Visible) Present(true);
    }

    public void Present(bool refresh = false)
    {
        anchor = Cursor.Position;
        if (Visible && !refresh) return;
        dark = IsDark();
        BackColor = dark ? Color.FromArgb(38,39,42) : Color.FromArgb(252,252,253);
        bool two = mouse != null && pad != null;
        int w = 214;
        foreach (var value in new[] {mouse, pad})
        {
            if (value == null) continue;
            string name = value == mouse ? settings.MouseName : settings.GamepadName;
            int nameWidth = TextRenderer.MeasureText(name, nameFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
            int textWidth = TextRenderer.MeasureText(value.Label, valueFont).Width;
            int content = (int)Math.Ceiling((nameWidth + textWidth) / scale);
            w = Math.Max(w, 74 + content + (value.HasBattery ? BatterySpace : 0));
        }
        Size = new Size(Px(w), Px(two ? 82 : 50));
        var area = Screen.FromPoint(anchor).WorkingArea;
        int x = Math.Max(area.Left+Px(6),Math.Min(area.Right-Width-Px(6),anchor.X-Width/2));
        int y = Math.Min(area.Bottom-Height-Px(7),anchor.Y-Height-Px(17));
        if (y < area.Top) y = anchor.Y + Px(22);
        Location = new Point(x,y);
        if (!Visible)
        {
            int corner = 2;
            DwmSetWindowAttribute(Handle, 33, ref corner, 4);
            Show();
        }
        Invalidate();
        hideTimer.Start();
    }

    int Px(float value) { return (int)Math.Round(value * scale); }

    public void Dismiss()
    {
        hideTimer.Stop();
        Hide();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Color fg = dark ? Color.FromArgb(243,244,246) : Color.FromArgb(32,34,39);
        Color line = dark ? Color.FromArgb(187,193,202) : Color.FromArgb(86,96,111);
        if (mouse == null && pad == null)
        {
            TextRenderer.DrawText(g, "暂无可用电量", nameFont, ClientRectangle, line,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        if (mouse != null) Row(g, true, 25, mouse, fg, line);
        if (pad != null) Row(g, false, mouse == null ? 25 : 57, pad, fg, line);
    }

    void Row(Graphics g, bool isMouse, int cy, Reading value, Color fg, Color line)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(Px(25),Px(cy));
        g.ScaleTransform(scale,scale);
        using (var pen = new Pen(line,1.55f))
        using (var path = new GraphicsPath())
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            if (isMouse)
            {
                path.AddArc(-6,-9,12,12,180,180);
                path.AddArc(-6,-3,12,12,0,180);
                path.CloseFigure();
                g.DrawLine(pen,0,-5,0,-2);
            }
            else
            {
                path.AddBezier(-9,4,-8,-4,-7,-7,-3,-6);
                path.AddLine(-3,-6,3,-6);
                path.AddBezier(3,-6,7,-7,8,-4,9,4);
                path.AddBezier(9,4,9,8,6,7,4,4);
                path.AddLine(4,4,-4,4);
                path.AddBezier(-4,4,-6,7,-9,8,-9,4);
                g.DrawLine(pen,-6,-1,-2,-1);
                g.DrawLine(pen,-4,-3,-4,1);
                g.DrawLine(pen,3,0,3.2f,0);
                g.DrawLine(pen,5,-2,5.2f,-2);
            }
            g.DrawPath(pen,path);
        }
        g.Restore(state);
        var flags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        var bounds = new Rectangle(Px(45),Px(cy-14),Width-Px(62),Px(28));
        TextRenderer.DrawText(g, isMouse ? settings.MouseName : settings.GamepadName,
                              nameFont, bounds, fg, flags | TextFormatFlags.NoPrefix);
        if (value.HasBattery)
        {
            Battery(g, bounds.Right - Px(30), Px(cy), value);
            bounds.Width -= Px(BatterySpace);
        }
        if (value.Label.Length > 0)
            TextRenderer.DrawText(g,value.Label,valueFont,bounds,fg,flags | TextFormatFlags.Right);
    }

    void Battery(Graphics g, int x, int y, Reading value)
    {
        var state = g.Save();
        g.TranslateTransform(x,y);
        g.ScaleTransform(scale,scale);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        Color edge = dark ? Color.FromArgb(165,174,184) : Color.FromArgb(112,123,136);
        Color empty = dark ? Color.FromArgb(79,84,92) : Color.FromArgb(218,223,228);
        Color fill = dark ? Color.FromArgb(95,220,161) : Color.FromArgb(9,158,107);
        if (value.Bars == 1 || value.Percent <= 15)
            fill = dark ? Color.FromArgb(255,125,112) : Color.FromArgb(220,70,55);
        else if (value.Bars == 2 || value.Percent <= 30)
            fill = dark ? Color.FromArgb(247,191,88) : Color.FromArgb(211,139,20);

        using (var outline = new GraphicsPath())
        using (var pen = new Pen(edge,1.1f))
        using (var active = new SolidBrush(fill))
        using (var inactive = new SolidBrush(empty))
        {
            outline.AddArc(.5f,-6.5f,5,5,180,90);
            outline.AddArc(21.5f,-6.5f,5,5,270,90);
            outline.AddArc(21.5f,1.5f,5,5,0,90);
            outline.AddArc(.5f,1.5f,5,5,90,90);
            outline.CloseFigure();
            g.DrawPath(pen,outline);
            pen.Width = 2;
            pen.StartCap = pen.EndCap = LineCap.Round;
            g.DrawLine(pen,29,-1.5f,29,1.5f);

            // 精确读数用连续填充，档位读数保留四个独立格子。
            if (value.Percent.HasValue)
            {
                int pct = value.Percent.Value;
                if (pct > 0) g.FillRectangle(active, 2, -4, Math.Max(1f, 23f * pct / 100), 8);
            }
            else
            {
                for (int i=0; i<4; i++)
                    g.FillRectangle(i < value.Bars ? active : inactive, 2 + i*6, -4, 5, 8);
            }
        }
        g.Restore(state);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            hideTimer.Dispose();
            nameFont.Dispose();
            valueFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
