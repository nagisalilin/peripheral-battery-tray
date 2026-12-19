using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

static class Devices
{
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List_SizeW(out int n, ref Guid guid, string id, int flags);
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_ListW(ref Guid guid, string id, [Out] char[] buf, int n, int flags);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string path, uint access, int share, IntPtr sa, int mode, int flags, IntPtr template);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, [Out] ushort[] caps);
    [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h, IntPtr overlapped);
    public static bool DebugMode { get; set; }
    static void Log(string message) { if (DebugMode) Console.WriteLine(message); }

    static IEnumerable<string> Paths()
    {
        Guid g;
        HidD_GetHidGuid(out g);
        int n;
        if (CM_Get_Device_Interface_List_SizeW(out n, ref g, null, 0) != 0) yield break;
        char[] buf = new char[n];
        if (CM_Get_Device_Interface_ListW(ref g, null, buf, n, 0) != 0) yield break;
        foreach (string path in new string(buf).ToLowerInvariant().Split('\0'))
            if (path.Contains("vid_046d&pid_c547&mi_02"))
                yield return path;
    }

    static ushort[] Caps(SafeFileHandle h)
    {
        ushort[] caps = new ushort[32];
        IntPtr p;
        if (HidD_GetPreparsedData(h, out p))
        {
            try { HidP_GetCaps(p, caps); }
            finally { HidD_FreePreparsedData(p); }
        }
        return caps;
    }

    // 使用独立的软件标识匹配应答，跳过接收器上其他应用的消息。
    static byte[] Query(FileStream io, byte slot, byte feature, int fn, int arg)
    {
        const int size = 20;
        byte[] req = new byte[size];
        req[0] = 0x11;
        req[1] = slot;
        req[2] = feature;
        req[3] = (byte)((fn << 4) | 0x0D);
        req[4] = (byte)(arg >> 8);
        req[5] = (byte)arg;
        Log(">> " + BitConverter.ToString(req));
        IAsyncResult write = io.BeginWrite(req, 0, size, null, null);
        using (var wait = write.AsyncWaitHandle)
        {
            if (!wait.WaitOne(500)) CancelIoEx(io.SafeFileHandle, IntPtr.Zero);
            io.EndWrite(write);
        }
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 700)
        {
            byte[] reply = new byte[size];
            var read = io.BeginRead(reply, 0, size, null, null);
            using (var wait = read.AsyncWaitHandle)
            {
                if (!wait.WaitOne(Math.Max(1, 700 - (int)clock.ElapsedMilliseconds)))
                {
                    CancelIoEx(io.SafeFileHandle, IntPtr.Zero);
                    try { io.EndRead(read); } catch (IOException) { } catch (OperationCanceledException) { }
                    return null;
                }
                if (io.EndRead(read) < 7) return null;
            }
            if (reply[1] != slot) continue;
            if ((reply[2] == 0xff || reply[2] == 0x8f) && reply[3] == feature && reply[4] == req[3])
            {
                Log("!! " + BitConverter.ToString(reply));
                return null;
            }
            if (reply[2] == feature && reply[3] == req[3])
            {
                Log("<< " + BitConverter.ToString(reply));
                return reply;
            }
        }
        return null;
    }

    public static Reading Decode(byte[] info, bool precise)
    {
        int pct = info[4];
        int state = info[6];
        string status = state == 1 || state == 2 || state == 4 ? "充电中" :
                        state == 3 ? "已充满" : state == 7 ? "充电异常" : "";
        if (precise && pct <= 100)
            return Reading.Exact(pct, status);
        switch (info[5])
        {
            case 1: return Reading.Coarse(1, status);
            case 2: return Reading.Coarse(2, status);
            case 4: return Reading.Coarse(3, status);
            case 8: return Reading.Coarse(4, status);
            default: return new Reading("未上报电量");
        }
    }

    static Reading ReadSlot(FileStream io, byte slot)
    {
        // 先查特性编号，再读取能力和电量。仅发送查询，不改接收器配置。
        var root = Query(io, slot, 0, 0, 0x1004);
        if (root == null) return null;
        if (root[4] != 0)
        {
            var caps = Query(io, slot, root[4], 0, 0);
            var data = Query(io, slot, root[4], 1, 0);
            if (data != null && caps != null)
                return Decode(data, (caps[5] & 2) != 0);
        }
        root = Query(io, slot, 0, 0, 0x1000);
        if (root != null && root[4] != 0)
        {
            var data = Query(io, slot, root[4], 0, 0);
            if (data != null && data[4] <= 100) return Decode(data, true);
        }
        return new Reading("未上报电量");
    }

    public static Reading Read(byte slot)
    {
        Reading result = new Reading("未插入接收器", true);
        foreach (string path in Paths())
        {
            using (var h = CreateFileW(path, 0xc0000000u, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero))
            {
                if (h.IsInvalid)
                {
                    Log("打开接收器失败 " + Marshal.GetLastWin32Error());
                    result = new Reading("无法访问接收器");
                    continue;
                }
                var c = Caps(h);
                if (c[1] != 0xff00 || c[0] != 2 || c[2] != 20 || c[3] != 20) continue;
                using (var io = new FileStream(h, FileAccess.ReadWrite, 1, true))
                {
                    var r = ReadSlot(io, slot);
                    if (r != null) return r;
                    result = new Reading("休眠或未响应", true);
                }
            }
        }
        return result;
    }
}
