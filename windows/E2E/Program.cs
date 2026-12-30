using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Windows.Automation;
using Microsoft.Win32;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Ordo;
using Ordo.App;
using Screen = Ordo.App.Screen;

// Drives the installed program on a real Windows desktop: spoken audio goes in where the microphone would be,
// real key presses go to whatever app is in front, and results are read back from the other apps, not from ORDO.
var exe = args[0]; var shots = args[1]; var piper = args.Length > 2 ? args[2] : ""; Directory.CreateDirectory(shots);
var data = Path.Combine(Path.GetTempPath(), "ordo-e2e"); if (Directory.Exists(data)) Directory.Delete(data, true); Directory.CreateDirectory(data);
System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
var no = CancellationToken.None; int good = 0, bad = 0, shot = 0; var total = Stopwatch.StartNew(); const string Mic = "ordo-e2e-mic";

void Check(string what, bool ok, string detail = "") { if (ok) good++; else bad++; Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}{(detail == "" ? "" : "   [" + detail + "]")}"); if (!ok) Shot("fail"); }
void Shot(string name)
{
    var b = System.Windows.Forms.SystemInformation.VirtualScreen; using var bmp = new System.Drawing.Bitmap(b.Width, b.Height);
    try { using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(b.Location, default, b.Size); bmp.Save(Path.Combine(shots, $"{++shot:00}-{name}.png")); } catch (Exception e) { Console.WriteLine("shot: " + e.Message); }
}
bool Until(Func<bool> f, double sec) { var t = Stopwatch.StartNew(); while (t.Elapsed.TotalSeconds < sec) { try { if (f()) return true; } catch { } Thread.Sleep(60); } return false; }

JsonElement Ask(string c)
{
    using var p = new NamedPipeClientStream(".", "ORDO-" + Environment.UserName, PipeDirection.InOut); p.Connect(5000); using var w = new StreamWriter(p, leaveOpen: true) { AutoFlush = true }; w.WriteLine(c); using var r = new StreamReader(p, leaveOpen: true); return JsonDocument.Parse(r.ReadLine()!).RootElement;
}
JsonElement St() => Ask("status");
string S(string k) => St().GetProperty(k).ToString(); bool B(string k) => St().GetProperty(k).GetBoolean(); string State() => S("state");
void Run(string a) => Process.Start(new ProcessStartInfo(exe, a) { UseShellExecute = false })!.WaitForExit(8000);
Process Launch(string a) => Process.Start(new ProcessStartInfo(exe, a) { UseShellExecute = false })!;

// ---- the microphone stand-in: a quiet room in real time, with speech dropped in ----
var queue = new Queue<short>(); var talking = false; var spokeAt = 0L; var rnd = new Random(3);
new Thread(() =>
{
    while (true)
    {
        try
        {
            using var p = new NamedPipeClientStream(".", Mic, PipeDirection.Out); p.Connect(60000); var clock = Stopwatch.StartNew(); long n = 0; var buf = new byte[640];
            while (true)
            {
                lock (queue) for (var i = 0; i < 320; i++) { var had = queue.TryDequeue(out var s); if (had && queue.Count == 0) { talking = false; spokeAt = Environment.TickCount64; } BitConverter.TryWriteBytes(buf.AsSpan(i * 2), (short)Math.Clamp(s + rnd.Next(-45, 46), -32768, 32767)); }
                p.Write(buf); n++; var ahead = n * 20 - clock.ElapsedMilliseconds; if (ahead > 0) Thread.Sleep((int)ahead);
            }
        }
        catch (Exception e) when (e is IOException or TimeoutException or ObjectDisposedException) { Thread.Sleep(200); }
    }
}) { IsBackground = true }.Start();

var cache = new Dictionary<string, short[]>();
short[] Voice(string text)
{
    if (cache.TryGetValue(text, out var v)) return v; var wav = Path.Combine(data, "tts.wav"); var ar = Words.IsArabic(text);
    File.Delete(wav);
    if (piper != "")
    {
        var said = Path.Combine(data, "say.txt"); File.WriteAllText(said, text, new System.Text.UTF8Encoding(false));
        var p = Process.Start(new ProcessStartInfo("python", $"-X utf8 -m piper -m \"{Path.Combine(piper, ar ? "ar.onnx" : "en.onnx")}\" -i \"{said}\" -f \"{wav}\"") { RedirectStandardError = true, UseShellExecute = false })!; var err = p.StandardError.ReadToEnd(); p.WaitForExit();
        if (!File.Exists(wav) || new FileInfo(wav).Length < 4000) throw new Exception("no voice for " + text + ": " + err);
    }
    else { using var y = new System.Speech.Synthesis.SpeechSynthesizer(); y.SetOutputToWaveFile(wav); y.Speak(text); }
    using var r = new WaveFileReader(wav); var s = new WdlResamplingSampleProvider(r.ToSampleProvider(), 16000); var all = new List<short>(); var b = new float[4000]; int got; while ((got = s.Read(b, 0, b.Length)) > 0) for (var i = 0; i < got; i++) all.Add((short)(b[i] * 26000));
    return cache[text] = [.. all];
}
void Speak(string text) { var v = Voice(text); lock (queue) { foreach (var x in v) queue.Enqueue(x); talking = true; } }

