namespace Ordo;

public enum Kind
{
    Open, SwitchTo, Close, Minimize, Maximize, Restore, SnapLeft, SnapRight, ShowDesktop, NextWindow,
    Type, Press, Click, DoubleClick, RightClick, Number, ShowNumbers, ShowGrid, HideMarks,
    ScrollUp, ScrollDown, Search, Site, Draw,
    VolumeUp, VolumeDown, Mute, PlayPause, NextTrack, PreviousTrack, Screenshot, Time,
    Delete, EmptyBin, Lock, Sleep, SignOut, Restart, Shutdown,
    Stop, PauseListening, Help, Yes, No
}

/// One step. Arg keeps the speaker's own spelling, so typed text is typed as said.
public sealed record Command(Kind Kind, string Arg = "", int N = 0);

/// Turns a spoken sentence, Arabic or English, into steps. No machine access in here, so it is all testable.
public static class Parser
{
    sealed record Rule(string[] Phrase, Kind Kind, bool TakesArg, string Fixed);

    static readonly List<Rule> Rules = Build();
    static readonly int Longest = Rules.Max(r => r.Phrase.Length);

    static readonly HashSet<string> Filler = [.. "now please the app application window screen computer pc it this my page الان هلا هلق لو سمحت البرنامج التطبيق النافذه الشاشه الجهاز الكمبيوتر الصفحه هاي هاد هذا هذه".Split(' ')];
    static readonly string[] Polite = ["please", "can you", "could you", "would you", "i want you to", "lets", "ok", "okay", "لو سمحت", "من فضلك", "ممكن", "بدي", "بدي اياك", "بدي منك", "يلا", "طيب", "طب", "يا ريت", "ياريت", "بليز", "فيك", "فيكي", "بتقدر", "بتقدري", "تقدر", "خلينا", "هلا", "هلق", "كمان"];
    static readonly string[] Then = ["ثم", "وبعدين", "بعدين", "وبعدها", "بعدها", "وبعد هيك", "and then", "then", "after that"];

