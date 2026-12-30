using System.IO;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Windows.Media.SpeechSynthesis;

namespace Ordo.App;

/// Spoken answers with the voices installed in Windows, and three short tones.
public sealed class Voice
{
    WaveOutEvent? _out; int _turn;
    readonly VoiceInformation? _ar = Find("ar"), _en = Find("en");
    static VoiceInformation? Find(string l) { try { return SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.Language.StartsWith(l, StringComparison.OrdinalIgnoreCase)); } catch { return null; } }
    /// Size of the last spoken answer, for the automated tests.
    public long LastBytes { get; private set; }
    public bool HasArabic => _ar is not null;
    /// True while sound is coming out, so the assistant doesn't listen to itself.
    public bool Busy => _out is not null;

    public async Task Speak(Say s, bool arabic)
    {
        Stop(); var turn = _turn; if (_ar is null && Words.IsArabic(s.In(arabic)) && s.Ar == s.En) { await Tone(true); return; }      // an English voice can't read Arabic
        var v = arabic ? _ar ?? _en : _en ?? _ar; if (v is null) { await Tone(true); return; }
        try
        {
            using var y = new SpeechSynthesizer { Voice = v }; y.Options.SpeakingRate = 1.1;
            using var stream = await y.SynthesizeTextToStreamAsync(s.In(v == _ar));
            var m = new MemoryStream(); await stream.AsStreamForRead().CopyToAsync(m); m.Position = 0; LastBytes = m.Length;
            if (turn == _turn) await Play(new WaveFileReader(m).ToSampleProvider(), turn);
        }
        catch (Exception e) { Settings.Log("voice: " + e.Message); }
    }

    public Task Tone(bool up) => Tones(up ? [660, 880] : [520, 390]);
    public Task Tones(params double[] f)
    {
        Stop(); ISampleProvider all = new ConcatenatingSampleProvider(f.Select(x => (ISampleProvider)new SignalGenerator(24000, 1) { Frequency = x, Gain = .12, Type = SignalGeneratorType.Sin }.Take(TimeSpan.FromMilliseconds(85))));
        return Play(all, _turn);
    }

    async Task Play(ISampleProvider p, int turn)
    {
        WaveOutEvent o; var done = new TaskCompletionSource();
        try { o = new WaveOutEvent { DesiredLatency = 120 }; o.PlaybackStopped += (_, _) => done.TrySetResult(); o.Init(p); if (turn != _turn) { o.Dispose(); return; } _out = o; o.Play(); }
        catch (Exception e) { _out = null; Settings.Log("sound: " + e.Message); return; }       // no speakers: the text still shows
        await Task.WhenAny(done.Task, Task.Delay(20000));
        if (ReferenceEquals(_out, o)) _out = null; try { o.Dispose(); } catch { }
    }

    public void Stop() { _turn++; var o = _out; _out = null; try { o?.Stop(); } catch { } }
}
