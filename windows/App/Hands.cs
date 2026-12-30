using System.Diagnostics;
using System.IO;

namespace Ordo.App;

public sealed record Outcome(bool Ok, Say Text);

/// Carries out one step on the desktop. Runs off the UI thread; the token is the stop button.
public sealed class Hands(Apps apps, Marks marks)
{
    /// True when nothing in the steps depends on exact wording, so the quick speech model's version is good enough.
    public bool Plain(List<Command> steps) => steps.Count > 0 && steps.All(c => c.Kind switch
    {
        Kind.Yes => false,                                                            // a yes is always heard twice
        Kind.Type or Kind.Search or Kind.Click or Kind.DoubleClick or Kind.RightClick => c.Arg.Length == 0,
        Kind.Open or Kind.Close or Kind.SwitchTo => c.Arg.Length == 0 || apps.Knows(c.Arg), _ => true
    });

    static Outcome Yes(string ar, string en) => new(true, new(ar, en));
    static Outcome Not(string ar, string en) => new(false, new(ar, en));
    static readonly Outcome NoWindow = Not("ما في نافذة مفتوحة قدّامي.", "There's no window in front.");

    /// The window the user is in: never ours, never the desktop.
    public static IntPtr Front()
    {
        var f = Native.GetForegroundWindow(); var all = Native.Windows();
        return all.Contains(f) ? f : Native.Pid(f) == Environment.ProcessId || Native.Class(f) is "Shell_TrayWnd" ? all.FirstOrDefault(w => !Native.IsIconic(w)) : IntPtr.Zero;
    }

    Spot? _target; IntPtr _window; bool _typed;

    /// Works out what a step is about to touch, so the confirmation can name it.
    public Scene Look(Command c, CancellationToken ct)
    {
        _window = Front(); _target = null; var app = Native.ProcessName(_window);
        if (c.Kind == Kind.Number || (c.N > 0 && c.Kind is Kind.DoubleClick or Kind.RightClick)) _target = marks.At(c.N);
        else if (c.Kind is Kind.Click or Kind.DoubleClick or Kind.RightClick) _target = c.Arg.Length == 0 ? marks.Aim : Screen.Find(c.Arg, _window, ct);
        return new(app, c.Kind == Kind.Press && c.Arg is "enter" or "space" ? Screen.FocusedButton() : _target?.Name ?? "", _typed, Native.Title(_window));
    }

    List<Spot> _items = []; Box _pictured; IntPtr _itemsOf; bool _acted;

