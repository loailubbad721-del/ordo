using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Ordo.App;

/// The floating microphone: a black pill over every window that never takes the keyboard away from what you're doing.
public sealed class Overlay : Window
{
    static SolidColorBrush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
    static readonly Brush Ink = B(11, 11, 12), Grey = B(196, 196, 200), Dim = B(110, 110, 117), Edge = B(70, 70, 76);
    readonly Settings S; readonly Assistant A; readonly Ellipse _ring, _pulse; readonly Path _micGlyph; readonly Rectangle _square; readonly TextBlock _text; readonly StackPanel _signs; readonly Grid _micSign, _controlSign; readonly Button _mic, _yes, _no; readonly DispatcherTimer _beat;
    bool _drag;
    public event Action? Menu;

    static Button Pill(string name, object content, Brush back, Brush fore) => new()
    {
        Content = content, Background = back, Foreground = fore, Focusable = false, Padding = new(14, 7, 14, 7), Margin = new(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 13.5
    };

    const string MicShape = "M8,1 A3,3 0 0 1 11,4 V8.5 A3,3 0 0 1 5,8.5 V4 A3,3 0 0 1 8,1 Z M2.8,7.6 H4.1 V8.5 A3.9,3.9 0 0 0 11.9,8.5 V7.6 H13.2 V8.5 A5.2,5.2 0 0 1 8.65,13.6 V15.4 H7.35 V13.6 A5.2,5.2 0 0 1 2.8,8.5 Z";
    const string PointerShape = "M3,1 L13,9.2 L8.7,9.6 L11.1,14.3 L9.2,15.2 L6.9,10.5 L3.7,13.2 Z";

    static Grid Sign(string shape)
    {
        var g = new Grid { Width = 20, Height = 20, Margin = new(3, 0, 3, 0) }; g.Children.Add(new Path { Data = Geometry.Parse(shape), Width = 16, Height = 16 });
        g.Children.Add(new Line { X1 = 3, Y1 = 17, X2 = 17, Y2 = 3, Stroke = Dim, StrokeThickness = 1.6 }); return g;
    }
    static void Light(Grid g, bool allowed, bool active, string name)
    {
        ((Path)g.Children[0]).Fill = active ? Brushes.White : Dim; ((Line)g.Children[1]).Visibility = allowed ? Visibility.Collapsed : Visibility.Visible; g.Background = active ? Edge : Brushes.Transparent; g.ToolTip = name; AutomationProperties.SetName(g, name);
    }

    public Overlay(Settings s, Assistant a)
    {
        S = s; A = a; Title = "ORDO microphone"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Focusable = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; FontFamily = new("Segoe UI"); UseLayoutRounding = true;
        _pulse = new() { Width = 46, Height = 46, Fill = Edge, Opacity = 0, RenderTransformOrigin = new(.5, .5) }; _ring = new() { Width = 42, Height = 42, StrokeThickness = 4, Stroke = Grey, Fill = Ink };
        _micGlyph = new() { Data = Geometry.Parse(MicShape), Fill = Brushes.White, Width = 16, Height = 16 }; _square = new() { Width = 13, Height = 13, RadiusX = 2, RadiusY = 2, Fill = Brushes.White };
        var face = new Grid { Width = 50, Height = 50, Background = Brushes.Transparent }; foreach (var e in (UIElement[])[_pulse, _ring, _micGlyph, _square]) face.Children.Add(e);
        _mic = Pill("", face, Brushes.Transparent, Brushes.White); _mic.Padding = new(0); _mic.Margin = new(0); _mic.Click += (_, _) => { if (A.State is State.Working or State.Asking or State.Listening or State.Thinking) A.StopAll(); else A.Listen(); };
        _text = new() { FontSize = 14.5, FontWeight = FontWeights.SemiBold, MaxWidth = 330, Margin = new(10, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 42 };
        _yes = Pill("yes", "", Brushes.White, Ink); _no = Pill("no", "", Edge, Brushes.White); _yes.Click += (_, _) => A.Answer(true); _no.Click += (_, _) => A.Answer(false);
        _micSign = Sign(MicShape); _controlSign = Sign(PointerShape); _signs = new() { Orientation = Orientation.Horizontal, Margin = new(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }; _signs.Children.Add(_micSign); _signs.Children.Add(_controlSign);
        var row = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var e in (UIElement[])[_mic, _text, _yes, _no, _signs]) row.Children.Add(e);
        Content = new Border { Background = Ink, BorderBrush = Edge, BorderThickness = new(1), CornerRadius = new(31), Padding = new(5, 5, 8, 5), Margin = new(12), Child = row, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = .45 } };
        MouseLeftButtonDown += (_, _) => { _drag = true; try { DragMove(); } catch (InvalidOperationException) { } _drag = false; S.X = Left + ActualWidth / 2; S.Y = Top; S.Save(); };
        MouseRightButtonUp += (_, _) => Menu?.Invoke();
        SourceInitialized += (_, _) => { var h = new WindowInteropHelper(this).Handle; Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x08000000 | 0x80); };
        SizeChanged += (_, _) => Place();
        _beat = new() { Interval = TimeSpan.FromMilliseconds(60) }; _beat.Tick += (_, _) => { var v = Math.Clamp(A.Level * 9, 0, 1); _pulse.Opacity = .4 + v * .6; _pulse.RenderTransform = new ScaleTransform(1 + v * .14, 1 + v * .14); };
        A.Changed += Draw; Draw();
    }

