using System.Text;

namespace Ordo;

/// A sentence the assistant shows or speaks, in both languages.
public sealed record Say(string Ar, string En)
{
    public string In(bool arabic) => arabic ? Ar : En;
}

public static class Words
{
    public static bool IsArabic(string s) => s.Any(c => c is >= '\u0600' and <= '\u06FF');

    /// Folds spelling variants so "إفتح", "أفتح" and "افتح" compare equal, and "Open," equals "open".
    public static string Fold(string s)
    {
        var b = new StringBuilder(s.Length);
        foreach (var c in s.ToLowerInvariant())
        {
            switch (c)
            {
                case 'أ' or 'إ' or 'آ' or 'ٱ': b.Append('ا'); break;
                case 'ى': b.Append('ي'); break;
                case 'ة': b.Append('ه'); break;
                case 'ؤ': b.Append('و'); break;
                case 'ئ': b.Append('ي'); break;
                case 'ـ': break;
                case >= '\u064B' and <= '\u0652': break;                       // tashkeel
                case >= '٠' and <= '٩': b.Append((char)('0' + (c - '٠'))); break;
                case '\'' or '’': break;
                default: b.Append(char.IsLetterOrDigit(c) || c is '.' or '+' ? c : ' '); break;
            }
        }
        return string.Join(' ', b.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.Trim('.')).Where(w => w.Length > 0));
    }

    public static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var last = row[0]; row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var up = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), last + (a[i - 1] == b[j - 1] ? 0 : 1));
                last = up;
            }
        }
        return row[b.Length];
    }

    /// 0..1: how well a spoken name fits a name on screen or in the Start menu.
    public static double Match(string spoken, string name)
    {
        var s = Fold(spoken); var n = Fold(name);
        if (s.Length == 0 || n.Length == 0) return 0;
        if (s == n) return 1;
        var sw = s.Split(' '); var nw = n.Split(' ');
        if (nw.Length >= sw.Length && Enumerable.Range(0, nw.Length - sw.Length + 1).Any(i => nw.Skip(i).Take(sw.Length).SequenceEqual(sw)))
            return .7 + .25 * s.Length / n.Length;
        if (s.Length >= 4 && n.StartsWith(s)) return .7;
        var d = 1 - (double)Distance(s, n) / Math.Max(s.Length, n.Length);
        return d >= .72 ? d * .85 : 0;
    }

    /// How a phrase sounds, roughly: consonants only, with easily confused Arabic letters merged. Speech models mostly get vowels and pairs like ض/ذ wrong.
    public static string Sound(string s)
    {
        var b = new StringBuilder();
        foreach (var raw in Fold(s).Split(' '))
        {
            var w = raw.Length > 4 && raw.StartsWith("ال") ? raw[2..] : raw; if (w.Length > 2 && w[^1] == 'ه') w = w[..^1];
            foreach (var c in w)
            {
                var m = c switch { 'ا' or 'و' or 'ي' or 'ع' or 'ء' => '\0', 'ث' or 'ص' => 'س', 'ط' => 'ت', 'ض' or 'ذ' or 'ظ' => 'د', 'ق' => 'ك', 'خ' or 'ه' => 'ح', _ => c };
                if (m != '\0' && (b.Length == 0 || b[^1] != m)) b.Append(m);
            }
        }
        return b.ToString();
    }

    static readonly Dictionary<string, int> Numbers = new()
    {
        ["zero"] = 0, ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10,
        ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13, ["fourteen"] = 14, ["fifteen"] = 15, ["sixteen"] = 16, ["seventeen"] = 17, ["eighteen"] = 18, ["nineteen"] = 19,
        ["twenty"] = 20, ["thirty"] = 30, ["forty"] = 40, ["fifty"] = 50, ["sixty"] = 60, ["seventy"] = 70, ["eighty"] = 80, ["ninety"] = 90,
        ["صفر"] = 0, ["واحد"] = 1, ["وحده"] = 1, ["اثنين"] = 2, ["اتنين"] = 2, ["تنين"] = 2, ["ثلاثه"] = 3, ["تلاته"] = 3, ["ثلاث"] = 3, ["اربعه"] = 4, ["اربع"] = 4, ["خمسه"] = 5, ["خمس"] = 5,
        ["سته"] = 6, ["ست"] = 6, ["سبعه"] = 7, ["سبع"] = 7, ["ثمانيه"] = 8, ["تمانيه"] = 8, ["ثمان"] = 8, ["تسعه"] = 9, ["تسع"] = 9, ["عشره"] = 10, ["عشر"] = 10,
        ["احدعش"] = 11, ["اثنعش"] = 12, ["عشرين"] = 20, ["ثلاثين"] = 30, ["تلاتين"] = 30, ["اربعين"] = 40, ["خمسين"] = 50, ["ستين"] = 60, ["سبعين"] = 70, ["ثمانين"] = 80, ["تمانين"] = 80, ["تسعين"] = 90
    };

    /// Reads "12", "twenty five" or "خمسه وعشرين". Null unless the whole text is a number.
    public static int? Number(string text)
    {
        var total = 0; var any = false;
        foreach (var raw in Fold(text).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var w = raw;
            if (any && w is "و" or "and") continue;
            if (any && w.Length > 2 && w[0] == 'و' && Numbers.ContainsKey(w[1..])) w = w[1..];
            if (int.TryParse(w, out var n) && n is >= 0 and < 10000) total += n;
            else if (Numbers.TryGetValue(w, out n)) total += n;
            else return null;
            any = true;
        }
        return any ? total : null;
    }
}