// Presses the real shortcut, waits for the microphone, speaks, and waits for the result.
bool Command(string text, double wait = 45, bool hotkey = true)
{
    Voice(text); var before = St().GetProperty("count").GetInt32();
    if (hotkey) { Keys.Tap("ctrl+alt+space", no); if (!Until(() => State() == "Listening", 4)) { Console.WriteLine("     shortcut: state " + State()); return false; } Thread.Sleep(700); }
    Speak(text); Until(() => !talking, 20); var end = spokeAt; var ok = Until(() => St().GetProperty("count").GetInt32() > before, wait);
    Console.WriteLine($"     said \"{text}\" -> heard \"{S("heard")}\", did \"{S("did")}\", {(Environment.TickCount64 - end) / 1000.0:0.0}s after speech"); return ok;
}
void Quiet() { Ask("stop"); Until(() => State() is "Idle" or "Waiting", 3); }
IntPtr Win(string process) => Native.Windows().FirstOrDefault(w => Native.ProcessName(w).Equals(process, StringComparison.OrdinalIgnoreCase));
string Front() => Native.ProcessName(Native.GetForegroundWindow());

AutomationElement? El(int pid, string name, ControlType? type = null)
{
    foreach (AutomationElement w in AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid)))
    {
        Condition c = new PropertyCondition(AutomationElement.NameProperty, name); if (type is not null) c = new AndCondition(c, new PropertyCondition(AutomationElement.ControlTypeProperty, type));
        if (w.FindFirst(TreeScope.Element | TreeScope.Descendants, c) is { } e) return e;
    }
    return null;
}
bool ClickOn(int pid, string name, ControlType? type = null)
{
    AutomationElement? e = null; if (!Until(() => (e = El(pid, name, type)) is not null, 6)) return false;
    if (e!.TryGetCurrentPattern(ScrollItemPattern.Pattern, out var sp)) try { ((ScrollItemPattern)sp).ScrollIntoView(); } catch { }
    if (type == ControlType.CheckBox) { e!.SetFocus(); Thread.Sleep(200); Keys.Tap("space", no); Thread.Sleep(350); return true; }     // by keyboard: a switch may be below the fold or under the floating microphone
    var r = e.Current.BoundingRectangle; if (r.IsEmpty) return false; Keys.Click(r.X + r.Width / 2, r.Y + r.Height / 2, no); Thread.Sleep(350); return true;
}
string NotepadText()
{
    var w = Win("notepad"); if (w == IntPtr.Zero) return "(closed)"; var root = AutomationElement.FromHandle(w);
    foreach (var t in (ControlType[])[ControlType.Document, ControlType.Edit]) if (root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, t)) is { } e) { if (e.TryGetCurrentPattern(TextPattern.Pattern, out var tp)) return ((TextPattern)tp).DocumentRange.GetText(-1); if (e.TryGetCurrentPattern(ValuePattern.Pattern, out var vp)) return ((ValuePattern)vp).Current.Value; }
    return "(unreadable)";
}
int DarkPixels(IntPtr w)
{
    var b = Native.Bounds(w); using var bmp = new System.Drawing.Bitmap(b.Width, b.Height); using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(b.Left, b.Top, 0, 0, bmp.Size); var n = 0; for (var y = 0; y < b.Height; y += 2) for (var x = 0; x < b.Width; x += 2) if (bmp.GetPixel(x, y).GetBrightness() < .3) n++; return n;
}