    static List<Rule> Build()
    {
        var all = new List<Rule>();
        void Add(Kind k, string phrases, bool arg = false, string value = "")
        {
            foreach (var p in phrases.Split('|')) all.Add(new(Words.Fold(p).Split(' '), k, arg, value));
        }
        Add(Kind.Open, "open|launch|start|run|open up|افتح|افتحي|افتحلي|افتح لي|فتح|فتحلي|شغل|شغلي|شغل لي|تشغيل|فتح برنامج|افتح برنامج|افتح تطبيق|شغل برنامج|open the app|open the program", true);
        Add(Kind.SwitchTo, "switch to|go to|show me|bring up|focus|focus on|روح على|روح ع|انتقل الى|انتقل ل|ارجع على|بدل على|حول على|وديني على", true);
        Add(Kind.Close, "close|close the|quit|exit|سكر|اغلق|اقفل|سكرلي|سكر لي|اغلاق", true);
        Add(Kind.Minimize, "minimize|minimise|hide window|hide the window|صغر|صغر النافذه|نزل النافذه|اخفي النافذه");
        Add(Kind.Maximize, "maximize|maximise|make it bigger|كبر|كبر النافذه|كبر الشاشه|ملء الشاشه");
        Add(Kind.Restore, "restore|restore window|restore the window|رجع النافذه|رجع حجم النافذه");
        Add(Kind.SnapLeft, "snap left|move left|window left|النافذه يسار|حط النافذه يسار|حطها يسار|حطها على اليسار|حطها شمال");
        Add(Kind.SnapRight, "snap right|move right|window right|النافذه يمين|حط النافذه يمين|حطها يمين|حطها على اليمين");
        Add(Kind.ShowDesktop, "show desktop|show the desktop|minimize everything|minimize all|سطح المكتب|اظهر سطح المكتب|ورجيني سطح المكتب|صغر كل شي|صغر الكل");
        Add(Kind.NextWindow, "next window|switch window|other window|النافذه الثانيه|النافذه التانيه|بدل النافذه|النافذه اللي بعدها");
        Add(Kind.Type, "type|write|dictate|type in|write down|اكتب|اكتبي|اكتبلي|اكتب لي|كتابه|سجل", true);
        Add(Kind.Click, "click|click on|press on|tap|tap on|select|choose|اضغط|اضغط على|اضغط ع|اضغطي على|اكبس|اكبس على|اختار|اختر|انقر|انقر على|كليك على|كليك", true);
        Add(Kind.DoubleClick, "double click|double click on|دبل كليك|دبل كليك على|انقر مرتين على|اضغط مرتين على|كليكين على", true);
        Add(Kind.RightClick, "right click|right click on|كليك يمين|كليك يمين على|زر يمين على", true);
        Add(Kind.ShowNumbers, "show numbers|show the numbers|numbers|اظهر الارقام|اعرض الارقام|ورجيني الارقام|حط ارقام|ارقام|الارقام");
        Add(Kind.ShowGrid, "show grid|show the grid|grid|اظهر الشبكه|اعرض الشبكه|ورجيني الشبكه|شبكه|الشبكه");
        Add(Kind.HideMarks, "hide numbers|hide the numbers|hide grid|hide the grid|اخفي الارقام|اخفي الشبكه|شيل الارقام|شيل الشبكه");
        Add(Kind.ScrollDown, "scroll down|page down|go down|انزل|انزل لتحت|نزل|نزل لتحت|تحت");
        Add(Kind.ScrollUp, "scroll up|page up|go up|اطلع|اطلع لفوق|طلع لفوق|ارفع لفوق|فوق");
        Add(Kind.Search, "search|search for|search google for|google|look up|find online|ابحث|ابحث عن|دور|دور على|دورلي على|فتش عن|ابحث في جوجل عن|سيرش عن|search the web for", true);
        Add(Kind.Site, "open website|open the website|open site|go to website|افتح موقع|افتحلي موقع|روح على موقع", true);
        Add(Kind.Draw, "draw|draw a|draw an|draw me a|sketch|sketch a|ارسم|ارسملي|ارسم لي|رسم", true);
        Add(Kind.VolumeUp, "volume up|turn up the volume|turn it up|louder|increase volume|علي الصوت|ارفع الصوت|زيد الصوت");
        Add(Kind.VolumeDown, "volume down|turn down the volume|turn it down|quieter|decrease volume|وطي الصوت|نزل الصوت|خفض الصوت|اخفض الصوت");
        Add(Kind.Mute, "mute|unmute|mute the sound|اكتم الصوت|كتم الصوت|سكت الصوت|رجع الصوت");
        Add(Kind.PlayPause, "play|pause|play music|pause music|pause the music|resume music|شغل الموسيقى|وقف الموسيقى|شغل الاغنيه|وقف الاغنيه|شغل الفيديو|وقف الفيديو");
        Add(Kind.NextTrack, "next song|next track|skip song|الاغنيه الجايه|الاغنيه التاليه|الاغنيه اللي بعدها");
        Add(Kind.PreviousTrack, "previous song|previous track|last song|الاغنيه السابقه|الاغنيه اللي قبلها");
        Add(Kind.Screenshot, "screenshot|take a screenshot|take screenshot|صور الشاشه|خذ صوره للشاشه|خد صوره للشاشه|سكرين شوت|لقطه شاشه");
        Add(Kind.Time, "what time is it|whats the time|the time|what is the time|كم الساعه|قديش الساعه|اديش الساعه|الساعه كم");
        Add(Kind.Delete, "delete|delete it|delete this|delete that|delete the file|delete this file|delete the selected files|احذف|احذفه|احذفها|احذف الملف|احذف هذا|احذف المحدد|امسح|امسح الملف|امسحه");
        Add(Kind.EmptyBin, "empty recycle bin|empty the recycle bin|empty trash|empty the trash|فضي سله المحذوفات|فرغ سله المحذوفات|افرغ سله المحذوفات|فضي السله");
        Add(Kind.Lock, "lock|lock the computer|lock computer|lock the screen|lock screen|اقفل الشاشه|اقفل الجهاز|اقفل الكمبيوتر|قفل الشاشه|قفل الجهاز");
        Add(Kind.Sleep, "sleep|go to sleep|put the computer to sleep|سبات|نوم الجهاز|نيم الجهاز|نيم الكمبيوتر");
        Add(Kind.SignOut, "sign out|log out|log off|sign out of windows|تسجيل خروج|سجل خروج|سجل الخروج");
        Add(Kind.Restart, "restart|restart the computer|restart computer|reboot|اعد التشغيل|اعد تشغيل الجهاز|اعد تشغيل الكمبيوتر|ريستارت|رستر الجهاز|عيد تشغيل الجهاز");
        Add(Kind.Shutdown, "shut down|shutdown|shut down the computer|shutdown the computer|turn off the computer|power off|طفي الجهاز|طفي الكمبيوتر|اطفي الجهاز|اطفئ الجهاز|اطفئ الكمبيوتر|سكر الجهاز|سكر الكمبيوتر");
        Add(Kind.Stop, "stop|stop it|stop now|cancel|cancel that|halt|abort|enough|وقف|اوقف|توقف|ستوب|قف|خلص|بس|الغي|الغاء|كنسل|وقف كل شي");
        Add(Kind.PauseListening, "stop listening|pause listening|mute microphone|go away|وقف الاستماع|لا تسمع|وقف السمع|سكر المايك|اطفي المايك|طفي المايك");
        Add(Kind.Help, "help|what can you do|what can i say|commands|مساعده|ساعدني|شو بتقدر تعمل|شو بتعرف تعمل|شو الاوامر|الاوامر");
        Add(Kind.Yes, "yes|yeah|yep|confirm|do it|go ahead|sure|نعم|اي|ايوه|ايوا|اه|اكيد|اكد|تاكيد|موافق|تمام");
        Add(Kind.No, "no|nope|dont|do not|dont do it|لا|لأ|لا لا|مش موافق|بلاش|ما بدي");

        // Named shortcuts: said by name, pressed as keys.
        foreach (var line in Shortcuts.Table) Add(Kind.Press, line.Phrases, false, line.Keys);
        Add(Kind.Press, "press|hit|press the key|اضغط زر|اضغط مفتاح|اكبس زر", true);
        return [.. all.OrderByDescending(r => r.Phrase.Length)];
    }

