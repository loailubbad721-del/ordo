namespace Ordo;

/// Finds the wake phrase at the start of what was heard. Small models misspell names, so near-misses count.
public sealed class Wake
{
    static readonly HashSet<string> Calls = ["hey", "hay", "hi", "he", "a", "ok", "okay", "hello", "yo", "ya", "يا", "هي", "هاي", "هيه", "هلو", "اي", "ايه", "هيي"];
    static readonly string[] Watan = ["watan", "wattan", "watten", "vatan", "wotan", "watson", "waton", "whatan", "watton", "wathan", "watin", "uatan", "وطن", "واطن", "وتن", "واتن", "وطان", "واتان", "الوطن"];
    static readonly string[][] Split = [["what", "an"], ["what", "on"], ["what", "ann"], ["what", "and"], ["wat", "an"], ["wa", "tan"], ["wot", "an"], ["what", "than"], ["وا", "تان"]];

    readonly string[] _name; readonly bool _watan;

    public Wake(string phrase = "Hey Watan")
    {
        var w = Words.Fold(phrase).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (w.Count > 1 && Calls.Contains(w[0])) w.RemoveAt(0);
        _name = [.. w]; _watan = _name.Length == 1 && _name[0] is "watan" or "وطن";
    }

    static bool Near(string a, string b) => a == b || (b.Length >= 4 && Words.Distance(a, b) <= (b.Length >= 7 ? 2 : 1));

    /// Null when the phrase isn't there; otherwise whatever followed it ("Hey Watan, open Word" → "open Word").
    public string? After(string heard)
    {
        var raw = heard.Split((char[])[' ', '\n'], StringSplitOptions.RemoveEmptyEntries).Where(x => Words.Fold(x).Length > 0).ToArray();
        var t = raw.Select(Words.Fold).ToArray();
        // The greeting is required: the bare word turns up in ordinary Arabic speech.
        for (var i = 0; i < Math.Min(3, t.Length); i++)
        {
            if (!Calls.Contains(t[i])) continue;
            var n = Name(t, i + 1);
            if (n > 0) return string.Join(' ', raw.Skip(i + 1 + n)).Trim(' ', ',', '،', '.', '!', '؟', '?');
        }
        if (_watan && t.Length > 0 && (t[0] is "يوطن" or "ياوطن" or "هيوطن" or "هاوطن" || (t[0].Length is >= 6 and <= 9 && ((string[])["heywatan", "haywatan", "hewatan", "هايوطن"]).Any(j => Near(t[0], j)))))
            return string.Join(' ', raw.Skip(1)).Trim(' ', ',', '،', '.', '!');
        return null;
    }

    int Name(string[] t, int at)
    {
        if (_watan)
        {
            if (at < t.Length && Watan.Contains(t[at])) return 1;
            return at + 1 < t.Length && Split.Any(s => t[at] == s[0] && t[at + 1] == s[1]) ? 2 : 0;
        }
        if (_name.Length == 0 || at + _name.Length > t.Length) return 0;
        for (var i = 0; i < _name.Length; i++) if (!Near(t[at + i], _name[i])) return 0;
        return _name.Length;
    }
}

/// What Whisper tends to invent out of silence or noise.
public static class Noise
{
    static readonly HashSet<string> Invented = [.. "you|thank you|thanks for watching|thank you for watching|bye|bye bye|please subscribe|subscribe|شكرا|شكرا لكم|شكرا على المشاهده|ترجمه نانسي قنقر|اشتركوا في القناه|السلام عليكم|موسيقي|music|applause|blank audio".Split('|')];
    public static bool Is(string text)
    {
        var f = Words.Fold(text);
        if (f.Length == 0 || Invented.Contains(f)) return true;
        var w = f.Split(' ');
        return w.Length >= 6 && w.Distinct().Count() <= 2;        // stuck in a loop
    }
}
