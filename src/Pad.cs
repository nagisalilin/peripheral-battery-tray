using System;
using Windows.Gaming.Input;

sealed class Reading
{
    // 百分比和档位分开保存，避免把一格电量换算成虚假的精确值。
    public readonly int? Percent;
    public readonly int Bars;
    public readonly string Label;
    public readonly bool Hidden;

    public bool HasBattery { get { return Percent.HasValue || Bars > 0; } }
    public string Detail { get { return Bars > 0 ? Bars + "/4 格 " + Label : Label; } }

    public Reading(string message, bool hidden = false)
    {
        Label = message;
        Hidden = hidden;
    }

    Reading(int? percent, int bars, string status)
    {
        Percent = percent;
        Bars = bars;
        Label = percent.HasValue ? percent + "%" + (status.Length == 0 ? "" : " · " + status) : status;
    }

    public static Reading Exact(int percent, string status)
    {
        return new Reading(percent, 0, status);
    }

    public static Reading Coarse(int bars, string status)
    {
        return new Reading(null, bars, status);
    }

    public Reading Cached()
    {
        return new Reading(Percent, Bars, "上次");
    }
}

static class Pad
{
    public static Reading Decode(int remaining, int full, string status, bool basic = true)
    {
        if (status == "NotPresent" || full <= 0 || remaining < 0 || remaining > full)
            return new Reading("未上报电量");
        int pct = (int)Math.Round(100.0 * remaining / full);
        string note = status == "Charging" ? "充电中" : "";
        // 只对简化报告中正好落在四个系统档位的数值显示格数。
        if (basic && 100L * remaining == (long)pct * full)
        {
            switch (pct)
            {
                case 10: return Reading.Coarse(1, note);
                case 40: return Reading.Coarse(2, note);
                case 70: return Reading.Coarse(3, note);
                case 100: return Reading.Coarse(4, note);
            }
        }
        return Reading.Exact(pct, note);
    }

    public static Reading Read()
    {
        var pads = Gamepad.Gamepads;
        if (pads.Count == 0) return new Reading("未连接或休眠", true);
        if (pads.Count > 1) return new Reading("有多个手柄，无法区分");
        var b = pads[0].TryGetBatteryReport();
        if (b == null) return new Reading("未上报电量");
        bool basic = !b.DesignCapacityInMilliwattHours.HasValue && !b.ChargeRateInMilliwatts.HasValue;
        return Decode(b.RemainingCapacityInMilliwattHours ?? -1,
                      b.FullChargeCapacityInMilliwattHours ?? 0, b.Status.ToString(), basic);
    }
}
