using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Windows;

namespace Ordo.App;

public sealed class Program : Application
{
    public bool Quitting { get; private set; }
    Settings _s = null!; Cloud _cloud = null!; Assistant _a = null!; Tray _tray = null!; Hotkeys _keys = null!; Overlay _overlay = null!; ControlFrame _frame = null!; TakeOver _grab = null!; SettingsWindow? _main; Voice _voice = null!; Apps _apps = null!; bool _hotkeyOk;
    static string Pipe => "ORDO-" + Environment.UserName;

    [STAThread]
    public static int Main(string[] args)
    {
        string? Value(string n) { var i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        using var one = new Mutex(true, @"Local\ORDO-assistant", out var first);
        if (!first) { var c = ((string[])["listen", "stop", "pause", "resume", "revoke", "quit", "background"]).FirstOrDefault(x => args.Contains("--" + x)) ?? "show"; if (c != "background") Send(c); return 0; }
        if (args.Any(x => x is "--quit" or "--stop" or "--pause" or "--revoke")) return 0;
        System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
        var app = new Program { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) => { Settings.Log(e.Exception.ToString()); e.Handled = true; };
        app.Resources.MergedDictionaries.Add(new() { Source = new("pack://application:,,,/ORDO;component/Theme.xaml") });
        app.Startup += (_, _) => app.Begin(args.Contains("--background"), Value("--data"), Value("--test-mic"), Value("--test-mind"));
        return app.Run();
    }

    static void Send(string c)
    {
        try { using var p = new NamedPipeClientStream(".", Pipe, PipeDirection.InOut); p.Connect(3000); using var w = new StreamWriter(p, leaveOpen: true) { AutoFlush = true }; w.WriteLine(c); using var r = new StreamReader(p, leaveOpen: true); r.ReadLine(); } catch (Exception e) when (e is IOException or TimeoutException) { }
    }

    void Begin(bool background, string? data, string? testMic, string? testMind)
    {
        _s = Settings.Load(data); _apps = new(); Task.Run(_apps.Refresh); _voice = new(); var marks = new Marks(); _frame = new();
        var ears = new Ears(Path.Combine(AppContext.BaseDirectory, "models")); _a = new(_s, testMic is null ? new WaveMic() : new PipeMic(testMic), ears, _voice, new Hands(_apps, marks), marks, _cloud = new(_s, testMind));
        _grab = new(); _grab.Clicked += () => { if (_a.Controlling) _a.StopAll(); };
        _keys = new(); _keys.Listen += _a.Listen; _keys.Stop += () => _a.StopAll(); Keys.OwnEscape = on => Dispatcher.Invoke(() => _keys.Escape(!on && Busy));
        _tray = new(_s, _a, Open, Quit); _overlay = new(_s, _a); _overlay.Menu += _tray.ShowMenu;
        _a.Changed += () => { _keys.Escape(Busy); _grab.On(_a.Controlling); if (_a.Controlling) { if (!_frame.IsVisible) _frame.On(Native.GetForegroundWindow()); } else if (_frame.IsVisible) _frame.Hide(); };
        _a.ShowHelp += () => { Open(); _main!.ToExamples(); };
        var hinted = false; _a.Limited += () => { if (hinted || _s.SmartKey.Length > 0) return; hinted = true; _tray.Tell("ORDO", _s.Arabic ? "الوضع العادي بيعرف أوامر محدودة. شغّل الوضع الذكي من شاشة ORDO عشان يفهم كلامك العادي." : "The basic mode knows a fixed set of commands. Turn on smart mode in the ORDO window to talk normally."); };
        _hotkeyOk = _keys.Set(_s.Shortcut);
        if (!_hotkeyOk) foreach (var k in SettingsWindow.Shortcuts) if (_keys.Set(k)) { _hotkeyOk = true; _s.Shortcut = k; _s.Save(); _tray.Tell("ORDO", _s.Arabic ? $"الاختصار صار {k} لأن القديم مستخدم ببرنامج تاني." : $"The shortcut is now {k}, because another program uses the old one."); break; }
        Task.Run(Serve); _a.Start(); if (!background) Open();
    }
    bool Busy => _a.State is State.Working or State.Asking or State.Thinking;

    void Shortcut(string k)
    {
        if (_keys.Set(k)) { _s.Shortcut = k; _s.Save(); } else { _keys.Set(_s.Shortcut); MessageBox.Show(_s.Arabic ? "هالاختصار مستخدم ببرنامج تاني." : "Another program already uses that shortcut.", "ORDO"); }
    }

    void Open()
    {
        if (_main is null) { _main = new(_s, _a, _cloud, Shortcut); _main.Hidden += () => { if (_s.Welcomed) return; _s.Welcomed = true; _s.Save(); _tray.Tell("ORDO", _s.Arabic ? $"لسا شغّال جنب الساعة. اضغط {_s.Shortcut} واحكي." : $"Still running by the clock. Press {_s.Shortcut} and speak."); }; }
        _main.Show(); if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal; _main.Activate();
    }

    void Quit() { Quitting = true; _a.StopAll(true); _a.Pause(true); _keys.Dispose(); _tray.Dispose(); Shutdown(); }

    /// Orders from a second copy of the program (same Windows user only). Nothing here can grant a permission.
    async Task Serve()
    {
        while (true)
            try
            {
                using var p = new NamedPipeServerStream(Pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly); await p.WaitForConnectionAsync();
                using var r = new StreamReader(p, leaveOpen: true); using var w = new StreamWriter(p, leaveOpen: true) { AutoFlush = true }; var c = await r.ReadLineAsync();
                var back = await Dispatcher.InvokeAsync(() => { switch (c) { case "show": Open(); break; case "listen": _a.Listen(); break; case "stop": _a.StopAll(); break; case "pause": _a.Pause(true); break; case "resume": _a.Pause(false); break; case "revoke": _a.Revoke(); break; case "quit": Dispatcher.BeginInvoke(Quit, System.Windows.Threading.DispatcherPriority.Background); break; } return Status(); });
                await w.WriteLineAsync(back);
            }
            catch (IOException) { }
            catch (Exception e) { Settings.Log("orders: " + e); await Task.Delay(200); }
    }

    string Status() => JsonSerializer.Serialize(new
    {
        state = _a.State.ToString(), line = _a.Line.En, mic = _s.Mic, aside = _a.Aside, smart = _s.Smart, see = _s.SeeScreen, micOpen = _a.MicOpen, control = _s.Control, controlling = _a.Controlling, paused = _a.Paused, overlay = _overlay.IsVisible, window = _main?.IsVisible == true, hotkey = _hotkeyOk, shortcut = _s.Shortcut,
        apps = _apps.Count, arabicVoice = _voice.HasArabic, spoken = _voice.LastBytes, heard = _a.Recent.FirstOrDefault().heard ?? "", did = _a.Recent.FirstOrDefault().did ?? "", count = _a.Recent.Count
    });
}
