using System;
using System.Threading;
class Verify
{
    static void Expect(string actual, string desired)
    {
        if (actual != desired) throw new Exception(actual + " != " + desired);
    }
    static void CheckSettings()
    {
        var s = Settings.Parse(new[] { "# 注释", "GamepadName=无线手柄", "MouseSlot=2", "MouseEnabled=false", "RefreshSeconds=60" });
        if (s.GamepadName != "无线手柄" || s.MouseSlot != 2 || s.MouseEnabled || s.RefreshSeconds != 60)
            throw new Exception("配置读取失败");
        foreach (var bad in new[] { "MouseSlot=0", "RefreshSeconds=2", "MouseName=", "Unknown=true", "MouseEnabled=1" })
        {
            try { Settings.Parse(new[] { bad }); }
            catch (FormatException) { continue; }
            throw new Exception("错误配置未拦截 " + bad);
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        for (int i = 0; i < 4; i++)
        {
            var level = Pad.Decode(100 + 300 * i, 1000, "Discharging");
            if (level.Bars != i + 1 || level.Percent.HasValue || level.Label != "")
                throw new Exception("手柄档位不正确");
        }
        Expect(Pad.Decode(0, 0, "Discharging").Label, "未上报电量");
        Expect(Pad.Decode(100, 1000, "Discharging", false).Label, "10%");
        Expect(Pad.Decode(704, 1000, "Discharging").Label, "70%");
        Expect(Pad.Decode(400, 1000, "Charging").Label, "充电中");
        byte[] p = new byte[20];
        p[5] = 4;
        var coarse = Devices.Decode(p, false);
        if (coarse.Bars != 3 || coarse.Cached().Bars != 3 || coarse.Percent.HasValue)
            throw new Exception("鼠标档位不正确");
        Expect(Devices.Decode(p, true).Label, "0%");
        Expect(coarse.Cached().Label, "上次");
        p[4] = 75;
        p[6] = 1;
        Expect(Devices.Decode(p, true).Detail, "75% · 充电中");
        byte[] actual = { 0x11, 1, 6, 0x1d, 0x51, 8, 0 };
        Expect(Devices.Decode(actual, true).Detail, "81%");
        Expect(Devices.Decode(actual, true).Cached().Label, "81% · 上次");
        CheckSettings();
        Console.WriteLine("读数转换和配置测试通过");
        if (args.Length == 0) return;
        var options = Settings.Load();
        if (args[0] == "--check-config")
        {
            Console.WriteLine("配置有效");
            return;
        }
        if (args[0] != "--probe") throw new ArgumentException("参数应为 --check-config 或 --probe");
        if (options.GamepadEnabled)
        {
            Pad.Read();
            Thread.Sleep(900);
            Console.WriteLine("手柄 " + Pad.Read().Detail);
        }
        if (options.MouseEnabled) Console.WriteLine("鼠标 " + Devices.Read(options.MouseSlot).Detail);
    }
}