// How long each part of listening takes, and what it hears, for tuning.
async Task Lab()
{
    var ears = new Ears(Path.Combine(Path.GetDirectoryName(exe)!, "models")); await ears.Load(); var right = 0; var all = 0;
    foreach (var t in (string[])["Open Notepad.", "Maximize.", "Click Preview.", "Draw a circle.", "Type hello from my computer.", "Search for the best coffee in Cairo.", "Stop.", "Yes.", "No.", "افتح الحاسبة", "صغر النافذة", "اكتب مرحبا كيف حالك", "افتح الرسام وارسم دائرة", "ابحث عن طقس القاهرة", "اظهر الأرقام", "وقف", "نعم", "لا", "يا وطن افتح وورد", "احذف الملف", "سكر النافذة", "طفي الجهاز", "انزل لتحت", "تبويب جديد", "كبر الشاشة", "وطي الصوت", "افتح يوتيوب", "احفظ الملف"])
    {
        float[] v; try { v = [.. new float[4800], .. Voice(t).Select(x => x / 32768f), .. new float[6400]]; } catch (Exception e) { Console.WriteLine(e.Message); continue; }
        var a = new float[Math.Max(v.Length + 4800, 19200)]; v.CopyTo(a, 0); var w = Stopwatch.StartNew(); long Lap() { var m = w.ElapsedMilliseconds; w.Restart(); return m; }
        var truth = Words.IsArabic(t) ? "ar" : "en"; all++; string Meaning(string x) { var c = Parser.Parse(x); var near = ""; if (c.Count == 0) { (c, near) = Parser.Near(x); near = near == "" ? "" : "~"; } return near + string.Join(" ; ", c.Select(k => k.Kind + " " + k.Arg)); }
        var (q, l) = await ears.Quick(a, y => Parser.Parse(y).Count > 0 || Parser.Near(y, .8).Steps.Count > 0, no); var line = $"{v.Length / 16000.0:0.0}s \"{t}\"  quick {l} {Lap()}ms \"{q}\" -> {Meaning(q)}"; if (l == truth) right++;
        var (x, sure) = await ears.Run(false, a, truth, truth == "ar" ? Ears.HintAr : Ears.Hint, 512, no); line += $"\n      main {Lap()}ms {sure:0.00} \"{x}\" -> {Meaning(x)}";
        var (sx, _) = await ears.Run(true, a, truth, "", 384, no); line += $"\n      spot {Lap()}ms \"{sx}\" stop {Parser.SoundsLikeStop(sx)}, same {Parser.SameSound(x, sx)}";
        var stops = await ears.Spot(v, "auto", "Stop. ", "وقف. ", Parser.SoundsLikeStop, v.Length < Vad.Rate * 1.8); var should = t is "Stop." or "وقف"; line += $"\n      stop word {Lap()}ms {(stops is not null == should ? "right" : "WRONG")} \"{stops ?? ears.Last}\""; Console.WriteLine(line);
    }
    Console.WriteLine($"language right {right} of {all}");
}

void Section(string s) => Console.WriteLine($"\n== {s} ({total.Elapsed:mm\\:ss})");
void Try(string name, Action f) { Section(name); try { f(); } catch (Exception e) { Check(name + " ran to the end", false, e.GetType().Name + ": " + e.Message); } }

if (args.Contains("lab")) { await Lab(); return; }
Process app = null!; const string Mind = "http://localhost:18733"; var bg = $"--background --data \"{data}\" --test-mic {Mic} --test-mind {Mind}";
Keys.Tag = 0;      // our clicks stand for the user's, not ORDO's
Console.WriteLine($"{Environment.OSVersion}, {Environment.ProcessorCount} processors, screen {Native.GetSystemMetrics(0)}x{Native.GetSystemMetrics(1)}");

Try("Starts in the background, with nothing allowed", () =>
{
    app = Launch(bg); Check("answers", Until(() => St().ValueKind == JsonValueKind.Object, 25)); Until(() => St().GetProperty("apps").GetInt32() > 0, 15); var s = St(); Console.WriteLine("     " + s);
    Check("no main window", !s.GetProperty("window").GetBoolean()); Check("floating microphone is showing", s.GetProperty("overlay").GetBoolean() && Native.IsWindowVisible(Overlay())); Check("shortcut registered", s.GetProperty("hotkey").GetBoolean());
    Check("microphone and control start off", !s.GetProperty("mic").GetBoolean() && !s.GetProperty("control").GetBoolean()); Check("does not start with Windows unless asked", !Settings.StartsWithWindows); Shot("background");
    Keys.Tap("ctrl+alt+space", no); Thread.Sleep(600); Check("shortcut without permission keeps the microphone closed", !B("micOpen") && State() == "Idle", S("line")); Shot("no-permission");
});
IntPtr Overlay() { var h = IntPtr.Zero; Native.EnumWindows((w, _) => { if (Native.Title(w) == "ORDO microphone") h = w; return true; }, IntPtr.Zero); return h; }

Try("Permissions are given by hand in the window, then the window is closed", () =>
{
    Run(""); Check("a second start opens the window of the first", Until(() => B("window"), 5)); Thread.Sleep(900); Shot("window");
    Check("microphone switch", ClickOn(app.Id, "Microphone", ControlType.CheckBox) && B("mic")); Check("control switch", ClickOn(app.Id, "Computer control", ControlType.CheckBox) && B("control"));
    Check("start-with-Windows switch", ClickOn(app.Id, "Start with Windows", ControlType.CheckBox) && Settings.StartsWithWindows); Shot("window-allowed");
    var w = IntPtr.Zero; Native.EnumWindows((h, _) => { if (Native.Pid(h) == app.Id && Native.Title(h) == "ORDO") w = h; return true; }, IntPtr.Zero); Native.PostMessage(w, 0x10, 0, 0);
    Check("closing the window leaves it running", Until(() => !B("window"), 4) && !app.HasExited); Check("microphone is closed while idle", !B("micOpen"));
});

