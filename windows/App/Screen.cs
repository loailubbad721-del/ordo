using System.Windows.Automation;

namespace Ordo.App;

public sealed record Spot(string Name, double X, double Y, double W, double H)
{
    public double Cx => X + W / 2;
    public double Cy => Y + H / 2;
}

/// Reads what can be clicked in the front window through Windows' accessibility tree.
public static class Screen
{
    static readonly ControlType[] Types =
    [
        ControlType.Button, ControlType.SplitButton, ControlType.Hyperlink, ControlType.MenuItem, ControlType.TabItem, ControlType.ListItem, ControlType.CheckBox, ControlType.RadioButton,
        ControlType.ComboBox, ControlType.Edit, ControlType.TreeItem, ControlType.DataItem, ControlType.Document, ControlType.HeaderItem, ControlType.Slider, ControlType.Image
    ];

    public static List<Spot> Clickable(IntPtr window, CancellationToken ct)
    {
        var list = new List<Spot>(); if (window == IntPtr.Zero) return list;
        var job = Task.Run(() =>
        {
            var found = new List<Spot>(); var box = Native.Bounds(window); var r = new CacheRequest { AutomationElementMode = AutomationElementMode.None };
            foreach (var p in (AutomationProperty[])[AutomationElement.NameProperty, AutomationElement.BoundingRectangleProperty, AutomationElement.ControlTypeProperty, AutomationElement.IsOffscreenProperty, AutomationElement.IsEnabledProperty, AutomationElement.HelpTextProperty]) r.Add(p);
            var want = new AndCondition(new OrCondition([.. Types.Select(t => new PropertyCondition(AutomationElement.ControlTypeProperty, t))]), new PropertyCondition(AutomationElement.IsOffscreenProperty, false), new PropertyCondition(AutomationElement.IsEnabledProperty, true));
            var root = AutomationElement.FromHandle(window);                              // before the cache is active: it needs a live handle
            using (r.Activate())
                foreach (AutomationElement e in root.FindAll(TreeScope.Descendants, want))
                {
                    var b = e.Cached.BoundingRectangle; if (b.IsEmpty || b.Width < 5 || b.Height < 5) continue;
                    if (e.Cached.ControlType == ControlType.Image && e.Cached.Name.Length == 0) continue;
                    var s = new Spot(e.Cached.Name.Length > 0 ? e.Cached.Name : e.Cached.HelpText, b.X, b.Y, b.Width, b.Height);
                    if (s.Cx < box.Left || s.Cx > box.Right || s.Cy < box.Top || s.Cy > box.Bottom) continue;
                    if (!found.Any(o => Math.Abs(o.Cx - s.Cx) < 6 && Math.Abs(o.Cy - s.Cy) < 6)) found.Add(s);
                }
            return found;
        }, ct);
        try { if (job.Wait(6000, ct)) list = job.Result; } catch (AggregateException e) { Settings.Log("screen: " + e.InnerException?.Message); }
        return [.. list.OrderBy(s => Math.Round(s.Y / 24)).ThenBy(s => s.X).Take(300)];
    }

    public static Spot? Find(string spoken, IntPtr window, CancellationToken ct) =>
        Clickable(window, ct).Select(s => (s, m: Words.Match(spoken, s.Name))).Where(x => x.m >= .6).OrderByDescending(x => x.m).ThenBy(x => x.s.Name.Length).Select(x => x.s).FirstOrDefault();

    /// True when the cursor is in a password box, where nothing should be typed by voice.
    public static bool InPassword()
    {
        try { return Task.Run(() => AutomationElement.FocusedElement?.Current.IsPassword == true) is var t && t.Wait(1200) && t.Result; } catch { return false; }
    }

    /// The name of the button Enter or Space would press, if one has focus.
    public static string FocusedButton()
    {
        try { var t = Task.Run(() => AutomationElement.FocusedElement is { } e && e.Current.ControlType is var k && (k == ControlType.Button || k == ControlType.Hyperlink || k == ControlType.MenuItem) ? e.Current.Name : ""); return t.Wait(1200) ? t.Result : ""; } catch { return ""; }
    }

    /// The middle of the window, clear of the toolbars at the top and sides.
    public static Box Canvas(IntPtr window)
    {
        var b = Native.Bounds(window); double w = b.Width, h = b.Height;
        return Box.At(b.Left + w * .28, b.Top + h * .36, w * .44, h * .46);
    }
}
