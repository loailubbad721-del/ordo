using System.IO.Pipes;
using NAudio.Wave;

namespace Ordo.App;

public interface IMic { event Action<float[]>? Heard; event Action<string>? Failed; bool Open { get; } void Start(); void Stop(); }

/// The default microphone. Really closed when not listening, so Windows' own microphone sign goes out too.
public sealed class WaveMic : IMic
{
    WaveInEvent? _in; readonly List<float> _rest = [];
    public event Action<float[]>? Heard; public event Action<string>? Failed;
    public bool Open => _in is not null;

    public void Start()
    {
        if (_in is not null) return;
        try
        {
            if (WaveInEvent.DeviceCount == 0) { Failed?.Invoke("no-device"); return; }
            var w = new WaveInEvent { WaveFormat = new(Vad.Rate, 16, 1), BufferMilliseconds = 40, NumberOfBuffers = 4 };
            w.DataAvailable += (_, e) => { if (ReferenceEquals(w, _in)) Cut(e.Buffer, e.BytesRecorded); };
            w.RecordingStopped += (_, e) => { if (e.Exception is not null && ReferenceEquals(w, _in)) { _in = null; Failed?.Invoke(e.Exception.Message); } };
            _rest.Clear(); _in = w; w.StartRecording();
        }
        catch (Exception e) { _in = null; Failed?.Invoke(e.Message); }
    }

    void Cut(byte[] b, int n)
    {
        for (var i = 0; i + 1 < n; i += 2) _rest.Add(BitConverter.ToInt16(b, i) / 32768f);
        while (_rest.Count >= Vad.Frame) { var f = _rest.GetRange(0, Vad.Frame).ToArray(); _rest.RemoveRange(0, Vad.Frame); Heard?.Invoke(f); }
    }

    public void Stop() { var w = _in; _in = null; if (w is null) return; try { w.StopRecording(); w.Dispose(); } catch { } }
}

/// For automated tests only (--test-mic): reads 16 kHz PCM from a pipe where a microphone would be.
public sealed class PipeMic(string name) : IMic
{
    public event Action<float[]>? Heard; public event Action<string>? Failed { add { } remove { } }
    volatile bool _open, _running; public bool Open => _open;
    public void Stop() => _open = false;
    public void Start()
    {
        _open = true; if (_running) return; _running = true;
        new Thread(() =>
        {
            while (true)
            {
                try
                {
                    using var p = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly); p.WaitForConnection();
                    var b = new byte[Vad.Frame * 2]; while (true) { p.ReadExactly(b); if (!_open) continue; var f = new float[Vad.Frame]; for (var i = 0; i < f.Length; i++) f[i] = BitConverter.ToInt16(b, i * 2) / 32768f; Heard?.Invoke(f); }
                }
                catch (Exception e) when (e is System.IO.IOException or System.IO.EndOfStreamException) { }
            }
        }) { IsBackground = true }.Start();
    }
}