Try("Notepad, by voice, from another app", () =>
{
    Check("open", Command("Open Notepad.", 90) && Until(() => Front().Equals("notepad", StringComparison.OrdinalIgnoreCase), 6), Front()); Shot("notepad");
    Quiet(); var front = Native.GetForegroundWindow(); Keys.Tap("ctrl+alt+space", no); Until(() => State() == "Listening", 3); Thread.Sleep(300); Shot("listening");
    Check("listening doesn't take focus from the app", Native.GetForegroundWindow() == front && B("micOpen")); Thread.Sleep(500);
    Check("type", Command("Type hello from my computer.", hotkey: false)); Thread.Sleep(400); var t = NotepadText(); Check("text is in Notepad", t.Contains("hello from my computer", StringComparison.OrdinalIgnoreCase), t); Shot("typed");
    Check("answers out loud", St().GetProperty("spoken").GetInt64() > 1000, S("spoken") + " bytes");
    Check("keeps listening for the next command", Until(() => State() == "Listening", 3)); Thread.Sleep(900); Check("next command without the shortcut", Command("Select all.", hotkey: false), S("heard"));
    Check("microphone closes after silence", Until(() => State() == "Idle" && !B("micOpen"), 32), State());
});

Try("Arabic", () =>
{
    if (piper == "") { Console.WriteLine("     skipped: no Arabic voice here"); return; }
    Quiet(); Keys.Tap("delete", no);
    Check("type", Command("اكتب مرحبا كيف حالك", 45), S("heard")); Thread.Sleep(400); var t = NotepadText(); Check("text is in Notepad", Words.Fold(t).Contains("مرحبا"), t); Shot("arabic");
    Quiet(); Check("open the calculator", Command("افتح الحاسبة", 45) && Until(() => Native.Windows().Any(w => Native.Title(w).Contains("Calculator")), 8), S("did")); Quiet();
    Check("minimise", Command("صغر النافذة", 45) && S("did") is "Done." or "تم.", S("heard")); Quiet();
});

Try("Paint, and stopping in the middle", () =>
{
    var ok = Command("Open Paint.", 60) && Until(() => Front().Equals("mspaint", StringComparison.OrdinalIgnoreCase), 5); Check("open", ok, Front() + ": " + S("did")); if (!ok) return; Quiet();
    Command("Maximize.", 30); Thread.Sleep(800); var w = Win("mspaint"); var before = DarkPixels(w); Quiet();
    Check("draw a circle", Command("Draw a circle.", 60)); Thread.Sleep(500); Shot("circle"); var after = DarkPixels(w); Check("the circle is on the canvas", after > before + 60, $"{before} -> {after}"); Quiet();

    const string Long = "Draw a house, then draw a smile, then draw a star, then draw a heart, then draw a house, then draw a circle, then draw a smile.";
    void Begin() { Voice(Long); Keys.Tap("ctrl+alt+space", no); Until(() => State() == "Listening", 4); Thread.Sleep(700); Speak(Long); Until(() => B("controlling"), 40); Thread.Sleep(900); }
    bool Still() { var (x, y) = (System.Windows.Forms.Cursor.Position.X, System.Windows.Forms.Cursor.Position.Y); Thread.Sleep(700); return System.Windows.Forms.Cursor.Position is var p && p.X == x && p.Y == y; }
    Begin(); Shot("controlling"); Check("control sign is on while drawing", B("controlling")); var t = Stopwatch.StartNew(); Keys.Tap("esc", no); var stopped = Until(() => State() != "Working", 3); Check("Esc stops it", stopped && !B("controlling"), $"{t.ElapsedMilliseconds} ms"); Check("the mouse is still after Esc", Still()); Shot("stopped");
    foreach (var word in (string[])["Stop.", "Stop!", "وقف", "وقف"])
    {
        Quiet(); Voice(word); Begin(); Speak(word); Until(() => !talking, 5); t.Restart(); Check($"saying \"{word}\" stops it", Until(() => State() != "Working", 8) && S("did") is "stopped" or "وقّفته", $"{t.ElapsedMilliseconds} ms, {S("did")}, heard \"{S("aside")}\""); Check("the mouse is still after it", Still());
    }
    Quiet(); Begin(); var r = El(app.Id, "Stop", ControlType.Button)?.Current.BoundingRectangle; if (r is { } b) Keys.Click(b.X + b.Width / 2, b.Y + b.Height / 2, no); Check("the button on the floating microphone stops it", r is not null && Until(() => State() != "Working", 3)); Quiet();
});

