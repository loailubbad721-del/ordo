using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Ordo.App;

/// The icon by the clock and its menu.
public sealed class Tray : IDisposable
{
    readonly NotifyIcon _icon = new(); readonly ContextMenuStrip _menu; readonly Settings S; readonly Assistant A; string _drawn = "";
    sealed class Dark : ProfessionalColorTable
    {
        static readonly Color K = Color.FromArgb(23, 23, 26), H = Color.FromArgb(50, 50, 56);
        public override Color ToolStripDropDownBackground => K; public override Color ImageMarginGradientBegin => K; public override Color ImageMarginGradientMiddle => K; public override Color ImageMarginGradientEnd => K; public override Color MenuBorder => H; public override Color MenuItemBorder => H;
        public override Color MenuItemSelected => H; public override Color MenuItemSelectedGradientBegin => H; public override Color MenuItemSelectedGradientEnd => H; public override Color SeparatorDark => H; public override Color SeparatorLight => H; public override Color CheckBackground => Color.White; public override Color CheckSelectedBackground => Color.White; public override Color CheckPressedBackground => Color.White; public override Color ButtonSelectedBorder => Color.White;
    }

    sealed class Ticks() : ToolStripProfessionalRenderer(new Dark())
    {
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle; using var p = new Pen(Color.White, 2); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.DrawLines(p, [new PointF(r.X + r.Width * .22f, r.Y + r.Height * .52f), new(r.X + r.Width * .42f, r.Y + r.Height * .72f), new(r.X + r.Width * .8f, r.Y + r.Height * .28f)]);
        }
    }

    public Tray(Settings s, Assistant a, Action open, Action quit)
    {
        S = s; A = a; string T(string ar, string en) => s.Arabic ? ar : en;
        _menu = new() { Renderer = new Ticks(), ForeColor = Color.White, RightToLeft = s.Arabic ? RightToLeft.Yes : RightToLeft.No, Font = new Font("Segoe UI", 10) };
        var state = new ToolStripMenuItem { Enabled = false, ForeColor = Color.Gray };
        ToolStripMenuItem Do(string ar, string en, Action go) { var i = new ToolStripMenuItem(T(ar, en)) { ForeColor = Color.White }; i.Click += (_, _) => go(); return i; }
        var listen = Do("احكي هلأ", "Listen now", a.Listen); var stop = Do("وقّف فورًا", "Stop now", () => a.StopAll()); var pause = Do("وقّف الاستماع", "Pause listening", () => a.Pause(!a.Paused));
        var mic = Do("اسمح بالمايكروفون", "Allow microphone", () => a.Allow(mic: !s.Mic)); var control = Do("اسمح بالتحكم بالكمبيوتر", "Allow computer control", () => a.Allow(control: !s.Control)); var revoke = Do("اسحب كل الأذونات", "Revoke all permissions", a.Revoke);
        var wake = Do("كلمة النداء", "Wake phrase", () => { s.WakeOn = !s.WakeOn; s.Save(); }); var auto = Do("يشتغل مع ويندوز", "Start with Windows", () => Settings.StartsWithWindows = !Settings.StartsWithWindows); var floating = Do("المايكروفون العائم", "Floating microphone", () => { s.Floating = !s.Floating; s.Save(); });
        _menu.Items.AddRange([state, new ToolStripSeparator(), listen, stop, pause, new ToolStripSeparator(), mic, control, revoke, new ToolStripSeparator(), wake, floating, auto, new ToolStripSeparator(), Do("افتح ORDO", "Open ORDO", open), Do("سكّر ORDO", "Quit ORDO", quit)]);
        _menu.Opening += (_, _) =>
        {
            state.Text = SettingsWindow.StateText(a, s); listen.Enabled = s.Mic && !a.Paused; pause.Text = a.Paused ? T("كمّل الاستماع", "Resume listening") : T("وقّف الاستماع", "Pause listening"); mic.Checked = s.Mic; control.Checked = s.Control; revoke.Enabled = s.Mic || s.Control;
            wake.Text = $"{T("كلمة النداء", "Wake phrase")}: {s.WakePhrase}"; wake.Checked = s.WakeOn; auto.Checked = Settings.StartsWithWindows; floating.Checked = s.Floating;
        };
        _icon.ContextMenuStrip = _menu; _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) open(); }; a.Changed += Draw; Draw(); _icon.Visible = true;
    }

    public void ShowMenu() => _menu.Show(Cursor.Position);
    public void Tell(string title, string text) => _icon.ShowBalloonTip(5000, title, text, ToolTipIcon.None);

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    void Draw()
    {
        var look = !S.Mic || A.Paused ? "off" : A.Controlling ? "control" : A.MicOpen ? "mic" : "idle"; var text = "ORDO: " + SettingsWindow.StateText(A, S); _icon.Text = text.Length > 63 ? text[..63] : text;
        if (look == _drawn) return; _drawn = look;
        using var b = new Bitmap(32, 32); using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; using var ink = new SolidBrush(Color.FromArgb(11, 11, 12)); g.FillEllipse(ink, 0, 0, 31.5f, 31.5f);
            using var ring = new Pen(look == "off" ? Color.FromArgb(120, 120, 126) : Color.White, 4.5f); g.DrawEllipse(ring, 5.5f, 5.5f, 20.5f, 20.5f);
            if (look == "mic") g.FillEllipse(Brushes.White, 10.5f, 10.5f, 10.5f, 10.5f); if (look == "control") g.FillRectangle(Brushes.White, 11, 11, 10, 10); if (look == "off") g.DrawLine(ring, 6, 26, 26, 6);
        }
        var h = b.GetHicon(); using var tmp = Icon.FromHandle(h); var old = _icon.Icon; _icon.Icon = (Icon)tmp.Clone(); old?.Dispose(); DestroyIcon(h);
    }

    public void Dispose() { _icon.Visible = false; _icon.Dispose(); _menu.Dispose(); }
}
