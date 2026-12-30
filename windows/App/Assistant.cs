using System.Threading.Channels;
using System.Windows.Threading;

namespace Ordo.App;

public enum State { Paused, Idle, Waiting, Listening, Thinking, Working, Asking }

/// The whole conversation: when the microphone is open, what was heard, asking before risky steps, and stopping.
/// Everything here runs on the UI thread; slow work is awaited, so Stop always gets through.
public sealed class Assistant
{
    readonly Settings S; readonly IMic _mic; readonly Ears _ears; readonly Voice _voice; readonly Hands _hands; readonly Marks _marks; readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
    readonly Vad _vad = new(); readonly Channel<(float[] audio, State then, int turn)> _heard = Channel.CreateUnbounded<(float[], State, int)>();
    CancellationTokenSource? _work; CancellationTokenSource _hearing = new(); TaskCompletionSource<bool>? _answer; long _deadline, _deaf; int _turn; bool _arabic; volatile State _state = State.Idle;

    public State State => _state;
    public Say Line { get; private set; } = new("", "");
    public bool Arabic => _arabic;
    public bool MicOpen => _mic.Open;
    public bool Controlling { get; private set; }
    public double Level => _vad.Level;
    public bool Paused { get; private set; }
    public readonly List<(DateTime at, string heard, string did)> Recent = [];
    public event Action? Changed;

    public Assistant(Settings s, IMic mic, Ears ears, Voice voice, Hands hands, Marks marks)
    {
        S = s; _mic = mic; _ears = ears; _voice = voice; _hands = hands; _marks = marks; _arabic = s.Arabic;
        mic.Heard += Frame;
        mic.Failed += m => _ui.InvokeAsync(() => { Settings.Log("microphone: " + m); Tell(new("المايكروفون مش شغّال. تأكد إنه موصول ومسموح بإعدادات ويندوز.", "The microphone isn't working. Check that it's plugged in and allowed in Windows settings.")); Rest(); });
        s.Changed += () => _ui.InvokeAsync(() => { if (_state is State.Idle or State.Waiting) Rest(); Changed?.Invoke(); });
        _ = Consume();
    }

    void Set(State s) { _state = s; Changed?.Invoke(); }
    void Show(Say line) { Line = line; Changed?.Invoke(); }
    void Tell(Say line) { Show(line); if (S.Speak) _ = _voice.Speak(line, _arabic); }
    static long Now => Environment.TickCount64;

    /// Back to the quiet state. The microphone stays open only if the wake phrase needs it.
    void Rest()
    {
        if (Paused || !S.Mic || !S.WakeOn) _mic.Stop(); else if (!_mic.Open) { _vad.Reset(); _mic.Start(); }
        Set(Paused ? State.Paused : S.WakeOn && S.Mic ? State.Waiting : State.Idle);
        if (S.WakeOn && S.Mic) _ = Guarded(() => _ears.Load());
    }
    public void Start() { Rest(); if (S.Mic) _ = Guarded(() => _ears.Load()); }

    // ---- microphone thread ----
    void Frame(float[] f)
    {
        var st = _state;
        if (_voice.Busy) { _deaf = Now + 220; if (st == State.Listening) _deadline = Now + 7000; }
        if (Now < _deaf) { _vad.Reset(); return; }
        _vad.EndMs = st switch { State.Listening => 700, State.Waiting => 520, _ => 380 };
        var u = _vad.Push(f);
        if (u is not null) _heard.Writer.TryWrite((u, st, _turn));
        else if (st == State.Listening && !_vad.Speaking && Now > _deadline) _ui.InvokeAsync(() => { if (_state == State.Listening && Now > _deadline) { _marks.Clear(); Rest(); } });
    }

    async Task Consume()
    {
        await foreach (var (audio, then, turn) in _heard.Reader.ReadAllAsync())
            await Guarded(() => then switch
            {
                State.Waiting => WakeUp(audio), State.Listening => Understand(audio, turn), State.Asking => Reply(audio), State.Working or State.Thinking => MaybeStop(audio), _ => Task.CompletedTask
            });
    }