Try("Several things in a row, without waiting", () =>
{
    Quiet(); int N() => St().GetProperty("count").GetInt32(); var before = N(); foreach (var x in (string[])["Open Notepad.", "Type first banana.", "Type second orange."]) Voice(x);
    Keys.Tap("ctrl+alt+space", no); Until(() => State() == "Listening", 4); Thread.Sleep(600);
    Speak("Open Notepad."); Until(() => !talking, 9); Thread.Sleep(1300); Speak("Type first banana."); Until(() => !talking, 9); Thread.Sleep(1300); Speak("Type second orange."); Until(() => !talking, 9); var end = spokeAt;
    var all = Until(() => N() >= before + 3, 30); Thread.Sleep(500); var text = NotepadText(); Check("all three are carried out, in order", all && text.IndexOf("banana", StringComparison.OrdinalIgnoreCase) is var a and >= 0 && text.IndexOf("orange", StringComparison.OrdinalIgnoreCase) > a, $"{N() - before} done, {(Environment.TickCount64 - end) / 1000.0:0.0}s after the last word, \"{text}\""); Shot("in-a-row"); Quiet();
});

Try("Stop while it is still working out what was said", () =>
{
    foreach (var ms in (int[])[1050, 1400, 2200]) { Voice("Type this should never be typed."); Keys.Tap("ctrl+alt+space", no); Until(() => State() == "Listening", 4); Thread.Sleep(600); Speak("Type this should never be typed."); Until(() => !talking, 9); Thread.Sleep(ms); var st = Ask("stop").GetProperty("state").GetString(); Check($"stops {ms} ms after speech", st == "Idle" && Until(() => !B("micOpen"), 1), st!); }
    Thread.Sleep(3500); Check("nothing runs afterwards", State() == "Idle" && !B("controlling"), S("heard"));
});

Try("Browser, numbers, and asking first", () =>
{
    var page = Path.Combine(data, "page.html"); File.WriteAllText(page, "<title>Test page</title><body style='font:22px sans-serif;margin:60px'><h1>Message</h1><button id=a style='font-size:22px;padding:12px 26px' onclick=\"document.title='SENT PAGE'\">Send</button> <button style='font-size:22px;padding:12px 26px' onclick=\"document.title='PREVIEW PAGE'\">Preview</button><p><a href='#x'>Read more</a><div style='height:3000px'></div>");
    var edge = (string?)Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe", "", null); Process.Start(new ProcessStartInfo(edge ?? "msedge.exe", $"--no-first-run --user-data-dir=\"{Path.Combine(data, "edge")}\" --force-renderer-accessibility --new-window \"file:///{page.Replace('\\', '/')}\"") { UseShellExecute = true });
    Check("page is open", Until(() => Native.Windows().Any(w => Native.Title(w).StartsWith("Test page")), 30)); var win = Native.Windows().First(w => Native.Title(w).StartsWith("Test page")); Native.Activate(win); Thread.Sleep(2500); string Title() => Native.Title(win);
    Check("click a button by name", Command("Click Preview.", 45) && Until(() => Title().StartsWith("PREVIEW"), 4), Title()); Quiet();
    Command("Show numbers.", 45); Thread.Sleep(700); Shot("numbers"); var n = Screen.Clickable(win, no).FindIndex(x => x.Name == "Send") + 1; Check("numbers are showing", S("did").Contains("number"), S("did")); Console.WriteLine("     Send is number " + n); Quiet();
    void Send() { Voice("Click Send."); Keys.Tap("ctrl+alt+space", no); Until(() => State() == "Listening", 4); Thread.Sleep(700); Speak("Click Send."); }
    Send(); Check("asks before Send", Until(() => State() == "Asking", 40), S("line")); Shot("asking"); Thread.Sleep(3200); Voice("No."); Speak("No."); Check("\"no\" cancels", Until(() => State() != "Asking", 12) && !Title().StartsWith("SENT"), S("did") + ", " + Title()); Thread.Sleep(500); Quiet();
    Send(); Until(() => State() == "Asking", 40); Check("no answer means no", Until(() => State() != "Asking", 20) && !Title().StartsWith("SENT"), Title()); Quiet();
    Send(); Until(() => State() == "Asking", 40); Thread.Sleep(3200); Voice("Yes."); Speak("Yes."); Check("\"yes\" goes ahead", Until(() => Title().StartsWith("SENT"), 15), Title()); Quiet();
    Check("new tab", Command("New tab.", 45) && Until(() => !Title().StartsWith("SENT"), 5), Title()); Quiet(); Check("close tab", (Command("Close tab.", 45) && S("did") == "Done." || Command("Close the tab.", 45)) && Until(() => !Title().StartsWith("New tab"), 5), Title()); Quiet();
    Keys.Tap("ctrl+alt+space", no); Until(() => State() == "Listening", 4); Thread.Sleep(700); Speak("Shut down the computer."); Check("asks before shutting down", Until(() => State() == "Asking", 40), S("line")); Shot("shutdown"); ClickOn(app.Id, "No", ControlType.Button); Check("the No button cancels", Until(() => State() != "Asking", 4), S("did")); Quiet();
    Command("Show grid.", 45); Thread.Sleep(500); Shot("grid"); Quiet(); Native.PostMessage(win, 0x10, 0, 0);
});

