using System.Runtime.InteropServices;
using System.Text;

namespace Ordo.App;

[StructLayout(LayoutKind.Sequential)]
public struct Box
{
    public int Left, Top, Right, Bottom;
    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
    public static Box At(double x, double y, double w, double h) => new() { Left = (int)x, Top = (int)y, Right = (int)(x + w), Bottom = (int)(y + h) };
}

public static unsafe class Native
{
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Box r);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Box v, int n);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLong(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] public static extern bool LockWorkStation();
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr h, string? root, uint flags);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public Box Full, Work; public uint Flags; }
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfo i);

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr p, uint access, out IntPtr t);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr t, int cls, out int v, int len, out int got);

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
    public static void DarkTitle(IntPtr h) { var on = 1; DwmSetWindowAttribute(h, 20, ref on, 4); }

    public static string Title(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Class(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static uint Pid(IntPtr h) { GetWindowThreadProcessId(h, out var p); return p; }

    public static string ProcessName(IntPtr h)
    {
        try { using var p = System.Diagnostics.Process.GetProcessById((int)Pid(h)); return p.ProcessName; } catch { return ""; }
    }

    public static Box Bounds(IntPtr h) => DwmGetWindowAttribute(h, 9, out Box b, sizeof(Box)) == 0 && b.Width > 0 ? b : GetWindowRect(h, out b) ? b : default;

    public static (Box full, Box work) Monitor(IntPtr h)
    {
        var i = new MonitorInfo { Size = sizeof(MonitorInfo) }; GetMonitorInfo(MonitorFromWindow(h, 1), ref i); return (i.Full, i.Work);
    }

    /// Real application windows, front to back, without our own.
    public static List<IntPtr> Windows()
    {
        var all = new List<IntPtr>(); var me = (uint)Environment.ProcessId;
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || Title(h).Length == 0 || Pid(h) == me) return true;
            if ((GetWindowLong(h, -20) & 0x80) != 0) return true;                       // tool window
            if (DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0) return true;
            if (Class(h) is "Progman" or "WorkerW" or "Shell_TrayWnd") return true;
            all.Add(h); return true;
        }, IntPtr.Zero);
        return all;
    }

    public static bool Activate(IntPtr h)
    {
        if (IsIconic(h)) ShowWindow(h, 9);
        for (var i = 0; i < 6 && GetForegroundWindow() != h; i++)
        {
            var front = GetForegroundWindow(); var them = GetWindowThreadProcessId(front, out _); var us = GetCurrentThreadId();
            Keys.Nudge();                                                                 // Windows only lets the last input source change focus
            AttachThreadInput(us, them, true); BringWindowToTop(h); SetForegroundWindow(h); AttachThreadInput(us, them, false);
            Thread.Sleep(80);
        }
        return GetForegroundWindow() == h;
    }

    static bool? Elevated(uint pid)
    {
        var p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return null;
        try { if (!OpenProcessToken(p, 8, out var t)) return null; try { return GetTokenInformation(t, 20, out var v, 4, out _) && v != 0; } finally { CloseHandle(t); } } finally { CloseHandle(p); }
    }

    /// Windows blocks a normal program from controlling one that runs as administrator.
    public static bool OutOfReach(IntPtr h) => Elevated((uint)Environment.ProcessId) == false && Elevated(Pid(h)) != false;
}
