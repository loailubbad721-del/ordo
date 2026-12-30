using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Ordo.App;

/// A see-through window over one monitor that never takes focus or clicks.
public class Glass : Window
{
    protected readonly Canvas Board = new(); protected Box Area; double _scale = 1;
    public Glass()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Focusable = false; IsHitTestVisible = false; Content = Board; ResizeMode = ResizeMode.NoResize;
        FlowDirection = FlowDirection.LeftToRight;
        SourceInitialized += (_, _) => { var h = new WindowInteropHelper(this).Handle; Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x08000000 | 0x80 | 0x20 | 0x80000); };
    }
    protected void Cover(Box area)
    {
        Area = area; Show(); var h = new WindowInteropHelper(this).Handle; Native.SetWindowPos(h, -1, area.Left, area.Top, area.Width, area.Height, 0x0010); Native.SetWindowPos(h, -1, area.Left, area.Top, area.Width, area.Height, 0x0010);
        _scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
    }
    protected double Px(double v) => v / _scale;
    protected void Put(UIElement e, double x, double y) { Canvas.SetLeft(e, Px(x - Area.Left)); Canvas.SetTop(e, Px(y - Area.Top)); Board.Children.Add(e); }
}

/// The pale frame around the screen while ORDO is moving the mouse or typing.
public sealed class ControlFrame : Glass
{
    public ControlFrame() { Title = "ORDO control frame"; Content = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(11, 11, 12)), BorderThickness = new(2), Child = new Border { BorderBrush = Brushes.White, BorderThickness = new(4), Child = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(11, 11, 12)), BorderThickness = new(1) } } }; }
    public void On(IntPtr window) => Cover(Native.Monitor(window).full);
}

/// Numbers on everything clickable, or a 3×3 grid that zooms, so any point on screen can be reached by voice.
public sealed class Marks : Glass
{
    List<Spot> _spots = []; Box _cell; public bool IsGrid { get; private set; }
    public bool Any => _spots.Count > 0;
    public Spot? Aim => IsGrid ? new("", _cell.Left, _cell.Top, _cell.Width, _cell.Height) : null;
    public Spot? At(int n) => IsGrid ? null : n >= 1 && n <= _spots.Count ? _spots[n - 1] : null;
    public Marks() => Title = "ORDO numbers";

    static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(11, 11, 12)), Grey = new SolidColorBrush(Color.FromRgb(196, 196, 200));
    static Border Badge(int n, double size) => new() { Background = Ink, BorderBrush = Brushes.White, BorderThickness = new(1.5), CornerRadius = new(size * .5), Padding = new(size * .42, 0, size * .42, 1), Child = new TextBlock { Text = n.ToString(), Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = size } };

    public void Show(IntPtr window, List<Spot> spots) => Dispatcher.Invoke(() =>
    {
        IsGrid = false; _spots = spots; Board.Children.Clear(); Cover(Native.Monitor(window).full);
        for (var i = 0; i < spots.Count; i++) Put(Badge(i + 1, 12), spots[i].X, Math.Max(Area.Top, spots[i].Y - 4));
    });

    public void Grid(IntPtr window) => Dispatcher.Invoke(() => { IsGrid = true; _spots = []; Cover(Native.Monitor(window).full); _cell = Area; DrawGrid(); });

    public bool Zoom(int n)
    {
        if (n is < 1 or > 9) return false;
        Dispatcher.Invoke(() =>
        {
            double w = _cell.Width / 3.0, h = _cell.Height / 3.0;
            if (w >= 9 && h >= 9) _cell = Box.At(_cell.Left + (n - 1) % 3 * w, _cell.Top + (n - 1) / 3 * h, w, h);
            DrawGrid();
        });
        return true;
    }

    void DrawGrid()
    {
        Board.Children.Clear(); double w = _cell.Width / 3.0, h = _cell.Height / 3.0;
        for (var i = 0; i < 9; i++)
        {
            double x = _cell.Left + i % 3 * w, y = _cell.Top + i / 3 * h;
            Put(new Border { Width = Px(w), Height = Px(h), BorderBrush = Ink, BorderThickness = new(1.5), Child = new Border { BorderBrush = Grey, BorderThickness = new(1.5) } }, x, y);
            var size = Math.Clamp(h / 5, 8, 34); var t = Badge(i + 1, size); if (h > 40) Put(t, x + w / 2 - size, y + h / 2 - size * .8);
        }
        var dot = new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, Fill = Brushes.White, Stroke = Ink, StrokeThickness = 2 }; Put(dot, _cell.Left + _cell.Width / 2.0 - 4, _cell.Top + _cell.Height / 2.0 - 4);
    }

    public void Clear() => Dispatcher.Invoke(() => { if (!Any && !IsGrid) return; _spots = []; IsGrid = false; Board.Children.Clear(); Hide(); });
}