Try("Smart mode, against a stand-in for Google", () =>
{
    // The stand-in checks what is sent and answers with prepared plans; the real service isn't part of this test.
    var asked = new List<JsonElement>(); var answers = new Queue<Func<JsonElement, object>>(); var status = 200; var keys = new HashSet<string>(); var http = new System.Net.HttpListener(); http.Prefixes.Add(Mind + "/"); http.Start();
    new Thread(() =>
    {
        while (true) try
        {
            var c = http.GetContext(); if (c.Request.HttpMethod == "GET") { c.Response.StatusCode = 404; c.Response.Close(); continue; } var body = new StreamReader(c.Request.InputStream).ReadToEnd(); string reply; keys.Add(c.Request.Headers["x-goog-api-key"] ?? "");
            if (c.Request.Headers["x-goog-api-key"] != "test-key-1234567890") { c.Response.StatusCode = 400; reply = """{"error":{"message":"API key not valid"}}"""; }
            else if (status != 200) { c.Response.StatusCode = status; reply = "{}"; }
            else { var j = JsonDocument.Parse(body).RootElement; lock (asked) asked.Add(j); var a = answers.Count > 0 ? answers.Dequeue()(j) : new { heard = "", for_me = false, reply = "", steps = Array.Empty<object>(), more = false }; reply = JsonSerializer.Serialize(new { candidates = new[] { new { content = new { role = "model", parts = new[] { new { text = JsonSerializer.Serialize(a) } } }, finishReason = "STOP" } } }); }
            var b = System.Text.Encoding.UTF8.GetBytes(reply); c.Response.OutputStream.Write(b); c.Response.Close();
        }
        catch (Exception e) { Console.WriteLine("stand-in: " + e.Message); return; }
    }) { IsBackground = true }.Start();
    static string LastText(JsonElement j) { var turn = j.GetProperty("contents").EnumerateArray().Last(); return string.Join("\n", turn.GetProperty("parts").EnumerateArray().Where(p => p.TryGetProperty("text", out _)).Select(p => p.GetProperty("text").GetString())); }
    static string[] Kinds(JsonElement j) => [.. j.GetProperty("contents").EnumerateArray().SelectMany(t => t.GetProperty("parts").EnumerateArray()).Where(p => p.TryGetProperty("inlineData", out _)).Select(p => p.GetProperty("inlineData").GetProperty("mimeType").GetString()!)];
    static int Item(JsonElement j, string name) => int.Parse(LastText(j).Split('\n').Select(l => l.Trim()).First(l => l.Length > 0 && char.IsDigit(l[0]) && l.EndsWith(" " + name)).Split(' ')[0]);

    Run(""); Thread.Sleep(800); var box = El(app.Id, "Smart mode key"); Check("key box is there", box is not null);
    void Key(string k) { ClickOn(app.Id, "Smart mode key"); Keys.Tap("ctrl+a", no); Keys.Type(k, no); ClickOn(app.Id, "Turn on", ControlType.Button); Thread.Sleep(900); }
    Key("wrong-key-000000"); Check("a wrong key is refused", !B("smart")); Shot("smart-wrong-key"); answers.Enqueue(_ => new { heard = "افتح المفكرة", for_me = true, reply = "فتحتها", more = false, steps = new object[] { new { @do = "open_app", text = "Notepad" } } }); Key("test-key-1234567890"); Check("a good key turns it on", Until(() => B("smart"), 5)); Shot("smart-on"); lock (asked) asked.Clear();
    Check("the key isn't stored in plain text", !File.ReadAllText(Path.Combine(data, "settings.json")).Contains("test-key"));
    Native.PostMessage(Native.GetForegroundWindow(), 0x10, 0, 0); Until(() => !B("window"), 3);

    var page = Path.Combine(data, "shop.html"); File.WriteAllText(page, "<title>Shop</title><body style='font:22px sans-serif;margin:60px'><button style='font-size:22px;padding:12px' onclick=\"document.title='CART';this.textContent='Checkout'\">Add to cart</button><p><button style='font-size:22px;padding:12px' onclick=\"document.title='BOUGHT'\">Buy now</button>");
    Process.Start(new ProcessStartInfo("msedge.exe", $"--no-first-run --user-data-dir=\"{Path.Combine(data, "edge")}\" --force-renderer-accessibility --new-window \"file:///{page.Replace('\\', '/')}\"") { UseShellExecute = true });
    Until(() => Native.Windows().Any(w => Native.Title(w).StartsWith("Shop")), 30); var win = Native.Windows().First(w => Native.Title(w).StartsWith("Shop")); Native.Activate(win); Thread.Sleep(2500); string Title() => Native.Title(win);

    answers.Enqueue(j => new { heard = "حط هاد بالسلة وبعدين اشتريه", for_me = true, reply = "", more = true, steps = new object[] { new { @do = "click", item = Item(j, "Add to cart"), text = "Add to cart" } } });
    answers.Enqueue(j => new { heard = "حط هاد بالسلة وبعدين اشتريه", for_me = true, reply = "تم الشراء", more = false, steps = new object[] { new { @do = "click", item = Item(j, "Buy now"), text = "Buy now" } } });
    Voice("Put this in the cart, then buy it."); Keys.Tap("ctrl+alt+space", no); Until(() => State() == "Listening", 4); Thread.Sleep(600); Speak("Put this in the cart, then buy it."); Until(() => !talking, 9); var said = spokeAt;
    Check("does the first step, looks again, and asks before buying", Until(() => State() == "Asking", 20) && Title().StartsWith("CART"), $"{S("line")}, {Title()}, {(Environment.TickCount64 - said) / 1000.0:0.0}s after speech"); Shot("smart-asking");
    lock (asked) { Check("the recording is sent, and no picture without permission", asked.Count == 2 && Kinds(asked[0]).SequenceEqual(["audio/wav"]), string.Join(",", asked.SelectMany(Kinds))); Check("it is told the result", LastText(asked[1]).StartsWith("Result: Click Add to cart: done"), LastText(asked[1]).Split('\n')[0]); Check("it isn't told the key", keys.Count == 2 && !asked.Any(a => a.GetRawText().Contains("test-key"))); }
    ClickOn(app.Id, "نعم", ControlType.Button); Check("goes on after yes", Until(() => Title().StartsWith("BOUGHT"), 6), Title()); Until(() => S("did") == "تم الشراء", 5); Check("answers in the person's language", S("did") == "تم الشراء", S("did")); Quiet();

    Run(""); Thread.Sleep(600); Check("picture switch", ClickOn(app.Id, "Let it see the screen", ControlType.CheckBox) && B("see")); Native.PostMessage(Native.GetForegroundWindow(), 0x10, 0, 0); Until(() => !B("window"), 3); Native.Activate(win); Thread.Sleep(500);
    var at = Screen.Find("Buy now", win, no)!; lock (asked) asked.Clear(); var count = St().GetProperty("count").GetInt32();
    answers.Enqueue(_ => new { heard = "دوس على الزر اللي فوق", for_me = true, reply = "ضغطت", more = false, steps = new object[] { new { @do = "click", x = (int)(at.Cx * 1000 / Native.GetSystemMetrics(0)), y = (int)((at.Cy) * 1000 / Native.GetSystemMetrics(1)) } } });
    Voice("Press the lower button."); Keys.Tap("ctrl+alt+space", no); Until(() => State() == "Listening", 4); Thread.Sleep(600); Speak("Press the lower button."); var pointed = Until(() => State() == "Asking", 25);
    lock (asked) Check("a picture goes along once allowed", asked.Count > 0 && Kinds(asked[0]).Contains("image/jpeg")); Check("a point in the picture is checked by what is under it", pointed && S("line").Contains("Buy now"), S("line")); ClickOn(app.Id, "لا", ControlType.Button); Until(() => State() != "Asking", 4); Quiet();

    answers.Enqueue(_ => new { heard = "", for_me = false, reply = "", more = false, steps = Array.Empty<object>() }); count = St().GetProperty("count").GetInt32(); Keys.Tap("ctrl+alt+space", no); Until(() => State() == "Listening", 4); Thread.Sleep(600); Speak("What a nice day it is."); Thread.Sleep(6000); Check("room talk is ignored in silence", St().GetProperty("count").GetInt32() == count && State() is "Listening" or "Idle", State() + ", " + S("line")); Quiet();
    lock (asked) asked.Clear(); answers.Enqueue(_ => { Thread.Sleep(2500); return new { heard = "علي الصوت", for_me = true, reply = "عليته", more = false, steps = new object[] { new { @do = "volume_up" } } }; }); answers.Enqueue(_ => new { heard = "وطي الصوت", for_me = true, reply = "وطيته", more = false, steps = new object[] { new { @do = "volume_down" } } });
    Voice("Volume up."); Voice("Volume down."); count = St().GetProperty("count").GetInt32(); Keys.Tap("ctrl+alt+space", no); Until(() => State() == "Listening", 4); Thread.Sleep(600); Speak("Volume up."); Until(() => !talking, 9); Thread.Sleep(1200); Speak("Volume down."); Until(() => !talking, 9);
    Check("what is said while it thinks comes next", Until(() => St().GetProperty("count").GetInt32() == count + 2, 15) && S("did") == "وطيته", S("did")); lock (asked) Check("the second request knows the first", asked.Count == 2 && LastText(asked[1]).Contains("علي الصوت")); Quiet();
    status = 429; Check("falls back to this computer when Google won't answer", Command("Volume up.", 25) && S("did") == "Done.", S("heard") + " / " + S("did")); status = 200; Quiet();
    Run(""); Thread.Sleep(600); ClickOn(app.Id, "Use smart mode", ControlType.CheckBox); Check("turned off by hand", !B("smart")); Native.PostMessage(Native.GetForegroundWindow(), 0x10, 0, 0); Until(() => !B("window"), 3); Native.PostMessage(win, 0x10, 0, 0); http.Stop();
});

