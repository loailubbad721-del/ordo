using System.IO;
using Whisper.net;

namespace Ordo.App;

/// Speech to text on this computer. Nothing is sent anywhere and no audio is written to disk.
public sealed class Ears(string models)
{
    const string Hint = "Open Word. Open Paint. Type hello. Click File. Show numbers. افتح وورد. افتح الرسام. اكتب مرحبا. اضغط على ملف. اظهر الأرقام.";
    WhisperFactory? _main, _fast; readonly SemaphoreSlim _mainGate = new(1), _fastGate = new(1), _loading = new(1);
    readonly int _threads = Math.Clamp(Environment.ProcessorCount - 1, 2, 8);
    public bool Ready => _main is not null;

    public async Task Load(bool fast)
    {
        await _loading.WaitAsync();
        try
        {
            if (_main is null) _main = await Task.Run(() => WhisperFactory.FromPath(Path.Combine(models, "main.bin")));
            if (fast && _fast is null) _fast = await Task.Run(() => WhisperFactory.FromPath(Path.Combine(models, "fast.bin")));
        }
        finally { _loading.Release(); }
    }

    async Task<(string text, string lang)> Run(WhisperFactory f, SemaphoreSlim gate, float[] audio, string lang, string hint, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            var a = new float[Math.Max(audio.Length + 4800, 19200)]; var peak = Math.Max(.02f, audio.Max(Math.Abs)); var gain = Math.Min(8f, .7f / peak);
            for (var i = 0; i < audio.Length; i++) a[i] = audio[i] * gain;
            var context = Math.Clamp((int)(a.Length / 16000.0 * 50) + 96, 512, 1500);     // the encoder only looks at the seconds there are
            var b = f.CreateBuilder().WithThreads(_threads).WithNoContext().WithSingleSegment().WithAudioContextSize(context).WithPrompt(hint);
            b = lang == "auto" ? b.WithLanguageDetection() : b.WithLanguage(lang);
            await using var p = b.Build(); var text = ""; var got = lang;
            await foreach (var s in p.ProcessAsync(a, ct)) { if (s.NoSpeechProbability < .85f) text += s.Text; got = s.Language; }
            return (text.Trim(), got);
        }
        finally { gate.Release(); }
    }

    public async Task<string> Hear(float[] audio, string speech, CancellationToken ct = default)
    {
        await Load(false);
        return await Task.Run(async () =>
        {
            var (t, l) = await Run(_main!, _mainGate, audio, speech, Hint, ct);
            if (speech == "auto" && l is not ("ar" or "en")) (t, _) = await Run(_main!, _mainGate, audio, "ar", Hint, ct);
            return t;
        }, ct);
    }

    /// Quick look for a few known words (the wake phrase, "stop"): tries English, then Arabic.
    public async Task<string?> Spot(float[] audio, string speech, string hint, Func<string, bool> wanted)
    {
        await Load(true);
        return await Task.Run(async () =>
        {
            foreach (var l in speech == "ar" ? (string[])["ar", "en"] : speech == "en" ? ["en"] : ["en", "ar"])
            {
                var (t, _) = await Run(_fast!, _fastGate, audio, l, hint, default);
                if (wanted(t)) return t;
            }
            return null;
        });
    }
}