    void Place()
    {
        if (_drag) return; var w = SystemParameters.WorkArea; double cx = S.X ?? w.Left + w.Width / 2, y = S.Y ?? w.Bottom - ActualHeight - 6;
        double l = SystemParameters.VirtualScreenLeft, t = SystemParameters.VirtualScreenTop; Left = Math.Clamp(cx - ActualWidth / 2, l, Math.Max(l, l + SystemParameters.VirtualScreenWidth - ActualWidth)); Top = Math.Clamp(y, t, Math.Max(t, t + SystemParameters.VirtualScreenHeight - ActualHeight));
    }

    long _shownUntil; DispatcherTimer? _later;
    void Draw()
    {
        var st = A.State; var active = st is State.Listening or State.Thinking or State.Working or State.Asking; var ar = A.Arabic; string T(string a, string e) => S.Arabic ? a : e;
        var line = A.Line.In(ar); if (active) _shownUntil = Environment.TickCount64 + 4000; else if (line.Length > 0 && line != _last) _shownUntil = Environment.TickCount64 + 4500; _last = line;
        var talk = line.Length > 0 && (active || Environment.TickCount64 < _shownUntil);
        _text.Text = line; _text.Visibility = talk ? Visibility.Visible : Visibility.Collapsed; _text.FlowDirection = Words.IsArabic(line) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; _text.Foreground = st == State.Thinking ? Grey : Brushes.White;
        var stop = st is State.Working or State.Asking or State.Thinking; _square.Visibility = stop ? Visibility.Visible : Visibility.Collapsed; _micGlyph.Visibility = stop ? Visibility.Collapsed : Visibility.Visible; _micGlyph.Fill = S.Mic && !A.Paused ? Brushes.White : Dim;
        _ring.Stroke = active ? Brushes.White : S.Mic && !A.Paused ? Grey : Edge; if (st == State.Listening) _beat.Start(); else { _beat.Stop(); _pulse.Opacity = 0; }
        AutomationProperties.SetName(_mic, stop || st == State.Listening ? T("وقّف", "Stop") : T("احكي", "Listen")); _mic.ToolTip = stop ? T("وقّف (Esc)", "Stop (Esc)") : $"{T("احكي", "Listen")} ({S.Shortcut})";
        _yes.Content = ar ? "نعم" : "Yes"; _no.Content = ar ? "لا" : "No"; _yes.Visibility = _no.Visibility = st == State.Asking ? Visibility.Visible : Visibility.Collapsed;
        Light(_micSign, S.Mic && !A.Paused, A.MicOpen, !S.Mic ? T("المايكروفون مسكّر", "Microphone off") : A.Paused ? T("الاستماع موقّف", "Listening paused") : A.MicOpen ? T("المايكروفون مفتوح", "Microphone on") : T("المايكروفون مسموح ومش مفتوح", "Microphone allowed, not in use"));
        Light(_controlSign, S.Control, A.Controlling, !S.Control ? T("التحكم مسكّر", "Control off") : A.Controlling ? T("عم بتحكم بالكمبيوتر", "Controlling the computer") : T("التحكم مسموح ومش مستخدم", "Control allowed, not in use"));
        if (S.Floating || active || talk) { if (!IsVisible) Show(); } else if (IsVisible) Hide();
        if (!active && talk) { _later?.Stop(); _later = new() { Interval = TimeSpan.FromMilliseconds(Math.Max(100, _shownUntil - Environment.TickCount64 + 60)) }; _later.Tick += (o, _) => { ((DispatcherTimer)o!).Stop(); Draw(); }; _later.Start(); }
    }
    string _last = "";
}