Try("Wake phrase", () =>
{
    Run(""); Thread.Sleep(700); var had = ClickOn(app.Id, "Wake phrase", ControlType.CheckBox); Check("turned on by hand", had && Until(() => State() == "Waiting" && B("micOpen"), 6), State()); Shot("wake-setting");
    var w = Native.GetForegroundWindow(); Native.PostMessage(w, 0x10, 0, 0); Until(() => !B("window"), 3); Thread.Sleep(5000);
    var hits = 0; foreach (var v in (string[])["Hey Watan.", "Hey, Watan!", "Hey Watan"]) { Voice(v); Speak(v); if (Until(() => State() == "Listening", 7)) hits++; Quiet(); Thread.Sleep(600); } Check("hears \"Hey Watan\"", hits >= 2, $"{hits} of 3");
    if (piper != "") { hits = 0; foreach (var v in (string[])["يا وطن", "هاي وطن"]) { Voice(v); Speak(v); if (Until(() => State() == "Listening", 7)) hits++; Quiet(); Thread.Sleep(600); } Check("hears it in Arabic", hits >= 1, $"{hits} of 2"); }
    var wrong = 0; foreach (var v in (string[])["What a nice day it is.", "I was watching television last night.", "Hey, what are you doing later?", "Can you open the window please?"]) { Voice(v); Speak(v); Until(() => !talking, 9); if (Until(() => State() != "Waiting", 5)) { wrong++; Console.WriteLine("     woke on: " + v); } Quiet(); } Check("ordinary talk doesn't wake it", wrong == 0, $"{wrong} of 4");
    var c = St().GetProperty("count").GetInt32(); Voice("Hey Watan, open Notepad."); Speak("Hey Watan, open Notepad."); Check("command in the same breath", Until(() => St().GetProperty("count").GetInt32() > c, 40), S("heard") + " / " + S("did")); Quiet();
    var p = Process.GetProcessById(app.Id); var t0 = p.TotalProcessorTime; Thread.Sleep(5000); p.Refresh(); Console.WriteLine($"     waiting for the phrase: {(p.TotalProcessorTime - t0).TotalSeconds / 5 * 100:0.0}% of one core, {p.WorkingSet64 / 1048576} MB");
});

