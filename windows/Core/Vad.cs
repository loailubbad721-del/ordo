namespace Ordo;

/// Cuts a 16 kHz stream into utterances by loudness against a moving noise floor.
public sealed class Vad
{
    public const int Rate = 16000, Frame = 320;                   // 20 ms
    readonly List<float> _speech = []; readonly Queue<float[]> _before = new(); readonly Queue<double> _last = new();
    double _floor = .0015; int _loud, _quiet, _voiced; bool _on;

    /// Silence that ends an utterance. Shorter while waiting for "stop".
    public int EndMs { get; set; } = 650;
    public int MaxMs { get; set; } = 12000;
    public bool Speaking => _on;
    public double Level { get; private set; }

    public void Reset() { _speech.Clear(); _before.Clear(); _last.Clear(); _loud = _quiet = _voiced = 0; _on = false; }

    /// Feed one frame; returns a finished utterance or null.
    public float[]? Push(float[] f)
    {
        double e = 0; foreach (var v in f) e += v * v; e = Math.Sqrt(e / f.Length); Level = e;
        var start = Math.Max(_floor * 3, .004); var keep = Math.Max(_floor * 1.8, .0026);
        if (!_on)
        {
            _floor = e < _floor ? _floor * .8 + e * .2 : Math.Min(_floor * 1.01 + 1e-6, .05);
            _before.Enqueue(f); while (_before.Count > 25) _before.Dequeue();
            _loud = e > start ? _loud + 1 : Math.Max(0, _loud - 1);
            if (_loud < 4) return null;
            _on = true; _quiet = 0; _voiced = _loud; _speech.Clear(); foreach (var b in _before) _speech.AddRange(b); _before.Clear(); _loud = 0;
            return null;
        }
        _speech.AddRange(f);
        // Speech dips every second or so. A level that never dips is a fan or traffic: that is the new floor.
        _last.Enqueue(e); if (_last.Count > 60) { _last.Dequeue(); var least = _last.Min(); if (least * 1.8 > keep) { _floor = Math.Min(least, .05); keep = _floor * 1.8; } }
        if (e > keep) { _quiet = 0; _voiced++; } else _quiet++;
        if (_quiet * 20 < EndMs && _speech.Count / (Rate / 1000) < MaxMs) return null;
        var done = _voiced * 20 >= 160 ? _speech.ToArray() : null; Reset(); return done;
    }
}