    /// What the smart mode gets to know: window names, the front window's buttons and, if allowed, a picture.
    public (View view, byte[]? picture) Observe(bool look, bool names, CancellationToken ct)
    {
        var w = Front(); _itemsOf = w; _items = names && w != IntPtr.Zero ? Screen.Clickable(w, ct) : []; _acted = false; byte[]? picture = null; _pictured = default;
        if (look)
        {
            _pictured = Native.Monitor(w == IntPtr.Zero ? Native.GetForegroundWindow() : w).full; using var full = new System.Drawing.Bitmap(_pictured.Width, _pictured.Height); using (var g = System.Drawing.Graphics.FromImage(full)) g.CopyFromScreen(_pictured.Left, _pictured.Top, 0, 0, full.Size);
            var k = Math.Min(1, 1440.0 / full.Width); using var small = new System.Drawing.Bitmap((int)(full.Width * k), (int)(full.Height * k)); using (var g = System.Drawing.Graphics.FromImage(small)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(full, 0, 0, small.Width, small.Height); }
            var m = new MemoryStream(); small.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg); picture = m.ToArray();
        }
        return (new(names ? Native.ProcessName(w) : "", names ? Native.Title(w) : "", names ? [.. Native.Windows().Select(Native.Title)] : [], [.. _items.Select(s => s.Name)], picture is not null), picture);
    }

    /// Like Look for a spoken step, but the target may be an item from the list or a point in the picture.
    public Scene Look(Step s, CancellationToken ct)
    {
        var c = s.Do; if (c.Kind is not (Kind.Click or Kind.DoubleClick or Kind.RightClick) || (s.Item == 0 && s.X < 0)) return Look(c, ct);
        _window = Front(); _target = null;
        if (s.Item > 0 && s.Item <= _items.Count)
        {
            var was = _items[s.Item - 1]; _target = was;
            if ((_acted || _window != _itemsOf) && was.Name.Length > 0) _target = Screen.Clickable(_window, ct).Where(x => x.Name == was.Name).OrderBy(x => Math.Abs(x.Cx - was.Cx) + Math.Abs(x.Cy - was.Cy)).FirstOrDefault();      // things may have moved
        }
        else if (s.X >= 0 && s.Y >= 0 && _pictured.Width > 0)
        {
            double x = _pictured.Left + _pictured.Width * Math.Min(s.X, 1000) / 1000.0, y = _pictured.Top + _pictured.Height * Math.Min(s.Y, 1000) / 1000.0; var name = Screen.NameAt(x, y); _target = new(name.Length > 0 ? name : c.Arg, x, y, 0, 0);
        }
        return new(Native.ProcessName(_window), (_target?.Name ?? "") + (c.Arg.Length > 0 && c.Arg != _target?.Name ? $" ({c.Arg})" : ""), _typed, Native.Title(_window));
    }

    /// The window changed while the user was being asked: the "yes" was for something else.
    public bool Moved(Command c) => c.Kind is Kind.Click or Kind.DoubleClick or Kind.RightClick or Kind.Number or Kind.Press or Kind.Type or Kind.Delete && Front() != _window;

    public Outcome Do(Command c, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); _acted = true;
        var needsFront = c.Kind is Kind.Close or Kind.Minimize or Kind.Maximize or Kind.Restore or Kind.SnapLeft or Kind.SnapRight or Kind.Type or Kind.Press or Kind.Click or Kind.DoubleClick or Kind.RightClick or Kind.Number or Kind.ScrollUp or Kind.ScrollDown or Kind.Draw or Kind.Delete or Kind.ShowNumbers;
        if (needsFront && !(c.Kind == Kind.Close && c.Arg != "") && !(c.Arg == "win"))
        {
            if (_window == IntPtr.Zero || !Native.IsWindow(_window)) return NoWindow;
            if (Native.OutOfReach(_window)) return Not("هالبرنامج شغّال كمسؤول، وويندوز ما بيسمحلي أتحكم فيه.", "That program runs as administrator, so Windows won't let me control it.");
            if (Native.GetForegroundWindow() != _window) Native.Activate(_window);
        }
        if (c.Kind is not (Kind.Number or Kind.Click or Kind.DoubleClick or Kind.RightClick or Kind.ShowNumbers or Kind.ShowGrid)) marks.Clear();
        _typed = c.Kind == Kind.Type;
        switch (c.Kind)
        {
            case Kind.Open:
                if (apps.Open(c.Arg, ct) is not { } o) return Not($"ما لقيت برنامج اسمه \"{c.Arg}\".", $"I couldn't find an app called \"{c.Arg}\".");
                return o.window == IntPtr.Zero ? Not($"شغّلت {o.name}، بس نافذته ما طلعت.", $"I started {o.name}, but its window didn't appear.") : Yes($"فتحت {o.name}.", $"Opened {o.name}.");
            case Kind.SwitchTo:
                var to = Apps.Running(c.Arg); if (to == IntPtr.Zero) return Not($"\"{c.Arg}\" مش مفتوح.", $"\"{c.Arg}\" isn't open.");
                return Native.Activate(to) ? Yes("تم.", "Done.") : Not("ويندوز ما سمح أبدّل للنافذة.", "Windows wouldn't let me switch to that window.");
            case Kind.Close:
                var w = c.Arg == "" ? _window : Apps.Running(c.Arg); if (w == IntPtr.Zero) return Not($"\"{c.Arg}\" مش مفتوح.", $"\"{c.Arg}\" isn't open.");
                Native.PostMessage(w, 0x10, IntPtr.Zero, IntPtr.Zero);                    // asks politely: unsaved work still gets the app's own question
                for (var i = 0; i < 15 && Native.IsWindow(w) && Native.IsWindowVisible(w); i++) ct.WaitHandle.WaitOne(100);
                return Native.IsWindow(w) && Native.IsWindowVisible(w) ? Yes("البرنامج عم يسألك إشي قبل ما يسكّر.", "The app is asking you something before it closes.") : Yes("سكّرتها.", "Closed.");
            case Kind.Minimize: Native.ShowWindow(_window, 6); return Yes("تم.", "Done.");
            case Kind.Maximize: Native.ShowWindow(_window, 3); return Yes("تم.", "Done.");
            case Kind.Restore: Native.ShowWindow(_window, 9); return Yes("تم.", "Done.");
            case Kind.SnapLeft: Keys.Tap("win+left", ct); Thread.Sleep(250); Keys.Tap("esc", ct); return Yes("تم.", "Done.");
            case Kind.SnapRight: Keys.Tap("win+right", ct); Thread.Sleep(250); Keys.Tap("esc", ct); return Yes("تم.", "Done.");
            case Kind.ShowDesktop: Keys.Tap("win+d", ct); return Yes("تم.", "Done.");
            case Kind.NextWindow: { var all = Native.Windows().Where(x => !Native.IsIconic(x) && x != _window).ToList(); if (all.Count == 0) return Not("ما في نافذة تانية.", "There's no other window."); Native.Activate(all[0]); return Yes("تم.", "Done."); }
            case Kind.Type:
                if (Screen.InPassword()) return Not("هاي خانة كلمة سر، اكتبها إنت بإيدك.", "That's a password box, so please type it yourself.");
                Keys.Type(c.Arg, ct); return Yes("كتبتها.", "Typed it.");
            case Kind.Press: Keys.Tap(ForApp(c.Arg, Native.ProcessName(_window).ToLowerInvariant()), ct); return Yes("تم.", "Done.");
            case Kind.Click or Kind.DoubleClick or Kind.RightClick or Kind.Number: return Click(c, ct);
            case Kind.ShowNumbers:
                var spots = Screen.Clickable(_window, ct); if (spots.Count == 0) return Not("ما قدرت أقرأ أزرار هالنافذة. جرّب \"اظهر الشبكة\".", "I can't read this window's buttons. Try \"show grid\".");
                marks.Show(_window, spots); return Yes("احكي الرقم.", "Say a number.");
            case Kind.ShowGrid: marks.Grid(_window == IntPtr.Zero ? Native.GetForegroundWindow() : _window); return Yes("احكي رقم المربع، وبعدها \"اضغط\".", "Say a square's number, then \"click\".");
            case Kind.HideMarks: return Yes("تم.", "Done.");
            case Kind.ScrollDown or Kind.ScrollUp:
                var b = Native.Bounds(_window); Keys.MoveTo(b.Left + b.Width / 2, b.Top + b.Height * .6); Keys.Wheel((c.Kind == Kind.ScrollUp ? 1 : -1) * 5 * Math.Max(1, c.N), ct); return Yes("تم.", "Done.");
            case Kind.Draw:
                if (Native.ProcessName(_window).Equals("photoshop", StringComparison.OrdinalIgnoreCase)) Keys.Tap("b", ct);
                var r = Screen.Canvas(_window); double side = Math.Min(r.Width, r.Height), x = r.Left + (r.Width - side) / 2, y = r.Top + (r.Height - side) / 2;
                foreach (var s in Shapes.Strokes(c.Arg)) Keys.Stroke([.. s.Select(p => (x + p.X * side, y + p.Y * side))], ct);
                return Yes("رسمتها.", "Drew it.");
            case Kind.Search: Go(Sites.Search(c.Arg)); return Yes($"هاي نتائج \"{c.Arg}\".", $"Here are the results for \"{c.Arg}\".");
            case Kind.Site: Go(c.Arg); return Yes("فتحت الموقع.", "Opened the site.");
            case Kind.VolumeUp: Keys.Tap("volumeup", ct, 5); return Yes("تم.", "Done.");
            case Kind.VolumeDown: Keys.Tap("volumedown", ct, 5); return Yes("تم.", "Done.");
            case Kind.Mute: Keys.Tap("mute", ct); return Yes("تم.", "Done.");
            case Kind.PlayPause: Keys.Tap("playpause", ct); return Yes("تم.", "Done.");
            case Kind.NextTrack: Keys.Tap("next", ct); return Yes("تم.", "Done.");
            case Kind.PreviousTrack: Keys.Tap("previous", ct); return Yes("تم.", "Done.");
            case Kind.Screenshot: return Shot();
            case Kind.Time: { var n = DateTime.Now; var h = n.Hour % 12 == 0 ? 12 : n.Hour % 12; return Yes($"الساعة {h}:{n:mm} {(n.Hour < 12 ? "الصبح" : "المسا")}.", $"It's {h}:{n:mm} {(n.Hour < 12 ? "AM" : "PM")}."); }
            case Kind.Delete: Keys.Tap("delete", ct); return Yes("حذفته.", "Deleted.");
            case Kind.EmptyBin: Native.SHEmptyRecycleBin(IntPtr.Zero, null, 7); return Yes("فضّيت السلة.", "The recycle bin is empty.");
            case Kind.Lock: Native.LockWorkStation(); return Yes("قفلت الشاشة.", "Locked.");
            case Kind.Sleep: System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend, false, false); return Yes("تم.", "Done.");
            case Kind.SignOut: Power("/l"); return Yes("عم سجّل خروجك.", "Signing you out.");
            case Kind.Restart: Power("/r /t 10"); return Yes("بيعيد التشغيل بعد 10 ثواني. احكي \"وقف\" للإلغاء.", "Restarting in 10 seconds. Say \"stop\" to cancel.");
            case Kind.Shutdown: Power("/s /t 10"); return Yes("بيطفي بعد 10 ثواني. احكي \"وقف\" للإلغاء.", "Shutting down in 10 seconds. Say \"stop\" to cancel.");
            default: return Not("ما فهمت الطلب.", "I didn't get that.");
        }
    }

    static bool _counting;
    static void Power(string args) { _counting = args.Contains("/t"); Process.Start(new ProcessStartInfo("shutdown.exe", args) { CreateNoWindow = true, UseShellExecute = false })?.Dispose(); }
    public static void AbortPower() { if (!_counting) return; _counting = false; try { Process.Start(new ProcessStartInfo("shutdown.exe", "/a") { CreateNoWindow = true, UseShellExecute = false })?.Dispose(); } catch { } }
    static void Go(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();

    static string ForApp(string keys, string app) => keys switch
    {
        "send" => app is "outlook" or "olk" || Apps.Browsers.Contains(app) ? "ctrl+enter" : "enter",
        "f12" when app is not ("winword" or "excel" or "powerpnt") => "ctrl+shift+s",
        _ => keys
    };

    Outcome Click(Command c, CancellationToken ct)
    {
        if (c.Kind == Kind.Number && marks.IsGrid) return marks.Zoom(c.N) ? Yes("", "") : Not("الأرقام من 1 لـ 9.", "Pick 1 to 9.");
        if (_target is null)
            return c.N > 0 ? marks.Any ? Not($"ما في رقم {c.N}.", $"There's no number {c.N}.") : Not("احكي \"اظهر الأرقام\" أول.", "Say \"show numbers\" first.")
                : c.Arg.Length > 0 ? Not($"ما لقيت \"{c.Arg}\". جرّب \"اظهر الأرقام\".", $"I can't see \"{c.Arg}\". Try \"show numbers\".") : Not("وين؟ احكي \"اظهر الأرقام\" أو \"اظهر الشبكة\".", "Where? Say \"show numbers\" or \"show grid\".");
        var t = _target; marks.Clear(); Thread.Sleep(60);
        Keys.Click(t.Cx, t.Cy, ct, c.Kind == Kind.RightClick, c.Kind == Kind.DoubleClick ? 2 : 1); return Yes("ضغطت.", "Clicked.");
    }

    static Outcome Shot()
    {
        int l = Native.GetSystemMetrics(76), t = Native.GetSystemMetrics(77), w = Native.GetSystemMetrics(78), h = Native.GetSystemMetrics(79);
        using var bmp = new System.Drawing.Bitmap(w, h); using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(l, t, 0, 0, bmp.Size);
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ORDO"); Directory.CreateDirectory(dir);
        bmp.Save(Path.Combine(dir, $"{DateTime.Now:yyyy-MM-dd HH-mm-ss}.png")); return Yes("حفظت صورة الشاشة بمجلد الصور.", "Saved the screenshot in Pictures.");
    }
}
