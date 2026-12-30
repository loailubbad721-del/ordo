using System.Runtime.InteropServices;

namespace Ordo.App;

/// Keyboard and mouse, sent the way a real one would. Every loop checks the stop signal before each event.
public static class Keys
{
    [StructLayout(LayoutKind.Sequential)] struct Mouse { public int X, Y; public uint Data, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] struct Key { public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Explicit)] struct Any { [FieldOffset(0)] public Mouse M; [FieldOffset(0)] public Key K; }
    [StructLayout(LayoutKind.Sequential)] struct Input { public uint Type; public Any A; }
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, Input[] i, int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

    /// Raised around our own Esc so it isn't taken for the user's stop key.
    public static Action<bool>? OwnEscape;

    static readonly Dictionary<string, ushort> Codes = new()
    {
        ["ctrl"] = 0x11, ["shift"] = 0x10, ["alt"] = 0x12, ["win"] = 0x5B, ["enter"] = 0x0D, ["esc"] = 0x1B, ["tab"] = 9, ["space"] = 0x20, ["backspace"] = 8, ["delete"] = 0x2E, ["home"] = 0x24, ["end"] = 0x23,
        ["pageup"] = 0x21, ["pagedown"] = 0x22, ["left"] = 0x25, ["up"] = 0x26, ["right"] = 0x27, ["down"] = 0x28, ["plus"] = 0xBB, ["minus"] = 0xBD,
        ["volumeup"] = 0xAF, ["volumedown"] = 0xAE, ["mute"] = 0xAD, ["playpause"] = 0xB3, ["next"] = 0xB0, ["previous"] = 0xB1
    };
    static readonly HashSet<ushort> Extended = [0x2E, 0x24, 0x23, 0x21, 0x22, 0x25, 0x26, 0x27, 0x28, 0x5B, 0xAF, 0xAE, 0xAD, 0xB3, 0xB0, 0xB1];

    /// Marks mouse events as ORDO's own, so a click by anyone else can stop it.
    public static IntPtr Tag = 0x4F52444F;

    static ushort Code(string k) => Codes.TryGetValue(k, out var v) ? v : k.Length == 1 ? char.ToUpperInvariant(k[0]) : (ushort)(0x6F + int.Parse(k[1..]));
    static Input K(ushort vk, bool up) => new() { Type = 1, A = new() { K = new() { Vk = vk, Flags = (up ? 2u : 0) | (Extended.Contains(vk) ? 1u : 0) } } };
    static Input U(char c, bool up) => new() { Type = 1, A = new() { K = new() { Scan = c, Flags = 4u | (up ? 2u : 0) } } };
    static Input M(uint flags, int x = 0, int y = 0, int data = 0) => new() { Type = 0, A = new() { M = new() { X = x, Y = y, Flags = flags, Data = (uint)data, Extra = Tag } } };
    static void Send(params Input[] i)
    {
        if (SendInput((uint)i.Length, i, Marshal.SizeOf<Input>()) != i.Length) throw new InvalidOperationException("Windows refused the input");
    }

    public static void Nudge() { try { Send(K(0xE8, false), K(0xE8, true)); } catch { } }        // an unassigned key

    public static void Tap(string chord, CancellationToken ct, int times = 1)
    {
        var codes = chord.Split('+').Select(Code).ToArray(); var esc = codes.Contains((ushort)0x1B);
        if (esc) OwnEscape?.Invoke(true);
        try
        {
            for (var n = 0; n < times; n++)
            {
                ct.ThrowIfCancellationRequested();
                Send([.. codes.Select(c => K(c, false)), .. codes.Reverse().Select(c => K(c, true))]);
                ct.WaitHandle.WaitOne(35);
            }
        }
        finally { if (esc) { Thread.Sleep(60); OwnEscape?.Invoke(false); } }
    }

    public static void Type(string text, CancellationToken ct)
    {
        foreach (var c in text)
        {
            ct.ThrowIfCancellationRequested();
            if (c == '\n') Send(K(0x0D, false), K(0x0D, true)); else if (c != '\r') Send(U(c, false), U(c, true));
            ct.WaitHandle.WaitOne(12);
        }
        ct.ThrowIfCancellationRequested();
    }

    /// Lets go of anything a cancelled step may have left held down.
    public static void Release()
    {
        var up = new List<Input>();
        foreach (ushort k in (ushort[])[0x11, 0x10, 0x12, 0x5B]) if (GetAsyncKeyState(k) < 0) up.Add(K(k, true));
        if (GetAsyncKeyState(1) < 0) up.Add(M(4)); if (GetAsyncKeyState(2) < 0) up.Add(M(0x10));
        if (up.Count > 0) try { Send([.. up]); } catch { }
    }

    static void Move(double x, double y)
    {
        int l = Native.GetSystemMetrics(76), t = Native.GetSystemMetrics(77), w = Native.GetSystemMetrics(78), h = Native.GetSystemMetrics(79);
        Send(M(0x0001 | 0x8000 | 0x4000, (int)Math.Ceiling((x - l) * 65536 / w), (int)Math.Ceiling((y - t) * 65536 / h)));
    }

    public static void Click(double x, double y, CancellationToken ct, bool right = false, int times = 1)
    {
        ct.ThrowIfCancellationRequested(); Move(x, y); ct.WaitHandle.WaitOne(60); ct.ThrowIfCancellationRequested();
        for (var i = 0; i < times; i++) { Send(M(right ? 8u : 2u), M(right ? 0x10u : 4u)); if (i + 1 < times) Thread.Sleep(60); }
    }

    public static void Wheel(int notches, CancellationToken ct)
    {
        for (var i = 0; i < Math.Abs(notches); i++) { ct.ThrowIfCancellationRequested(); Send(M(0x800, data: notches > 0 ? 120 : -120)); ct.WaitHandle.WaitOne(18); }
    }

    public static void MoveTo(double x, double y) => Move(x, y);

    public static void Stroke((double X, double Y)[] points, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); Move(points[0].X, points[0].Y); ct.WaitHandle.WaitOne(60); ct.ThrowIfCancellationRequested(); Send(M(2));
        try
        {
            for (var i = 1; i < points.Length; i++)
            {
                var (a, b) = (points[i - 1], points[i]); var n = Math.Max(1, (int)(Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2)) / 14));
                for (var k = 1; k <= n; k++) { ct.ThrowIfCancellationRequested(); Move(a.X + (b.X - a.X) * k / n, a.Y + (b.Y - a.Y) * k / n); ct.WaitHandle.WaitOne(7); }
            }
        }
        finally { Send(M(4)); }
        ct.WaitHandle.WaitOne(60);
    }
}
