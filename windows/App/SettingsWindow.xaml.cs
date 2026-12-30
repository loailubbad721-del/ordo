using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Ordo.App;

/// Settings, the list of commands and what was done lately. Closing it leaves the assistant running.
public partial class SettingsWindow : Window
{
    readonly Settings S; readonly Assistant A; readonly Action<string> _setShortcut; bool _filling; readonly List<(CheckBox box, Func<bool> get)> _switches = [];
    public static readonly string[] Shortcuts = ["Ctrl+Alt+Space", "Ctrl+Shift+Space", "Ctrl+Alt+O", "Ctrl+Alt+M", "F9"];
    string T(string ar, string en) => S.Arabic ? ar : en;

    public SettingsWindow(Settings s, Assistant a, Cloud cloud, Action<string> setShortcut)
    {
        InitializeComponent(); SourceInitialized += (_, _) => Native.DarkTitle(new System.Windows.Interop.WindowInteropHelper(this).Handle); S = s; A = a; _setShortcut = setShortcut; FlowDirection = s.Arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        PermTitle.Text = T("الأذونات", "Permissions"); WaysTitle.Text = T("طريقة الاستخدام", "How you use it"); SayTitle.Text = T("شو بتقدر تحكي", "What you can say"); RecentTitle.Text = T("آخر الأوامر", "Recent commands");
        ListenButton.Click += (_, _) => { WindowState = WindowState.Minimized; A.Listen(); };

        Switch(Perms, T("المايكروفون", "Microphone"), T("مسكّر لحد ما تسمح. بدون الوضع الذكي، صوتك بيضل على جهازك.", "Without smart mode, your speech stays on this computer."), () => S.Mic, v => A.Allow(mic: v));
        Switch(Perms, T("التحكم بالكمبيوتر", "Computer control"), T("يستخدم الماوس والكيبورد ويفتح البرامج لما تطلب.", "Uses the mouse and keyboard and opens programs when you ask."), () => S.Control, v => A.Allow(control: v));

        SmartTitle.Text = T("الوضع الذكي", "Smart mode");
        var note = new TextBlock { Foreground = (Brush)FindResource("Grey"), FontSize = 12.5, Margin = new(0, 12, 0, 10), Text = T("بيفهم الكلام العادي وبينفّذ طلبات من كذا خطوة، عن طريق Gemini من جوجل. اللي بتحكيه وهو عم يسمع، وأسماء النوافذ والأزرار اللي قدامك، بينبعتوا لجوجل، وبالخطة المجانية ممكن تستخدمهم لتحسين خدماتها.", "Understands everyday speech and carries out requests with several steps, using Google's Gemini. What is said while it listens and the names of windows and buttons in front of you are sent to Google, which may use them to improve its services on the free plan.") };
        Smarts.Children.Add(note);
        var key = new PasswordBox { Width = 230, Padding = new(10, 7, 10, 7), Background = new SolidColorBrush(Color.FromRgb(38, 38, 42)), Foreground = Brushes.White, CaretBrush = Brushes.White, BorderThickness = new(0), FlowDirection = FlowDirection.LeftToRight };
        var use = new Button { Content = T("تشغيل", "Turn on"), Style = (Style)FindResource("White"), Margin = new(8, 0, 0, 0), Padding = new(14, 7, 14, 7) }; var pair = new StackPanel { Orientation = Orientation.Horizontal }; pair.Children.Add(key); pair.Children.Add(use);
        Row(Smarts, T("المفتاح", "Key"), pair); System.Windows.Automation.AutomationProperties.SetName(key, T("مفتاح الوضع الذكي", "Smart mode key"));
        var get = new Button { Content = T("خد مفتاح مجاني من جوجل", "Get a free key from Google"), HorizontalAlignment = HorizontalAlignment.Left, Padding = new(14, 7, 14, 7), Margin = new(0, 0, 0, 10) }; var wanted = false; get.Click += (_, _) => { wanted = true; System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://aistudio.google.com/apikey") { UseShellExecute = true })?.Dispose(); }; Smarts.Children.Add(get);
        var state = new TextBlock { Margin = new(0, 0, 0, 10), Visibility = Visibility.Collapsed }; Smarts.Children.Add(state); void Tell(string t) { state.Text = t; state.Visibility = Visibility.Visible; }
        Activated += (_, _) =>                                                            // back from Google with a copied key: put it in the box
        {
            if (!wanted || key.Password.Length > 0) return; string c; try { c = Clipboard.GetText().Trim(); } catch (System.Runtime.InteropServices.ExternalException) { return; }
            if (System.Text.RegularExpressions.Regex.IsMatch(c, @"^(AIza[\w-]{30,50}|AQ\.[\w.-]{20,200})$")) { wanted = false; key.Password = c; Tell(T("لقيت المفتاح اللي نسخته. اضغط تشغيل.", "Found the key you copied. Press Turn on.")); }
        };
        use.Click += async (_, _) =>
        {
            var k = key.Password.Trim(); if (k.Length < 10) { Tell(T("الصق المفتاح هون أول.", "Paste the key here first.")); return; }
            use.IsEnabled = false; Tell(T("عم بتأكد من المفتاح", "Checking the key")); var wrong = await cloud.Test(k); use.IsEnabled = true; if (wrong is not null) { Tell(wrong.In(S.Arabic)); return; }
            S.SmartKey = Cloud.Lock(k); S.Smart = true; S.Save(); key.Clear(); Tell(T("الوضع الذكي شغّال. احكي معه عادي.", "Smart mode is on. Talk to it normally."));
        };
        Switch(Smarts, T("استخدم الوضع الذكي", "Use smart mode"), null, () => S.Smart && S.SmartKey.Length > 0, v => { if (v && S.SmartKey.Length == 0) { Tell(T("الصق المفتاح أول.", "Paste the key first.")); Fill(); return; } S.Smart = v; S.Save(); });
        Switch(Smarts, T("خليه يشوف الشاشة", "Let it see the screen"), T("بينبعت لجوجل صورة للشاشة مع كل أمر. هيك بيقدر يضغط على أي إشي ويتأكد من شغله.", "A picture of the screen goes to Google with each command. That lets it click anything and check its work."), () => S.SeeScreen, v => { S.SeeScreen = v; S.Save(); });

        Switch(Ways, T("يشتغل مع ويندوز", "Start with Windows"), T("بيضل جاهز جنب الساعة بدون ما تفتح هالشاشة.", "Stays ready by the clock without opening this window."), () => Settings.StartsWithWindows, v => Settings.StartsWithWindows = v);
        Pick(Ways, T("اختصار الكيبورد", "Keyboard shortcut"), Shortcuts, Shortcuts, () => S.Shortcut, v => _setShortcut(v));
        Switch(Ways, T("كلمة النداء", "Wake phrase"), T("المايكروفون بيضل مفتوح ليسمعها.", "The microphone stays open to hear it."), () => S.WakeOn, v => { S.WakeOn = v; S.Save(); });
        var phrase = new TextBox { Text = S.WakePhrase, MaxLength = 30, Width = 180, Padding = new(10, 7, 10, 7), Background = new SolidColorBrush(Color.FromRgb(38, 38, 42)), Foreground = Brushes.White, CaretBrush = Brushes.White, BorderThickness = new(0) };
        void Keep() { var v = phrase.Text.Trim(); if (Words.Fold(v).Length < 4) phrase.Text = S.WakePhrase; else if (v != S.WakePhrase) { S.WakePhrase = v; S.Save(); } }
        phrase.LostKeyboardFocus += (_, _) => Keep(); phrase.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Keep(); };
        Row(Ways, T("الكلمة", "The phrase"), phrase);
        Switch(Ways, T("المايكروفون العائم", "Floating microphone"), null, () => S.Floating, v => { S.Floating = v; S.Save(); });
        Switch(Ways, T("يرد بالصوت", "Spoken answers"), null, () => S.Speak, v => { S.Speak = v; S.Save(); });
        Switch(Ways, T("يكمّل يسمع بعد كل أمر", "Keep listening after each command"), null, () => S.KeepListening, v => { S.KeepListening = v; S.Save(); });
        Pick(Ways, T("لغة كلامك", "Language you speak"), ["auto", "ar", "en"], [T("عربي وإنجليزي", "Arabic and English"), "العربية", "English"], () => S.Speech, v => { S.Speech = v; S.Save(); });

        foreach (var (what, how) in S.Arabic ? ArabicExamples : EnglishExamples)
        {
            var g = new Grid { Margin = new(0, 5, 0, 5) }; g.ColumnDefinitions.Add(new() { Width = new(130) }); g.ColumnDefinitions.Add(new());
            g.Children.Add(new TextBlock { Text = what, Foreground = (Brush)FindResource("Grey") }); var h = new TextBlock { Text = how }; Grid.SetColumn(h, 1); g.Children.Add(h); Examples.Children.Add(g);
        }
        A.Changed += Fill; Fill(); Closing += (_, e) => { if (!((Program)Application.Current).Quitting) { e.Cancel = true; Hide(); Hidden?.Invoke(); } };
    }
    public event Action? Hidden;
    public void ToExamples() => SayCard.BringIntoView();

