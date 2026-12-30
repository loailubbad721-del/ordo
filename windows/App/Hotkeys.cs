using System.Windows.Interop;

namespace Ordo.App;

/// System-wide keys: the listen shortcut always, Esc only while there is something to stop.
public sealed class Hotkeys : IDisposable
{
    readonly HwndSource _w = new(new HwndSourceParameters("ORDO keys") { ParentWindow = new IntPtr(-3), WindowStyle = 0 }); bool _esc;
    public event Action? Listen, Stop;

    public Hotkeys() => _w.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) => { if (m == 0x312) { done = true; if (w == 1) Listen?.Invoke(); else if (w == 2) Stop?.Invoke(); } return IntPtr.Zero; });

    public bool Set(string shortcut)
    {
        Native.UnregisterHotKey(_w.Handle, 1); uint mod = 0x4000, vk = 0;                // no repeat while held
        foreach (var p in shortcut.Split('+')) switch (p) { case "Ctrl": mod |= 2; break; case "Alt": mod |= 1; break; case "Shift": mod |= 4; break; case "Space": vk = 0x20; break; default: vk = p.Length > 1 ? 0x6F + uint.Parse(p[1..]) : p[0]; break; }
        return Native.RegisterHotKey(_w.Handle, 1, mod, vk);
    }

    public void Escape(bool on) { if (on == _esc) return; _esc = on; if (on) Native.RegisterHotKey(_w.Handle, 2, 0x4000, 0x1B); else Native.UnregisterHotKey(_w.Handle, 2); }
    public void Dispose() { Native.UnregisterHotKey(_w.Handle, 1); Native.UnregisterHotKey(_w.Handle, 2); _w.Dispose(); }
}
