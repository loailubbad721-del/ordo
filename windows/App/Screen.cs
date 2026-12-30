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

    /// What is under a point, so a click there can be checked like any other.
    public static string NameAt(double x, double y)
    {
        try { var t = Task.Run(() => AutomationElement.FromPoint(new System.Windows.Point(x, y))?.Current.Name ?? ""); return t.Wait(1200) ? t.Result : ""; } catch { return ""; }
    }

    /// Where to draw: the largest blank white area of the window, or its middle when there isn't one.
    public static Box Canvas(IntPtr window)
    {
        const int Cell = 10; var b = Native.Bounds(window); double w = b.Width, h = b.Height; var middle = Box.At(b.Left + w * .28, b.Top + h * .36, w * .44, h * .46);
        try
        {
            using var bmp = new System.Drawing.Bitmap(b.Width, b.Height); using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(b.Left, b.Top, 0, 0, bmp.Size);
            int cols = b.Width / Cell, rows = b.Height / Cell; var high = new int[cols + 1]; long top = 0; var best = middle;
            for (var y = 0; y < rows; y++)
            {
                for (var x = 0; x < cols; x++) high[x] = Blank(bmp, x * Cell, y * Cell, Cell) ? high[x] + 1 : 0;
                var stack = new Stack<int>();
                for (var x = 0; x <= cols; x++)
                {
                    var now = x == cols ? 0 : high[x];
                    while (stack.Count > 0 && high[stack.Peek()] >= now)
                    {
                        var hh = high[stack.Pop()]; var left = stack.Count > 0 ? stack.Peek() + 1 : 0; var ww = x - left; var side = Math.Min(hh, ww); var score = (long)side * side * 4 + (long)hh * ww;
                        if (score > top) { top = score; best = Box.At(b.Left + left * Cell, b.Top + (y - hh + 1) * Cell, ww * Cell, hh * Cell); }
                    }
                    stack.Push(x);
                }
            }
            if (Math.Min(best.Width, best.Height) < 200) return middle;
            return Box.At(best.Left + best.Width * .1, best.Top + best.Height * .1, best.Width * .8, best.Height * .8);
        }
        catch (Exception e) { Settings.Log("canvas: " + e.Message); return middle; }
    }

    static bool Blank(System.Drawing.Bitmap m, int x, int y, int n)
    {
        for (var j = 1; j < n; j += 2) for (var i = 1; i < n; i += 2) { var c = m.GetPixel(x + i, y + j); if (c.R < 250 || c.G < 250 || c.B < 250) return false; }
        return true;
    }
}