Try("The menu: pause and take permissions back", () =>
{
    void Menu() { Native.GetWindowRect(Overlay(), out var r); Keys.Click(r.Right - 24 - 14, r.Top + r.Height / 2, no, right: true); Thread.Sleep(700); }
    Menu(); Shot("menu"); Check("pause", ClickOn(app.Id, "Pause listening", ControlType.MenuItem) && Until(() => State() == "Paused" && !B("micOpen"), 4), State()); Shot("paused");
    Keys.Tap("ctrl+alt+space", no); Thread.Sleep(600); Check("the shortcut can't open the microphone while paused", State() == "Paused" && !B("micOpen")); Speak("Hey Watan."); Thread.Sleep(3500); Check("the wake phrase doesn't work while paused", State() == "Paused");
    Menu(); Check("resume", ClickOn(app.Id, "Resume listening", ControlType.MenuItem) && Until(() => State() == "Waiting", 4), State());
    Menu(); Check("revoke", ClickOn(app.Id, "Revoke all permissions", ControlType.MenuItem) && Until(() => !B("mic") && !B("control") && !B("micOpen") && !B("see"), 4)); Shot("revoked"); Keys.Tap("ctrl+alt+space", no); Thread.Sleep(600); Check("nothing listens after revoking", !B("micOpen") && State() == "Idle", S("line"));
    var saved = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "settings.json"))).RootElement; Check("still revoked after a restart", !saved.GetProperty("Mic").GetBoolean() && !saved.GetProperty("Control").GetBoolean());
});

Try("Starting with Windows", () =>
{
    using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"); var line = k?.GetValue("ORDO") as string ?? ""; Check("the entry points at the program", line == $"\"{exe}\" --background", line);
    Run("--quit"); Check("quits", app.WaitForExit(8000)); app = Launch("--background"); Check("that same command starts it quietly", Until(() => St().ValueKind == JsonValueKind.Object, 25) && !B("window") && B("overlay") && !app.HasExited);
    Settings.StartsWithWindows = false; Run("--quit"); Check("quits again", app.WaitForExit(8000));
});

foreach (var f in (string[])[Path.Combine(data, "errors.log"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ORDO", "errors.log")]) if (File.Exists(f)) { Console.WriteLine("\n--- errors.log"); Console.WriteLine(string.Join('\n', File.ReadLines(f).Take(60))); }
Console.WriteLine($"\n{good} passed, {bad} failed, {total.Elapsed:mm\\:ss}"); Environment.Exit(bad == 0 ? 0 : 1);
