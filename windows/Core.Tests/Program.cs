using Ordo;

int ok = 0, bad = 0;
void Is(string what, string got, string want) { if (got == want) ok++; else { bad++; Console.WriteLine($"FAIL {what}\n   got  {got}\n   want {want}"); } }
string Show(string s) => string.Join(" ; ", Parser.Parse(s).Select(c => c.Kind + (c.Arg != "" ? $"({c.Arg})" : "") + (c.N != 0 ? "#" + c.N : "")));

foreach (var (say, want) in new (string, string)[]
{
    ("Open Word.", "Open(Word)"), ("افتح وورد", "Open(وورد)"), ("إفتحلي الرسام لو سمحت", "Open(الرسام)"), ("please open the calculator", "Open(calculator)"),
    ("Open Word and type Hello from ORDO", "Open(Word) ; Type(Hello from ORDO)"), ("افتح وورد واكتب مرحبا كيف حالك", "Open(وورد) ; Type(مرحبا كيف حالك)"),
    ("Open Paint, then draw a circle.", "Open(Paint) ; Draw(circle)"), ("افتح الرسام وارسم دائرة", "Open(الرسام) ; Draw(circle)"), ("افتح الفوتوشوب وبعدين طبقة جديدة", "Open(الفوتوشوب) ; Press(ctrl+shift+alt+n)"),
    ("type bread and open doors", "Type(bread and open doors)"), ("write Dear Sir, thank you! then press enter", "Type(Dear Sir, thank you!) ; Press(enter)"),
    ("open youtube", "Site(https://www.youtube.com)"), ("افتح يوتيوب", "Site(https://www.youtube.com)"), ("open github.com", "Site(https://github.com)"), ("Open website example.org", "Site(https://example.org)"),
    ("search for best coffee in Cairo", "Search(best coffee in Cairo)"), ("ابحث عن طقس القاهرة", "Search(طقس القاهرة)"),
    ("click File", "Click(File)"), ("اضغط على ملف", "Click(ملف)"), ("click 12", "Number#12"), ("click number twenty five", "Number#25"), ("رقم خمسة وعشرين", "Number#25"), ("number 7", "Number#7"), ("خمسة وعشرين", "Number#25"), ("12", "Number#12"), ("click", "Click"), ("double click 3", "DoubleClick#3"),
    ("press control shift s", "Press(ctrl+shift+s)"), ("press enter", "Press(enter)"), ("اضغط انتر", "Press(enter)"), ("press banana", ""),
    ("save", "Press(ctrl+s)"), ("احفظ الملف", "Press(ctrl+s)"), ("undo", "Press(ctrl+z)"), ("new tab", "Press(ctrl+t)"), ("open a new tab", "Press(ctrl+t)"), ("سكر التبويب", "Press(ctrl+w)"), ("select all and make it bold", "Press(ctrl+a) ; Press(ctrl+b)"),
    ("close", "Close"), ("close the window", "Close"), ("سكر النافذة", "Close"), ("close Chrome", "Close(Chrome)"), ("سكر وورد", "Close(وورد)"), ("minimize", "Minimize"), ("كبر الشاشة", "Maximize"), ("show desktop", "ShowDesktop"), ("switch to Chrome", "SwitchTo(Chrome)"),
    ("scroll down", "ScrollDown"), ("scroll down 3 times", "ScrollDown#3"), ("انزل لتحت", "ScrollDown"), ("show numbers", "ShowNumbers"), ("اظهر الشبكة", "ShowGrid"),
    ("volume up", "VolumeUp"), ("وطي الصوت", "VolumeDown"), ("take a screenshot", "Screenshot"), ("كم الساعة؟", "Time"),
    ("shut down the computer", "Shutdown"), ("طفي الجهاز", "Shutdown"), ("سكر الكمبيوتر", "Shutdown"), ("restart", "Restart"), ("empty the recycle bin", "EmptyBin"), ("احذف الملف", "Delete"), ("delete this file", "Delete"),
    ("stop", "Stop"), ("Stop!", "Stop"), ("وقف", "Stop"), ("ستوب", "Stop"), ("stop listening", "PauseListening"), ("وقف الاستماع", "PauseListening"), ("yes", "Yes"), ("نعم", "Yes"), ("no", "No"), ("لا", "No"),
    ("the weather is nice today", ""), ("open Word and banana the sofa", "Open(Word and banana the sofa)"), ("ارسم فيل", ""), ("ارسل الرسالة", "Press(send)"), ("send it", "Press(send)"), ("شغل الموسيقى", "PlayPause"), ("", "")
}) Is(say, Show(say), want);