    sealed record Tok(string Raw, string Fold);

    static List<Tok> Tokens(string text) =>
        [.. text.Split((char[])[' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(w => new Tok(w, Root(Words.Fold(w)))).Where(t => t.Fold.Length > 0)];

    static readonly HashSet<string> Roots = [.. Rules.Where(r => r.Phrase.Length == 1 && r.Phrase[0].Length > 2 && Words.IsArabic(r.Phrase[0])).Select(r => r.Phrase[0]), "حط", "سمع"];
    /// Everyday forms of a verb: "تفتحلي", "شغللي" and "وتبحث" are "افتح", "شغل" and "وابحث". Only used to recognise commands; what is typed keeps its spelling.
    static string Root(string w)
    {
        if (w.Length < 4 || Roots.Contains(w)) return w;
        if (w[0] == 'و' && Root(w[1..]) is var r && Roots.Contains(r)) return "و" + r;
        foreach (var x in w.EndsWith("لي") || w.EndsWith("لنا") ? (string[])[w, w[..w.LastIndexOf('ل')]] : [w])
        {
            if (Roots.Contains(x)) return x;
            if (x.Length > 3 && x[0] is 'ت') { if (Roots.Contains("ا" + x[1..])) return "ا" + x[1..]; if (Roots.Contains(x[1..])) return x[1..]; }
        }
        return w;
    }

    static bool Starts(List<Tok> t, int at, string[] phrase)
    {
        if (at + phrase.Length > t.Count) return false;
        for (var i = 0; i < phrase.Length; i++) if (t[at + i].Fold != phrase[i]) return false;
        return true;
    }

    static string Join(IEnumerable<Tok> t) => string.Join(' ', t.Select(x => x.Raw));
    static string Trim(string s) => s.Trim().Trim('.', ',', '،', '!', '؟', '?', '"', '“', '”', '«', '»', ':').Trim();

    /// All steps in a sentence. Empty if any part is not understood: half a request is never carried out.
    public static List<Command> Parse(string text)
    {
        var steps = Read(text); if (steps.Count > 0) return steps;
        var first = text.TrimStart().Split(' ')[0]; var fold = Words.Fold(first);                 // "Clicksend", "افتحيوتيوب": two words heard as one
        foreach (var v in (string[])["click", "open", "افتح", "اضغط", "ابحث"])
            if (fold.StartsWith(v) && fold.Length >= v.Length + 3 && first.Length >= v.Length + 3 && fold[v.Length..].TrimEnd('.') is not ("ing" or "ers")) return Read(text.TrimStart().Insert(v.Length, " "));
        return [];
    }

    static List<Command> Read(string text)
    {
        var t = Tokens(text);
        for (var again = true; again && t.Count > 0;)
        {
            again = false;
            foreach (var p in Polite)
            {
                var w = Words.Fold(p).Split(' ');
                if (t.Count > w.Length && Starts(t, 0, w)) { t.RemoveRange(0, w.Length); again = true; }
            }
        }
        while (t.Count > 1 && t[^1].Fold is "please" or "سمحت" or "فضلك") { var two = t[^1].Fold != "please" && t.Count > 2; t.RemoveRange(t.Count - (two ? 2 : 1), two ? 2 : 1); }
        var steps = new List<Command>();
        while (t.Count > 0)
        {
            var typing = Rules.FirstOrDefault(r => Starts(t, 0, r.Phrase))?.Kind == Kind.Type;
            var (end, skip) = NextStep(t, typing);
            var one = Single(t[..end]);
            if (one is null) return [];
            steps.Add(one);
            t = t[(end + skip)..];
        }
        return steps;
    }

    static readonly (string Phrase, string Sound, Command Do)[] Fixed =
        [.. Rules.Where(r => !r.TakesArg && r.Kind is not (Kind.Yes or Kind.No)).Select(r => (string.Join(' ', r.Phrase), r)).Where(x => Words.IsArabic(x.Item1)).Select(x => (x.Item1, Words.Sound(x.Item1), new Command(x.r.Kind, x.r.Fixed))),
         .. ((string[])["سكر النافذه", "اغلق النافذه", "سكر البرنامج"]).Select(p => (p, Words.Sound(p), new Command(Kind.Close)))];
    static readonly string[] Verbs = [.. Rules.Where(r => r.TakesArg && r.Phrase.Length == 1 && r.Phrase[0].Length >= 4 && Words.IsArabic(r.Phrase[0])).Select(r => r.Phrase[0]).Distinct()];

    /// For Arabic that was heard slightly wrong ("سكرى نافيدة"): the one known command that sounds like it, or nothing if two are close.
    /// Yes and no are never guessed.
    public static (List<Command> Steps, string Meant) Near(string text, double least = .68)
    {
        if (!Words.IsArabic(text)) return ([], "");
        var s = Words.Sound(text); var whole = Words.Fold(text); static double Like(string a, string b) => 1 - (double)Words.Distance(a, b) / Math.Max(1, Math.Max(a.Length, b.Length));
        if (s.Length >= 4)
        {
            var hits = Fixed.Where(f => f.Sound.Length >= 4).Select(f => (f, m: Like(s, f.Sound) * .6 + Like(whole, f.Phrase) * .4)).OrderByDescending(x => x.m).ToList();
            var other = hits.FirstOrDefault(x => x.f.Do != hits[0].f.Do).m;
            if (hits[0].m >= least && hits[0].m - other >= .05) return ([hits[0].f.Do], hits[0].f.Phrase);
        }
        var w = text.Split(' ', StringSplitOptions.RemoveEmptyEntries); if (w.Length < 2) return ([], "");
        var first = Words.Fold(w[0]); var verb = Verbs.Where(v => Words.Distance(first, v) == 1).ToList(); if (verb.Count == 0) return ([], "");
        w[0] = verb.OrderBy(v => v.Length).First(); var fixedText = string.Join(' ', w); return (Parse(fixedText), fixedText);
    }

    /// False when a short sentence shares almost nothing with a second reading of the same sound.
    public static bool SameSound(string a, string b)
    {
        string x = Words.Sound(a), y = Words.Sound(b); if (x.Length == 0 || y.Length == 0 || a.Split(' ').Length > 3) return true;
        return 1 - (double)Words.Distance(x, y) / Math.Max(x.Length, y.Length) >= .4;
    }

    /// "Stop" may be guessed freely: stopping by mistake does no harm.
    public static bool SoundsLikeStop(string text)
    {
        if (Parse(text) is [{ Kind: Kind.Stop or Kind.PauseListening }]) return true;
        var w = Words.Fold(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (w.Length == 1 && (w[0] is "top" or "shop" or "chop" or "stops" or "stopp" or "stoop" or "stob" || w[0].Length is 3 or 4 && w[0][0] == 'و' && w[0][2] == 'ف')) return true;      // how a short "stop" or "وقف" is often misread
        return w.Length is > 0 and <= 4 && w.Any(x => x is "stop" || ((string[])["وقف", "اوقف", "توقف", "ستوب"]).Any(v => x[0] == v[0] && Words.Distance(x, v) <= 1));
    }

    // Where the first step ends. "and"/"و" only splits when a command follows, and never inside dictated text.
    static (int end, int skip) NextStep(List<Tok> t, bool typing)
    {
        for (var i = 1; i < t.Count; i++)
        {
            foreach (var c in Then)
            {
                var w = Words.Fold(c).Split(' ');
                if (Starts(t, i, w) && i + w.Length < t.Count && IsCommand(t[(i + w.Length)..])) return (i, w.Length);
            }
            if (typing) continue;
            if (t[i].Fold == "and" && i + 1 < t.Count && IsCommand(t[(i + 1)..])) return (i, 1);
            if (t[i].Fold.Length > 3 && t[i].Fold[0] == 'و')
            {
                var rest = t[i..]; rest[0] = new(t[i].Raw.TrimStart('و'), t[i].Fold[1..]);
                if (IsCommand(rest)) { t[i] = rest[0]; return (i, 0); }
            }
        }
        return (t.Count, 0);
    }

    static bool IsCommand(List<Tok> t) => Rules.Any(r => (r.TakesArg || r.Phrase.Length > 1 || r.Phrase[0].Length > 2) && Starts(t, 0, r.Phrase));

    static Command? Single(List<Tok> t)
    {
        if (Words.Number(Join(t)) is int bare) return new(Kind.Number, "", bare);
        if (t.Count > 1 && NumberWords.Contains(t[0].Fold) && Words.Number(Join(t.Skip(1))) is int named) return new(Kind.Number, "", named);
        if (Play(t) is { } play) return play;
        foreach (var r in Rules)
        {
            if (!Starts(t, 0, r.Phrase)) continue;
            var rest = t[r.Phrase.Length..];
            if (r.TakesArg) { var c = WithArg(r.Kind, rest); if (c is not null) return c; continue; }
            var left = rest.Where(x => !Filler.Contains(x.Fold)).ToList();
            if (left.Count == 0) return new(r.Kind, r.Fixed);
            if (r.Kind is Kind.ScrollDown or Kind.ScrollUp && Words.Number(Join(left.Where(x => x.Fold is not ("times" or "مرات" or "مره")))) is int n) return new(r.Kind, "", Math.Clamp(n, 1, 30));
        }
        return t.Count > 1 && t[^1].Fold is "شوي" or "شويه" or "كمان" or "هلا" or "هلق" ? Single(t[..^1]) : null;
    }

    static readonly string[] OnYouTube = ["على يوتيوب", "ع يوتيوب", "ع اليوتيوب", "على اليوتيوب", "عاليوتيوب", "باليوتيوب", "بيوتيوب", "في يوتيوب", "من يوتيوب", "on youtube", "in youtube", "from youtube"];
    static readonly HashSet<string> Media = [.. "اغنيه اغاني اغنيات فيديو فيديوهات موسيقى مقطع كليب فيلم مسلسل حلقه سوره قران نشيد بودكاست song songs video videos music".Split(' ')];

    /// "شغللي أغنية لفيروز", "حطلي فيروز على يوتيوب", "play Fairuz": looks it up on YouTube.
    static Command? Play(List<Tok> t)
    {
        if (t.Count < 2) return null; var verb = t[0].Fold; var rest = t[1..]; var there = false;
        foreach (var p in OnYouTube) { var w = Words.Fold(p).Split(' '); if (rest.Count > w.Length && Starts(rest, rest.Count - w.Length, w)) { rest = rest[..^w.Length]; there = true; break; } }
        var play = verb is "play" or "شغل" or "حط" or "سمع" or "اسمع" or "سمعني"; var find = verb is "ابحث" or "دور" or "search" or "find" or "افتح" or "open";
        if (find && there && rest.Count > 1 && rest[0].Fold is "عن" or "على" or "for") rest = rest[1..];
        if (!(there && (play || find)) && !(play && (verb == "play" || Media.Contains(rest[0].Fold)))) return null;
        if (rest.All(x => Filler.Contains(x.Fold) || x.Fold is "music" or "video" or "song" or "موسيقى" or "فيديو" or "اغنيه")) return null;      // "play music" is the play button
        return new(Kind.Site, "https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(Trim(Join(rest))));
    }

    static readonly string[] NumberWords = ["number", "رقم", "الرقم"];

    static Command? WithArg(Kind k, List<Tok> rest)
    {
        var arg = Trim(Join(rest)); var fold = Words.Fold(arg);
        switch (k)
        {
            case Kind.Type: return arg.Length == 0 ? null : new(k, Join(rest).Trim().TrimStart(':', '،', ',', ' '));
            case Kind.Click or Kind.DoubleClick or Kind.RightClick:
                if (fold.Length == 0 || fold is "here" or "هون" or "هنا") return new(k);
                var body = NumberWords.Contains(rest[0].Fold) ? Join(rest.Skip(1)) : arg;
                if (Words.Number(body) is int n) return new(k == Kind.Click ? Kind.Number : k, "", n);
                if (k == Kind.Click && Shortcuts.Key(fold) is string key) return new(Kind.Press, key);
                return new(k, StripArticle(arg));
            case Kind.Press: return Shortcuts.Chord(fold) is string chord ? new(k, chord) : null;
            case Kind.Close: return new(k, rest.All(x => Filler.Contains(x.Fold)) ? "" : StripArticle(arg));
            case Kind.Draw: return Shapes.Find(fold) is string shape ? new(k, shape) : null;
            case Kind.Open:
                if (fold.Length == 0) return null;
                if (Sites.Find(fold) is string site) return new(Kind.Site, site);
                return new(k, StripArticle(arg));
            case Kind.SwitchTo when Sites.Find(fold) is string place: return new(Kind.Site, place);
            case Kind.Site: return fold.Length == 0 ? null : new(k, Sites.Find(fold) ?? Sites.Guess(arg));
            default: return fold.Length == 0 ? null : new(k, StripArticle(arg));
        }
    }

    static string StripArticle(string s)
    {
        foreach (var a in (string[])["the ", "a ", "an ", "برنامج ", "تطبيق ", "زر "]) if (s.StartsWith(a, StringComparison.OrdinalIgnoreCase) && s.Length > a.Length) return s[a.Length..];
        return s;
    }
}

public static class Shortcuts
{
    public sealed record Line(string Phrases, string Keys);

    public static readonly Line[] Table =
    [
        new("save|save it|save the file|save the document|احفظ|احفظه|احفظ الملف|حفظ", "ctrl+s"),
        new("save as|save a copy|احفظ باسم|حفظ باسم", "f12"),
        new("undo|undo that|تراجع|ارجع خطوه|رجع خطوه", "ctrl+z"),
        new("redo|اعد الخطوه|عيد الخطوه", "ctrl+y"),
        new("copy|copy it|copy that|copy this|انسخ|انسخه|نسخ", "ctrl+c"),
        new("cut|cut it|قص|قصه", "ctrl+x"),
        new("paste|paste it|paste here|الصق|لصق|الصقه", "ctrl+v"),
        new("select all|select everything|حدد الكل|تحديد الكل|حدد كل شي", "ctrl+a"),
        new("bold|make it bold|غامق|خط غامق|عريض", "ctrl+b"),
        new("italic|make it italic|مايل|خط مايل", "ctrl+i"),
        new("underline|underline it|تحته خط|حط تحته خط", "ctrl+u"),
        new("center the text|center text|وسط النص|حط النص بالنص", "ctrl+e"),
        new("heading one|heading 1|make it a heading|عنوان رئيسي|خليه عنوان", "ctrl+alt+1"),
        new("bullet list|bullets|قايمه نقطيه|نقاط", "ctrl+shift+l"),
        new("new document|new file|new page|new window|مستند جديد|ملف جديد|صفحه جديده|نافذه جديده", "ctrl+n"),
        new("print|print it|اطبع|طباعه", "ctrl+p"),
        new("find in page|find|بحث بالصفحه", "ctrl+f"),
        new("new tab|open a new tab|open new tab|تبويب جديد|افتح تبويب جديد|تاب جديد", "ctrl+t"),
        new("close tab|close the tab|close this tab|سكر التبويب|اغلق التبويب|سكر التاب", "ctrl+w"),
        new("reopen tab|reopen closed tab|رجع التبويب", "ctrl+shift+t"),
        new("next tab|التبويب الثاني|التبويب التالي", "ctrl+tab"),
        new("previous tab|التبويب السابق", "ctrl+shift+tab"),
        new("refresh|reload|refresh the page|حدث الصفحه|تحديث", "f5"),
        new("go back|back|ارجع|ارجع لورا|رجوع", "alt+left"),
        new("go forward|forward|تقدم|روح لقدام", "alt+right"),
        new("full screen|fullscreen|شاشه كامله", "f11"),
        new("zoom in|كبر الصوره|قرب", "ctrl+plus"),
        new("zoom out|صغر الصوره|بعد", "ctrl+minus"),
        new("new layer|طبقه جديده|لاير جديد", "ctrl+shift+alt+n"),
        new("brush|brush tool|فرشاه|الفرشاه", "b"),
        new("eraser|eraser tool|ممحاه|الممحاه", "e"),
        new("move tool|اداه التحريك", "v"),
        new("deselect|شيل التحديد|الغي التحديد", "ctrl+d"),
        new("free transform|transform|تغيير الحجم", "ctrl+t"),
        new("new line|سطر جديد", "enter"),
        new("start menu|open start menu|open the start menu|قايمه ابدا|افتح قايمه ابدا|ابدا", "win"),
        new("send it|send the message|ارسل|ارسلها|ابعتها|ابعت الرساله|ارسل الرساله", "send"),
    ];

    static readonly Dictionary<string, string> Keys = new()
    {
        ["enter"] = "enter", ["return"] = "enter", ["انتر"] = "enter", ["escape"] = "esc", ["esc"] = "esc", ["اسكيب"] = "esc", ["tab"] = "tab", ["تاب"] = "tab", ["space"] = "space", ["spacebar"] = "space", ["مسافه"] = "space", ["سبيس"] = "space",
        ["backspace"] = "backspace", ["باك سبيس"] = "backspace", ["delete"] = "delete", ["ديليت"] = "delete", ["home"] = "home", ["end"] = "end", ["page up"] = "pageup", ["page down"] = "pagedown",
        ["up"] = "up", ["down"] = "down", ["left"] = "left", ["right"] = "right", ["up arrow"] = "up", ["down arrow"] = "down", ["left arrow"] = "left", ["right arrow"] = "right", ["سهم فوق"] = "up", ["سهم تحت"] = "down", ["سهم يمين"] = "right", ["سهم يسار"] = "left",
        ["windows"] = "win", ["windows key"] = "win", ["plus"] = "plus", ["minus"] = "minus"
    };
    static readonly Dictionary<string, string> Mods = new()
    {
        ["control"] = "ctrl", ["ctrl"] = "ctrl", ["كنترول"] = "ctrl", ["alt"] = "alt", ["الت"] = "alt", ["shift"] = "shift", ["شيفت"] = "shift", ["windows"] = "win", ["win"] = "win", ["ويندوز"] = "win"
    };

    public static string? Key(string fold)
    {
        if (Keys.TryGetValue(fold, out var k)) return k;
        if (fold.Length == 1 && char.IsAsciiLetterOrDigit(fold[0])) return fold;
        return fold.Length is 2 or 3 && fold[0] == 'f' && int.TryParse(fold[1..], out var n) && n is >= 1 and <= 12 ? fold : null;
    }

    /// "control shift s" → "ctrl+shift+s"
    public static string? Chord(string fold)
    {
        var w = fold.Replace("+", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList(); var mods = new List<string>();
        while (w.Count > 1 && Mods.TryGetValue(w[0], out var m)) { mods.Add(m); w.RemoveAt(0); }
        return Key(string.Join(' ', w)) is string k ? string.Join('+', mods.Append(k)) : null;
    }
}

public static class Sites
{
    static readonly Dictionary<string, string> Known = new()
    {
        ["youtube"] = "https://www.youtube.com", ["يوتيوب"] = "https://www.youtube.com", ["google"] = "https://www.google.com", ["جوجل"] = "https://www.google.com", ["غوغل"] = "https://www.google.com",
        ["gmail"] = "https://mail.google.com", ["جيميل"] = "https://mail.google.com", ["facebook"] = "https://www.facebook.com", ["فيسبوك"] = "https://www.facebook.com", ["فيس بوك"] = "https://www.facebook.com",
        ["instagram"] = "https://www.instagram.com", ["انستقرام"] = "https://www.instagram.com", ["انستغرام"] = "https://www.instagram.com", ["انستا"] = "https://www.instagram.com", ["tiktok"] = "https://www.tiktok.com", ["تيك توك"] = "https://www.tiktok.com",
        ["twitter"] = "https://x.com", ["تويتر"] = "https://x.com", ["github"] = "https://github.com", ["wikipedia"] = "https://www.wikipedia.org", ["ويكيبيديا"] = "https://www.wikipedia.org", ["amazon"] = "https://www.amazon.com", ["امازون"] = "https://www.amazon.com",
        ["netflix"] = "https://www.netflix.com", ["نتفليكس"] = "https://www.netflix.com", ["canva"] = "https://www.canva.com", ["كانفا"] = "https://www.canva.com", ["google maps"] = "https://maps.google.com", ["خرايط جوجل"] = "https://maps.google.com"
    };

    public static string? Find(string fold) => Known.TryGetValue(fold, out var u) ? u : LooksLikeHost(fold) ? "https://" + fold : null;
    static bool LooksLikeHost(string s) => !s.Contains(' ') && s.Contains('.') && !s.EndsWith(".exe") && Uri.CheckHostName(s) == UriHostNameType.Dns && s.Split('.')[^1].Length >= 2;
    public static string Guess(string arg) => Search(arg);
    public static string Search(string q) => "https://www.google.com/search?q=" + Uri.EscapeDataString(q);
}

/// Pen strokes in a unit square, drawn with the mouse in whatever drawing app is in front.
public static class Shapes
{
    static readonly (string Name, string Words)[] Names =
    [
        ("circle", "circle|دايره"), ("square", "square|box|مربع"), ("rectangle", "rectangle|مستطيل"), ("triangle", "triangle|مثلث"), ("line", "line|straight line|خط"),
        ("star", "star|نجمه"), ("heart", "heart|love heart|قلب"), ("house", "house|home|بيت"), ("smile", "smiley|smiley face|smile|face|وجه|وجه مبتسم|وجه ضاحك")
    ];

    public static string? Find(string fold)
    {
        var s = fold; foreach (var a in (string[])["a ", "an ", "the ", "big ", "small "]) if (s.StartsWith(a)) s = s[a.Length..];
        foreach (var (name, words) in Names) if (words.Split('|').Any(w => s == w || s.StartsWith(w + " "))) return name;
        return null;
    }

    /// "path:10,20 30,40;50,60 70,80" on a 0..1000 square. Empty if it isn't a usable drawing.
    public static (double X, double Y)[][] Path(string text)
    {
        var strokes = new List<(double, double)[]>(); var total = 0;
        foreach (var part in text[5..].Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var points = new List<(double, double)>();
            foreach (var p in part.Split((char[])[' ', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                var xy = p.Split(','); if (xy.Length != 2 || !double.TryParse(xy[0], System.Globalization.CultureInfo.InvariantCulture, out var x) || !double.TryParse(xy[1], System.Globalization.CultureInfo.InvariantCulture, out var y)) return [];
                points.Add((Math.Clamp(x / 1000, 0, 1), Math.Clamp(y / 1000, 0, 1)));
            }
            if (points.Count > 1) strokes.Add([.. points]); total += points.Count; if (total > 1500) break;
        }
        return [.. strokes];
    }

    static (double, double)[] Arc(double cx, double cy, double r, double from, double to, int n = 48) =>
        [.. Enumerable.Range(0, n + 1).Select(i => { var a = (from + (to - from) * i / n) * Math.PI / 180; return (cx + r * Math.Cos(a), cy + r * Math.Sin(a)); })];

    public static (double X, double Y)[][] Strokes(string name) => name switch
    {
        "circle" => [Arc(.5, .5, .48, -90, 274, 72)],
        "square" => [[(.05, .05), (.95, .05), (.95, .95), (.05, .95), (.05, .05)]],
        "rectangle" => [[(0, .2), (1, .2), (1, .8), (0, .8), (0, .2)]],
        "triangle" => [[(.5, .05), (.98, .92), (.02, .92), (.5, .05)]],
        "line" => [[(0, .5), (1, .5)]],
        "star" => [[.. Enumerable.Range(0, 6).Select(i => { var a = (-90 + i * 144) * Math.PI / 180; return (.5 + .5 * Math.Cos(a), .52 + .5 * Math.Sin(a)); })]],
        "heart" => [[.. Enumerable.Range(0, 73).Select(i => { var a = i * 5 * Math.PI / 180; return (.5 + 16 * Math.Pow(Math.Sin(a), 3) / 34, .46 - (13 * Math.Cos(a) - 5 * Math.Cos(2 * a) - 2 * Math.Cos(3 * a) - Math.Cos(4 * a)) / 34); })]],
        "house" => [[(.12, .45), (.12, .97), (.88, .97), (.88, .45), (.12, .45)], [(.03, .47), (.5, .05), (.97, .47)], [(.42, .97), (.42, .67), (.6, .67), (.6, .97)]],
        "smile" => [Arc(.5, .5, .48, -90, 274, 72), Arc(.33, .38, .05, 0, 365, 16), Arc(.67, .38, .05, 0, 365, 16), Arc(.5, .52, .27, 20, 160, 24)],
        _ when name.StartsWith("path:") => Path(name),
        _ => []
    };
}
