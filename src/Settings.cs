using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// 配置仅选择程序已经支持的读取方式，不允许在配置中指定 HID 指令。
sealed class Settings
{
    public int RefreshSeconds = 15;
    public bool MouseEnabled = true;
    public string MouseName = "G304 X";
    public byte MouseSlot = 1;
    public bool GamepadEnabled = true;
    public string GamepadName = "冰原狼 4";

    public static Settings Load()
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "devices.ini");
        return File.Exists(path) ? Parse(File.ReadAllLines(path, new UTF8Encoding(false, true))) : new Settings();
    }

    public static Settings Parse(IEnumerable<string> lines)
    {
        var result = new Settings();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int n = 0;
        foreach (string line in lines)
        {
            n++;
            string text = line.Trim();
            if (text.Length == 0 || text.StartsWith("#") || text.StartsWith(";")) continue;
            int split = text.IndexOf('=');
            if (split < 1) throw new FormatException("第 " + n + " 行应使用 键=值。");
            string key = text.Substring(0, split).Trim();
            string value = text.Substring(split + 1).Trim();
            if (!keys.Add(key)) throw new FormatException("第 " + n + " 行配置重复。");
            bool valid;
            switch (key.ToLowerInvariant())
            {
                case "refreshseconds":
                    valid = int.TryParse(value, out result.RefreshSeconds) &&
                            result.RefreshSeconds >= 5 && result.RefreshSeconds <= 600;
                    break;
                case "mouseenabled": valid = bool.TryParse(value, out result.MouseEnabled); break;
                case "gamepadenabled": valid = bool.TryParse(value, out result.GamepadEnabled); break;
                case "mouseslot":
                    valid = byte.TryParse(value, out result.MouseSlot) &&
                            (result.MouseSlot == 1 || result.MouseSlot == 2);
                    break;
                case "mousename":
                case "gamepadname":
                    valid = value.Length > 0 && value.Length <= 24 && value.IndexOf('\t') < 0;
                    if (key.Equals("MouseName", StringComparison.OrdinalIgnoreCase)) result.MouseName = value;
                    else result.GamepadName = value;
                    break;
                default: throw new FormatException("第 " + n + " 行含有不支持的配置项。");
            }
            if (!valid) throw new FormatException("第 " + n + " 行 " + key + " 的值无效。");
        }
        if (!result.MouseEnabled && !result.GamepadEnabled)
            throw new FormatException("请至少启用一类设备。");
        return result;
    }
}