string Ask(string say, string app = "", string target = "") => Guard.Question(Parser.Parse(say)[0], new(app, target))?.En ?? "-";
Is("guard shutdown", Ask("shut down"), "Shut down the computer?");
Is("guard send button", Ask("click Send", "chrome", "Send"), "Click \"Send\"?");
Is("guard number on a risky button", Ask("7", "chrome", "Place order"), "Click \"Place order\"?");
Is("guard arabic delete", Ask("اضغط على حذف", "explorer", "حذف"), "Click \"حذف\"?");
Is("guard sender is not send", Ask("click Sender", "chrome", "Sender list"), "-");
Is("guard enter in chat", Ask("press enter", "WhatsApp"), "Send it?");
Is("guard enter in shell", Ask("press enter", "WindowsTerminal"), "Run this command?");
Is("guard enter in word", Ask("press enter", "WINWORD"), "-");
Is("guard delete key", Ask("press delete", "explorer"), "Delete what's selected?");
Is("guard typing", Ask("type hello", "WINWORD"), "-");
Is("guard open", Ask("open Word"), "-");

var w = new Wake();
string After(Wake x, string s) => x.After(s) is string a ? $"[{a}]" : "-";
foreach (var (say, want) in new (string, string)[]
{
    ("Hey Watan.", "[]"), ("Hey Watan, open Word.", "[open Word]"), ("hey what an, open paint", "[open paint]"), ("يا وطن افتح وورد", "[افتح وورد]"), ("هاي وطن", "[]"), ("Hey, Wattan!", "[]"), ("Heywatan open paint", "[open paint]"),
    ("what a nice day", "-"), ("I love my watan", "-"), ("الوطن العربي كبير", "-"), ("hey there what are you doing", "-"), ("hey what are you doing", "-"), ("open Word", "-"), ("", "-")
}) Is("wake: " + say, After(w, say), want);
Is("custom wake", After(new Wake("Hey Computer"), "hey computer open word"), "[open word]");
Is("custom wake, near", After(new Wake("Hey Computer"), "hey computr"), "[]");

Is("noise 1", Noise.Is("Thank you.").ToString(), "True"); Is("noise 2", Noise.Is("ترجمة نانسي قنقر").ToString(), "True"); Is("noise 3", Noise.Is("open word").ToString(), "False");
Is("match exact", (Words.Match("Chrome", "Google Chrome") > .7).ToString(), "True"); Is("match none", Words.Match("Word", "Paint").ToString(), "0");

// Utterance cutter: quiet room, a 0.8 s "word", quiet, a click, a noisier room with a word.
var rnd = new Random(1); var vad = new Vad(); var found = new List<double>();
void Feed(double sec, double level, bool tone) { for (var i = 0; i < sec * 50; i++) { var f = new float[Vad.Frame]; for (var j = 0; j < f.Length; j++) f[j] = (float)(level * (tone ? Math.Sin((i * 320 + j) * .08) * 1.4 : rnd.NextDouble() * 2 - 1)); if (vad.Push(f) is { } u) found.Add(u.Length / 16000.0); } }
Feed(2, .002, false); Feed(.8, .1, true); Feed(1.5, .002, false); Feed(.04, .3, false); Feed(1.5, .002, false); Feed(6, .012, false); Feed(.6, .15, true); Feed(1.5, .012, false);
Is("vad", string.Join(",", found.Select(x => x.ToString("0.0"))), "1.7,1.5");
foreach (var s in "circle square rectangle triangle line star heart house smile".Split(' ')) Is("shape " + s, Shapes.Strokes(s).SelectMany(x => x).All(p => p.X is >= -.01 and <= 1.03 && p.Y is >= -.01 and <= 1.03).ToString(), "True");

Console.WriteLine($"{ok} passed, {bad} failed"); return bad == 0 ? 0 : 1;