    static readonly (string, string)[] EnglishExamples =
    [
        ("Programs", "\"Open Word\", \"close Paint\", \"switch to Chrome\""), ("Writing", "\"Type good morning\", \"new line\", \"make it bold\", \"save\""), ("Anything on screen", "\"Click File\", or \"show numbers\" then \"12\""), ("Any point", "\"Show grid\", \"5\", \"3\", \"click\""),
        ("Browser", "\"Search for coffee\", \"open YouTube\", \"new tab\", \"scroll down\""), ("Drawing", "\"Open Paint, then draw a circle\""), ("Photoshop", "\"New layer\", \"brush\", \"undo\", \"press control shift s\""), ("Windows", "\"Minimize\", \"snap left\", \"show desktop\", \"take a screenshot\""), ("Stop", "\"Stop\", the Esc key, a mouse click, or the button on the floating microphone")
    ];
    static readonly (string, string)[] ArabicExamples =
    [
        ("البرامج", "\"افتح وورد\"، \"سكر الرسام\"، \"روح على كروم\""), ("الكتابة", "\"اكتب صباح الخير\"، \"سطر جديد\"، \"غامق\"، \"احفظ\""), ("أي إشي على الشاشة", "\"اضغط على ملف\"، أو \"اظهر الأرقام\" وبعدها \"12\""), ("أي نقطة", "\"اظهر الشبكة\"، \"5\"، \"3\"، \"اضغط\""),
        ("المتصفح", "\"ابحث عن قهوة\"، \"افتح يوتيوب\"، \"تبويب جديد\"، \"انزل لتحت\""), ("الرسم", "\"افتح الرسام وارسم دائرة\""), ("فوتوشوب", "\"طبقة جديدة\"، \"فرشاة\"، \"تراجع\""), ("النوافذ", "\"صغر\"، \"حطها يسار\"، \"سطح المكتب\"، \"صور الشاشة\""), ("الإيقاف", "\"وقف\"، أو زر Esc، أو كبسة ماوس، أو الزر على المايكروفون العائم")
    ];

