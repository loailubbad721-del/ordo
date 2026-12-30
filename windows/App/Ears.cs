using System.IO;
using Whisper.net;

namespace Ordo.App;

/// Speech to text on this computer. Nothing is sent anywhere and no audio is written to disk.
/// A small model answers first; the larger one is only asked when exact wording matters.
public sealed class Ears(string models)
{
    public const string Hint = "Open Word. Open Paint. Type hello. Click File. Show numbers. Maximize.", HintAr = "افتح وورد. افتح الرسام. افتح الحاسبة. افتح المفكرة. افتح كروم. اكتب مرحبا. اضغط على ملف. اظهر الأرقام. اظهر الشبكة. صغر النافذة. سكر النافذة. ابحث عن مطعم. ارسم دائرة. احفظ الملف. وقف. نعم. لا.";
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

    static float[] Level(float[] audio)
    {
        var a = new float[Math.Max(audio.Length + 4800, 19200)]; var gain = Math.Min(8f, .7f / Math.Max(.02f, audio.Max(Math.Abs)));
        for (var i = 0; i < audio.Length; i++) a[i] = audio[i] * gain; return a;
    }
    /// The encoder only looks at the seconds there are, not at a full half minute.
    static int Context(float[] a, int least) => Math.Clamp((int)(a.Length / 16000.0 * 50) + 96, least, 1500);

    WhisperProcessor Make(bool fast, float[] a, string lang, string hint, int least) =>
        (fast ? _fast! : _main!).CreateBuilder().WithThreads(_threads).WithNoContext().WithSingleSegment().WithTemperatureInc(0).WithProbabilities().WithMaxTokensPerSegment(60).WithAudioContextSize(Context(a, least)).WithPrompt(hint).WithLanguage(lang).Build();

    static async Task<(string text, float sure)> Read(WhisperProcessor p, float[] a, CancellationToken ct)
    {
        var text = ""; var sure = 0f; await foreach (var s in p.ProcessAsync(a, ct)) if (s.NoSpeechProbability < .85f) { text += s.Text; sure = s.Probability; }
        return (text.Trim(), sure);
    }

    public async Task<(string text, float sure)> Run(bool fast, float[] a, string lang, string hint, int least, CancellationToken ct) { await using var p = Make(fast, a, lang, hint, least); return await Read(p, a, ct); }

    /// Reads as English first, then asks the same model which language it was: once it has run, that question is quick.
    public async Task<(string text, string lang, float sure)> Quick(float[] a, CancellationToken ct)
    {
        await using var p = Make(true, a, "en", Hint, 512); var (en, _) = await Read(p, a, ct); var (l, sure) = p.DetectLanguageWithProbability(a, (string[])["ar", "en"]);
        return l == "ar" ? ((await Run(true, a, "ar", HintAr, 512, ct)).text, "ar", sure) : (en, "en", sure);
    }

    /// <param name="plain">Says whether a first reading is a complete command that needs no closer listening.</param>
    public async Task<string> Hear(float[] audio, string speech, Func<string, bool> plain, CancellationToken ct = default)
    {
        await Load(); await _gate.WaitAsync(ct);
        try
        {
            return await Task.Run(async () =>
            {
                var a = Level(audio); string quick, lang = speech;
                if (speech == "auto") (quick, lang, _) = await Quick(a, ct); else quick = (await Run(true, a, lang, lang == "ar" ? HintAr : Hint, 512, ct)).text;
                ct.ThrowIfCancellationRequested(); if (plain(quick)) return quick;
                return (await Run(false, a, lang, lang == "ar" ? HintAr : Hint, 512, ct)).text;
            }, ct);
        }
        finally { _gate.Release(); }
    }

    /// Quick look for a few known words (the wake phrase, "stop"): tries English, then Arabic.
    public async Task<string?> Spot(float[] audio, string speech, string hint, Func<string, bool> wanted)
    {
        await Load(); await _gate.WaitAsync();
        try
        {
            return await Task.Run(async () =>
            {
                var a = Level(audio);
                foreach (var l in speech == "ar" ? (string[])["ar", "en"] : speech == "en" ? ["en"] : ["en", "ar"]) { var (t, _) = await Run(true, a, l, hint, 384, default); if (wanted(t)) return t; }
                return null;
            });
        }
        finally { _gate.Release(); }
    }
}