    async Task Guarded(Func<Task> f)
    {
        try { await f(); }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            Settings.Log(e.ToString()); Show(new("صار خطأ، جرّب كمان مرة.", "Something went wrong. Please try again.")); if (_state is State.Thinking) Rest();
        }
    }

    // ---- what the user can do ----

    /// The global shortcut, the floating microphone and the tray all come here.
    public void Listen()
    {
        if (_state is State.Working or State.Asking) { StopAll(); return; }
        if (!S.Mic) { Show(new("المايكروفون مسكّر. اسمح فيه من أيقونة ORDO جنب الساعة.", "The microphone is off. Allow it from the ORDO icon by the clock.")); return; }
        if (Paused) { Show(new("الاستماع موقّف. شغّله من أيقونة ORDO جنب الساعة.", "Listening is paused. Resume it from the ORDO icon by the clock.")); return; }
        _voice.Stop(); OpenEars(new("عم بسمعك", "I'm listening")); _ = _voice.Tone(true);
    }

    void Forget() { _hearing.Cancel(); _hearing = new(); }

    void OpenEars(Say line)
    {
        _turn++; Forget(); _vad.Reset(); _deadline = Now + 7000; Line = line; Set(State.Listening); if (!_mic.Open) _mic.Start(); Changed?.Invoke();
        _ = Guarded(() => _ears.Load());
    }

    /// Ends everything now: the running step, a pending question, speech, and any key or button held down.
    public void StopAll(bool quiet = false)
    {
        _turn++; Forget(); var busy = _work is not null || _answer is not null; _work?.Cancel(); _answer?.TrySetResult(false); _voice.Stop(); Keys.Release(); Hands.AbortPower(); _marks.Clear(); Controlling = false;
        if (!quiet) { Line = new("وقّفت", "Stopped"); if (busy) _ = _voice.Tone(false); }
        Rest();
    }

    public void Pause(bool on)
    {
        Paused = on; StopAll(true); Line = on ? new("الاستماع موقّف", "Listening is paused") : new("", ""); Changed?.Invoke();
    }

    /// Takes both permissions back at once. They can only be given again by hand.
    public void Revoke() { S.Mic = S.Control = false; StopAll(true); _mic.Stop(); S.Save(); Show(new("سكّرت المايكروفون والتحكم", "Microphone and control are off")); }
    public void Allow(bool? mic = null, bool? control = null)
    {
        if (mic is { } m) { S.Mic = m; if (!m) { StopAll(true); _mic.Stop(); } else _ = Guarded(() => _ears.Load()); }
        if (control is { } c) { S.Control = c; if (!c && _work is not null) StopAll(true); }
        S.Save(); Rest();
    }
    public void Answer(bool yes) => _answer?.TrySetResult(yes);

    // ---- what was heard ----

    Task<string> Hear(float[] audio) => _ears.Hear(audio, S.Speech, t => _hands.Plain(Parser.Parse(new Wake(S.WakePhrase).After(t) ?? t)), _hearing.Token);

    async Task WakeUp(float[] audio)
    {
        if (_state != State.Waiting) return; var turn = _turn; var wake = new Wake(S.WakePhrase);
        var t = await _ears.Spot(audio, S.Speech, S.WakePhrase + ". ", x => wake.After(x) is not null); if (t is null || turn != _turn || _state != State.Waiting) return;
        if (wake.After(t)!.Length < 3 || audio.Length < Vad.Rate * 1.4) { OpenEars(new("عم بسمعك", "I'm listening")); _ = _voice.Tone(true); return; }
        Set(State.Thinking); var full = await Hear(audio); if (turn != _turn) return;        // the command came in the same breath
        await Act(wake.After(full) is { Length: > 0 } rest ? rest : wake.After(t)!);
    }

    async Task Understand(float[] audio, int turn)
    {
        if (turn != _turn || _state != State.Listening) return;
        Set(State.Thinking); var t = await Hear(audio); if (turn != _turn) return;
        if (Noise.Is(t)) { _deadline = Now + 7000; Set(State.Listening); return; }
        await Act(new Wake(S.WakePhrase).After(t) is { Length: > 0 } rest ? rest : t);
    }

    async Task MaybeStop(float[] audio)
    {
        if (audio.Length > Vad.Rate * 3) return;                                       // "stop" is short; this is talk in the room
        if (await _ears.Spot(audio, S.Speech, "Stop. ", IsStop) is not null && _state is State.Working or State.Thinking) StopAll();
    }
    static bool IsStop(string s) => Parser.Parse(s) is [{ Kind: Kind.Stop or Kind.PauseListening }] || Words.Fold(s).Split(' ') is { Length: <= 4 } w && w.Any(x => x is "stop" or "وقف" or "ستوب" or "توقف");

    async Task Reply(float[] audio)
    {
        if (_answer is not { } a) return; var t = await Hear(audio); if (a != _answer) return;
        switch (Parser.Parse(t)) { case [{ Kind: Kind.Yes }]: a.TrySetResult(true); break; case [{ Kind: Kind.No or Kind.Stop }]: a.TrySetResult(false); break; }
    }

    Task Act(string text)
    {
        _arabic = Words.IsArabic(text); var steps = Parser.Parse(text);
        if (steps.Count == 0) { Note(text, "-"); Again(new($"سمعت \"{text}\" وما فهمت شو أعمل.", $"I heard \"{text}\" and didn't know what to do.")); return Task.CompletedTask; }
        switch (steps[0].Kind)
        {
            case Kind.Stop: StopAll(); return Task.CompletedTask;
            case Kind.PauseListening: Pause(true); return Task.CompletedTask;
            case Kind.Help: ShowHelp?.Invoke(); Again(new("هاي الأوامر على الشاشة.", "The commands are on screen.")); return Task.CompletedTask;
            case Kind.Yes or Kind.No: OpenEars(Line); return Task.CompletedTask;
        }
        if (!S.Control && steps.Any(s => s.Kind != Kind.Time)) { Again(new("التحكم بالكمبيوتر مسكّر. اسمح فيه من أيقونة ORDO.", "Computer control is off. Allow it from the ORDO icon.")); return Task.CompletedTask; }
        _ = Guarded(() => Run(text, steps)); return Task.CompletedTask;                 // not awaited: "stop" has to be heard meanwhile
    }
    public event Action? ShowHelp;

    void Note(string heard, string did) { Recent.Insert(0, (DateTime.Now, heard, did)); if (Recent.Count > 30) Recent.RemoveAt(30); Changed?.Invoke(); }

    void Again(Say line)
    {
        if (S.KeepListening && S.Mic && !Paused) OpenEars(line); else { Line = line; Rest(); }
        if (S.Speak && line.En.Length > 0) _ = _voice.Speak(line, _arabic); else if (line.En.Length > 0) _ = _voice.Tone(true);
    }

    async Task Run(string text, List<Command> steps)
    {
        using var cts = new CancellationTokenSource(); _work = cts; var ct = cts.Token; var turn = _turn; Outcome last = new(true, new("", ""));
        Line = new(text, text); Set(State.Working); _vad.Reset(); if (S.Mic && !_mic.Open) _mic.Start(); _ = Guarded(() => _ears.Load());
        try
        {
            foreach (var c in steps)
            {
                var scene = await Task.Run(() => _hands.Look(c, ct), ct);
                if (Guard.Question(c, scene) is { } q)
                {
                    if (!await Ask(q)) { if (turn == _turn) { Note(text, _arabic ? "انلغى" : "cancelled"); Again(new("تمام، ما عملت شي.", "Okay, I didn't do it.")); } return; }
                    if (turn != _turn) return;
                    if (await Task.Run(() => _hands.Moved(c), ct)) { Again(new("النافذة تغيّرت، فما كمّلت.", "The window changed, so I didn't go on.")); return; }
                    Line = new(text, text); Set(State.Working);
                }
                Controlling = c.Kind != Kind.Time; Changed?.Invoke();
                last = await Task.Run(() => _hands.Do(c, ct), ct); ct.ThrowIfCancellationRequested(); if (!last.Ok) break;
            }
            if (turn != _turn) return;
            Controlling = false; Note(text, last.Text.In(_arabic)); _work = null;
            Again(steps.Count > 1 && last.Ok ? new("خلصت.", "All done.") : last.Text.En.Length > 0 ? last.Text : Line);
        }
        catch (Exception e) when (e is OperationCanceledException || ct.IsCancellationRequested) { Note(text, _arabic ? "وقّفته" : "stopped"); }
        catch (Exception e) { Settings.Log(e.ToString()); if (turn == _turn) { Controlling = false; _work = null; Again(new("ما زبط هالأمر.", "That didn't work.")); } }
        finally { if (_work == cts) _work = null; Controlling = false; Changed?.Invoke(); }
    }

    /// Waits for yes or no, by voice or by button. No answer in 12 seconds means no.
    async Task<bool> Ask(Say q)
    {
        var a = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously); _answer = a; Line = q; Set(State.Asking);
        if (S.Speak) _ = _voice.Speak(q, _arabic); else _ = _voice.Tone(true);
        await Task.WhenAny(a.Task, Task.Delay(14000)); _answer = null; return a.Task.IsCompletedSuccessfully && a.Task.Result;
    }
}