    static void Rule(Panel p) { if (p.Children.Count > 0) p.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.FromRgb(44, 44, 49)) }); }
    void Switch(Panel p, string title, string? note, Func<bool> get, Action<bool> set)
    {
        Rule(p); var text = new StackPanel(); text.Children.Add(new TextBlock { Text = title }); if (note is not null) text.Children.Add(new TextBlock { Text = note, FontSize = 12.5, Foreground = (Brush)FindResource("Grey"), Margin = new(0, 2, 0, 0) });
        var c = new CheckBox { Content = text, IsChecked = get() }; System.Windows.Automation.AutomationProperties.SetName(c, title);
        c.Checked += (_, _) => { if (!_filling) set(true); }; c.Unchecked += (_, _) => { if (!_filling) set(false); }; _switches.Add((c, get)); p.Children.Add(c);
    }
    void Row(Panel p, string title, FrameworkElement control)
    {
        Rule(p); var g = new Grid { MinHeight = 52 }; g.ColumnDefinitions.Add(new()); g.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); g.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center });
        control.VerticalAlignment = VerticalAlignment.Center; System.Windows.Automation.AutomationProperties.SetName(control, title); Grid.SetColumn(control, 1); g.Children.Add(control); p.Children.Add(g);
    }
    void Pick(Panel p, string title, string[] values, string[] names, Func<string> get, Action<string> set)
    {
        var row = new Button { Padding = new(14, 7, 14, 7), FlowDirection = values == names ? FlowDirection.LeftToRight : FlowDirection }; void Name() => row.Content = names[Math.Max(0, Array.IndexOf(values, get()))]; Name();
        row.Click += (_, _) =>
        {
            var m = new ContextMenu { PlacementTarget = row, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            for (var i = 0; i < values.Length; i++) { var v = values[i]; var it = new MenuItem { Header = names[i], IsChecked = v == get() }; it.Click += (_, _) => { set(v); Name(); }; m.Items.Add(it); }
            m.IsOpen = true;
        };
        A.Changed += Name; Row(p, title, row);
    }

    void Fill()
    {
        _filling = true; foreach (var (b, g) in _switches) b.IsChecked = g(); _filling = false;
        Status.Text = StateText(A, S); ListenButton.Content = T("احكي هلأ", "Listen now"); ListenButton.IsEnabled = S.Mic && !A.Paused; ListenButton.Opacity = ListenButton.IsEnabled ? 1 : .4;
        RecentBox.Visibility = A.Recent.Count > 0 ? Visibility.Visible : Visibility.Collapsed; RecentList.Children.Clear();
        foreach (var (at, heard, did) in A.Recent.Take(8)) RecentList.Children.Add(new TextBlock { Margin = new(0, 3, 0, 3), Inlines = { new System.Windows.Documents.Run($"{at:HH:mm}  ") { Foreground = (Brush)FindResource("Grey") }, new System.Windows.Documents.Run(heard), new System.Windows.Documents.Run("  " + did) { Foreground = (Brush)FindResource("Grey") } } });
    }

    public static string StateText(Assistant a, Settings s)
    {
        var t = !s.Mic ? new Say("المايكروفون مسكّر", "Microphone is off") : a.State switch
        {
            State.Paused => new("الاستماع موقّف", "Listening is paused"), State.Waiting => new($"بستنى \"{s.WakePhrase}\"", $"Waiting for \"{s.WakePhrase}\""), State.Listening => new("عم بسمعك", "Listening"),
            State.Thinking => new("لحظة", "One moment"), State.Working => new("عم بشتغل", "Working"), State.Asking => new("بستنى جوابك", "Waiting for your answer"), _ => new Say($"جاهز، اضغط {s.Shortcut}", $"Ready. Press {s.Shortcut}")
        };
        return t.In(s.Arabic);
    }
}
