using System.IO;
using Whisper.net;

namespace Ordo.App;

/// Speech to text on this computer. Nothing is sent anywhere and no audio is written to disk.
/// A small model answers first; the larger one is only asked when exact wording matters.
public sealed class Ears(string models)
{
    public const string Hint = "Open Word. Type hello. Click File.", HintAr = "افتح وورد. افتح الحاسبة. اكتب مرحبا. اضغط على ملف. اظهر الأرقام. صغر النافذة. وطي الصوت";
    WhisperFactory? _main, _fast; readonly SemaphoreSlim _gate = new(1), _loading = new(1);
    readonly int _threads = Math.Clamp(Environment.ProcessorCount - 1, 2, 8);

    public async Task Load()
    {
        await _loading.WaitAsync();
        try
        {
            _fast ??= await Task.Run(() => WhisperFactory.FromPath(Path.Combine(models, "fast.bin")));
            _main ??= await Task.Run(() => WhisperFactory.FromPath(Path.Combine(models, "main.bin")));
        }
        finally { _loading.Release(); }
    }

    /// The latest reading while spotting, for the tests.
    public string Last { get; private set; } = "";

    static float[] Level(float[] audio)
    {
        var a = new float[Math.Max(audio.Length + 4800, 19200)]; var gain = Math.Min(8f, .7f / Math.Max(.02f, audio.Max(Math.Abs)));
        for (var i = 0; i < audio.Length; i++) a[i] = audio[i] * gain; return a;
    }
    /// Under 0.7 s of voice: too little to give hints with, or a hint comes back instead of what was said.
    static bool Brief(float[] a)
    {
        var e = Enumerable.Range(0, a.Length / 320).Select(i => { double s = 0; for (var j = 0; j < 320; j++) s += a[i * 320 + j] * a[i * 320 + j]; return Math.Sqrt(s / 320); }).ToArray(); if (e.Length == 0) return true;
        var bar = e.Max() * .12; int from = Array.FindIndex(e, x => x > bar), to = Array.FindLastIndex(e, x => x > bar); return (to - from) * 20 < 700;
    }
    /// The encoder only looks at the seconds there are, not at a full half minute.
    static int Context(float[] a, int least) => Math.Clamp((int)(a.Length / 16000.0 * 50) + 96, least, 1500);

    WhisperProcessor Make(bool fast, float[] a, string lang, string hint, int least) =>
        (fast ? _fast! : _main!).CreateBuilder().WithThreads(_threads).WithNoContext().WithSingleSegment().WithTemperatureInc(0).WithProbabilities().WithMaxTokensPerSegment(60).WithAudioContextSize(Context(a, least)).WithPrompt(hint).WithLanguage(lang).Build();

    static async Task<(string text, float sure)> Read(WhisperProcessor p, float[] a, CancellationToken ct)
    {
        var text = ""; var sure = 0f; ct.ThrowIfCancellationRequested(); await foreach (var s in p.ProcessAsync(a, CancellationToken.None))      // a reading takes a second or two and is let finish: breaking one off isn't safe
             if (s.NoSpeechProbability < .85f) { text += s.Text; sure = s.Probability; }
        return (text.Trim(), sure);
    }

    public async Task<(string text, float sure)> Run(bool fast, float[] a, string lang, string hint, int least, CancellationToken ct) { await using var p = Make(fast, a, lang, hint, least); return await Read(p, a, ct); }

    /// Reads the same sound as both languages. That is quicker than asking the model which one it was,
    /// and a reading in the wrong language rarely makes a command.
    public async Task<(string text, string lang)> Quick(float[] a, Func<string, bool> plain, CancellationToken ct)
    {
        var (ar, arSure) = await Run(true, a, "ar", "", 384, ct); var (en, enSure) = await Run(true, a, "en", "", 384, ct); bool arOk = plain(ar), enOk = plain(en);
        return arOk != enOk ? arOk ? (ar, "ar") : (en, "en") : arSure >= enSure - .04f ? (ar, "ar") : (en, "en");
    }

    /// <param name="plain">Says whether a first reading is a complete command that needs no closer listening.</param>
    public async Task<string> Hear(float[] audio, string speech, Func<string, bool> plain, Func<string, bool> known, CancellationToken ct = default)
    {
        await Load(); await _gate.WaitAsync(ct);
        try
        {
            return await Task.Run(async () =>
            {
                var a = Level(audio); string quick, lang = speech;
                if (speech == "auto") (quick, lang) = await Quick(a, plain, ct); else quick = (await Run(true, a, lang, "", 384, ct)).text;
                ct.ThrowIfCancellationRequested(); if (plain(quick)) return quick;
                var full = (await Run(false, a, lang, Brief(audio) ? "" : lang == "ar" ? HintAr : Hint, 512, ct)).text;
                if (speech == "auto" && !known(full))                                     // perhaps it was the other language after all
                {
                    ct.ThrowIfCancellationRequested(); var l = lang == "ar" ? "en" : "ar"; var other = (await Run(false, a, l, Brief(audio) ? "" : l == "ar" ? HintAr : Hint, 512, ct)).text;
                    if (known(other) && (l == "en" || Parser.SameSound(other, (await Run(true, a, "ar", "", 384, ct)).text))) return other;
                }
                return lang == "ar" && !Parser.SameSound(full, quick) ? quick : full;                // short unclear sounds can come back as one of the hints
            }, ct);
        }
        finally { _gate.Release(); }
    }

    /// Quick look for a few known words (the wake phrase, "stop"): tries English, then Arabic.
    /// <param name="twice">Lets the larger model have a second listen when the small one didn't find it.</param>
    public async Task<string?> Spot(float[] audio, string speech, string hint, string hintAr, Func<string, bool> wanted, bool twice = false)
    {
        await Load(); await _gate.WaitAsync();
        try
        {
            return await Task.Run(async () =>
            {
                var a = Level(audio);
                foreach (var fast in twice ? (bool[])[true, false] : [true]) foreach (var l in speech == "ar" ? (string[])["ar", "en"] : speech == "en" ? ["en"] : ["en", "ar"]) { var (t, _) = await Run(fast, a, l, l == "ar" ? hintAr : hint, 384, default); Last = t; if (wanted(t)) return t; }
                return null;
            });
        }
        finally { _gate.Release(); }
    }
}
