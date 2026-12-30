using System.Threading.Channels;
using System.Windows.Threading;

namespace Ordo.App;

public enum State { Paused, Idle, Waiting, Listening, Thinking, Working, Asking }

/// The whole conversation: when the microphone is open, what was heard, asking before risky steps, and stopping.
/// Everything here runs on the UI thread; slow work is awaited, so Stop always gets through.
public sealed class Assistant
{
    readonly Settings S; readonly IMic _mic; readonly Ears _ears; readonly Voice _voice; readonly Hands _hands; readonly Marks _marks; readonly Cloud _cloud; readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
    readonly Vad _vad = new(); readonly Channel<(float[] audio, State then, int turn)> _heard = Channel.CreateUnbounded<(float[], State, int)>();
    CancellationTokenSource? _work; CancellationTokenSource _hearing = new(); TaskCompletionSource<bool>? _answer; long _deadline, _deaf; int _turn; bool _arabic, _asked; volatile State _state = State.Idle;

    public State State => _state;
    public Say Line { get; private set; } = new("", "");
    public bool Arabic => _arabic;
    public bool MicOpen => _mic.Open;
    public bool Controlling { get; private set; }
    public double Level => _vad.Level;
    public bool Paused { get; private set; }
    public readonly List<(DateTime at, string heard, string did)> Recent = [];
    public event Action? Changed;

    public Assistant(Settings s, IMic mic, Ears ears, Voice voice, Hands hands, Marks marks, Cloud cloud)
    {
        S = s; _mic = mic; _ears = ears; _voice = voice; _hands = hands; _marks = marks; _cloud = cloud; _arabic = s.Arabic;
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
        _vad.EndMs = st switch { State.Listening => 950, State.Waiting => 520, _ => 380 };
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
        _voice.Stop(); _asked = true; OpenEars(new("عم بسمعك", "I'm listening")); _ = _voice.Tone(true);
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
    public void Revoke() { S.Mic = S.Control = S.Smart = S.SeeScreen = false; StopAll(true); _mic.Stop(); S.Save(); Show(new("سكّرت المايكروفون والتحكم", "Microphone and control are off")); }
    public void Allow(bool? mic = null, bool? control = null)
    {
        if (mic is { } m) { S.Mic = m; if (!m) { StopAll(true); _mic.Stop(); } else _ = Guarded(() => _ears.Load()); }
        if (control is { } c) { S.Control = c; if (!c && _work is not null) StopAll(true); }
        S.Save(); Line = new("", ""); Rest();
    }
    public void Answer(bool yes) => _answer?.TrySetResult(yes);

    // ---- what was heard ----

    Task<string> Hear(float[] audio) => _ears.Hear(audio, S.Speech, t => { var said = new Wake(S.WakePhrase).After(t) ?? t; return _hands.Plain(Parser.Parse(said)) || Parser.Near(said, .8).Steps.Count > 0; }, _hearing.Token);

    async Task WakeUp(float[] audio)
    {
        if (_state != State.Waiting) return; var turn = _turn; var wake = new Wake(S.WakePhrase);
        var t = await _ears.Spot(audio, S.Speech, S.WakePhrase + ". ", x => wake.After(x) is not null); if (t is null || turn != _turn || _state != State.Waiting) return;
        if (wake.After(t)!.Length < 3 || audio.Length < Vad.Rate * 1.4) { _asked = true; OpenEars(new("عم بسمعك", "I'm listening")); _ = _voice.Tone(true); return; }
        _asked = true;
        if (_cloud.On) { await Smart(audio, turn); return; }
        Set(State.Thinking); var full = await Hear(audio); if (turn != _turn) return;        // the command came in the same breath
        await Act(wake.After(full) is { Length: > 0 } rest ? rest : wake.After(t)!);
    }

    async Task Understand(float[] audio, int turn)
    {
        if (turn != _turn || _state != State.Listening) return;
        if (_cloud.On) { await Smart(audio, turn); return; }
        Set(State.Thinking); var t = await Hear(audio); if (turn != _turn) return;
        if (Noise.Is(t)) { _deadline = Now + 7000; Set(State.Listening); return; }
        await Act(new Wake(S.WakePhrase).After(t) is { Length: > 0 } rest ? rest : t);
    }

    async Task MaybeStop(float[] audio)
    {
        if (audio.Length > Vad.Rate * 3) return;                                       // "stop" is short; this is talk in the room
        if (await _ears.Spot(audio, S.Speech, "Stop. ", Parser.SoundsLikeStop) is not null && _state is State.Working or State.Thinking) StopAll();
    }

    async Task Reply(float[] audio)
    {
        if (_answer is not { } a) return;
        if (_cloud.On) try { if (await _cloud.Agreed(audio, Line.In(_arabic), _hearing.Token) is { } yes) a.TrySetResult(yes); return; } catch (Cloud.Refused) { }
        var t = await Hear(audio); if (a != _answer) return;
        if (Parser.SoundsLikeStop(t)) { a.TrySetResult(false); return; }
        switch (Parser.Parse(t)) { case [{ Kind: Kind.Yes }]: a.TrySetResult(true); break; case [{ Kind: Kind.No or Kind.Stop }]: a.TrySetResult(false); break; }
    }

    Task Act(string text)
    {
        _arabic = Words.IsArabic(text); var steps = Parser.Parse(text); if (steps.Count == 0 && Parser.Near(text) is { Steps.Count: > 0 } near) { steps = near.Steps; text = near.Meant; }
        if (steps.Count == 0 && !_asked) { Later(); return Task.CompletedTask; }                 // talk in the room after a command: not for us
        if (steps.Count == 0) { Note(text, "-"); Again(_trouble ?? new($"ما فهمت: \"{text}\"", $"I didn't get: \"{text}\"")); return Task.CompletedTask; }
        switch (steps[0].Kind)
        {
            case Kind.Stop: StopAll(); return Task.CompletedTask;
            case Kind.PauseListening: Pause(true); return Task.CompletedTask;
            case Kind.Help: ShowHelp?.Invoke(); Again(new("هاي الأوامر على الشاشة.", "The commands are on screen.")); return Task.CompletedTask;
            case Kind.Yes or Kind.No: OpenEars(Line); return Task.CompletedTask;
        }
        if (!S.Control && steps.Any(s => s.Kind != Kind.Time)) { Again(new("التحكم بالكمبيوتر مسكّر. اسمح فيه من أيقونة ORDO.", "Computer control is off. Allow it from the ORDO icon.")); return Task.CompletedTask; }
        _ = Guarded(() => Run(text, [.. steps.Select(c => new Step(c))])); return Task.CompletedTask;                 // not awaited: "stop" has to be heard meanwhile
    }
    /// Goes on listening for what is left of the follow-up time, without a word.
    void Later() { if (Now < _deadline) Set(State.Listening); else Rest(); }
    public event Action? ShowHelp;

    void Note(string heard, string did) { Recent.Insert(0, (DateTime.Now, heard, did)); if (Recent.Count > 30) Recent.RemoveAt(30); Changed?.Invoke(); }

    void Again(Say line)
    {
        _asked = false; if (S.KeepListening && S.Mic && !Paused) OpenEars(line); else { Line = line; Rest(); }
        if (S.Speak && line.En.Length > 0) _ = _voice.Speak(line, _arabic); else if (line.En.Length > 0) _ = _voice.Tone(true);
    }

    Say? _trouble;

    /// The smart mode: the recording goes out as it is, and a plan comes back. Without a connection the basic mode takes over.
    async Task Smart(float[] audio, int turn)
    {
        Set(State.Thinking); var talk = new Cloud.Talk(); Plan plan; _trouble = null;
        try
        {
            var (view, picture) = await Task.Run(() => _hands.Observe(S.SeeScreen, true, _hearing.Token)); if (turn != _turn) return;
            plan = await _cloud.Start(talk, audio, view, picture, _hearing.Token); if (turn != _turn) return;
        }
        catch (Cloud.Refused e)
        {
            if (turn != _turn) return; _trouble = e.Say; var t = await Hear(audio); if (turn != _turn) return;
            if (Noise.Is(t)) { Again(e.Say); return; }
            await Act(new Wake(S.WakePhrase).After(t) is { Length: > 0 } rest ? rest : t); return;
        }
        if (!plan.ForMe) { Later(); return; }
        _arabic = Words.IsArabic(plan.Heard + plan.Reply); var reply = new Say(plan.Reply, plan.Reply);
        if (Parser.Parse(plan.Heard) is [{ Kind: Kind.Stop }]) { StopAll(); return; }
        if (Parser.Parse(plan.Heard) is [{ Kind: Kind.PauseListening }]) { Pause(true); return; }
        if (plan.Steps.Count == 0 && !plan.More) { Note(plan.Heard, plan.Reply); _cloud.Remember(plan.Heard, plan.Reply); Again(reply); return; }
        if (!S.Control) { Again(new("التحكم بالكمبيوتر مسكّر. اسمح فيه من أيقونة ORDO.", "Computer control is off. Allow it from the ORDO icon.")); return; }
        _ = Guarded(() => Follow(plan, talk));                                          // not awaited: "stop" has to be heard meanwhile
    }

    /// Carries a plan out, looking again after each round until it is done.
    Task Follow(Plan plan, Cloud.Talk talk) => Work(plan.Heard, async (ct, turn) =>
    {
        var heard = plan.Heard; var trouble = 0;
        for (var round = 0; ; round++)
        {
            var results = new List<string>(); var failed = false;
            foreach (var s in plan.Steps)
            {
                if (s.Wait > 0) { await Task.Delay(s.Wait * 1000, ct); continue; }
                if (await Perform(s, heard, turn, ct) is not { } o) return null;
                results.Add($"{s.Do.Kind} {(s.Do.Arg.Length > 40 ? s.Do.Arg[..40] : s.Do.Arg)}: {(o.Ok ? "done" : "failed, " + o.Text.En)}"); if (!o.Ok) { failed = true; trouble++; break; }
            }
            if (!plan.More && !failed) { _cloud.Remember(heard, plan.Reply); return new(true, plan.Reply.Length > 0 ? new(plan.Reply, plan.Reply) : new("تم.", "Done.")); }
            if (round >= 11 || trouble > 3) return new(false, new("ما زبطت معي للآخر.", "I couldn't finish it."));
            Controlling = false; Changed?.Invoke(); await Task.Delay(900, ct);                          // let the screen settle
            var (view, picture) = await Task.Run(() => _hands.Observe(S.SeeScreen, true, ct), ct); ct.ThrowIfCancellationRequested();
            plan = await _cloud.Go(talk, results.Count > 0 ? string.Join("; ", results) : "nothing done yet", view, picture, ct);
        }
    });

    Task Run(string text, List<Step> steps) => Work(text, async (ct, turn) =>
    {
        Outcome last = new(true, new("", ""));
        foreach (var s in steps) { if (await Perform(s, text, turn, ct) is not { } o) return null; last = o; if (!o.Ok) return o; }
        return steps.Count > 1 ? new(true, new("خلصت.", "All done.")) : last;
    });

    /// Runs a job that Stop can end at any moment. A null result means it was declined and already answered.
    async Task Work(string text, Func<CancellationToken, int, Task<Outcome?>> job)
    {
        using var cts = new CancellationTokenSource(); _work = cts; var ct = cts.Token; var turn = _turn;
        Line = new(text, text); Set(State.Working); _vad.Reset(); if (S.Mic && !_mic.Open) _mic.Start(); _ = Guarded(() => _ears.Load());
        void Done() { Controlling = false; _work = null; }
        try
        {
            var o = await job(ct, turn); if (turn != _turn || o is null) return;
            Done(); Note(text, o.Text.In(_arabic)); Again(o.Text.En.Length > 0 ? o.Text : Line);
        }
        catch (Exception e) when (e is OperationCanceledException || ct.IsCancellationRequested) { Note(text, _arabic ? "وقّفته" : "stopped"); }
        catch (Cloud.Refused e) { if (turn == _turn) { Done(); Again(e.Say); } }
        catch (Exception e) { Settings.Log(e.ToString()); if (turn == _turn) { Done(); Again(new("ما زبط هالأمر.", "That didn't work.")); } }
        finally { if (_work == cts) _work = null; Controlling = false; Changed?.Invoke(); }
    }

    /// One step, asking first if it is sensitive. Null when the person said no or the moment has passed.
    async Task<Outcome?> Perform(Step s, string text, int turn, CancellationToken ct)
    {
        var scene = await Task.Run(() => _hands.Look(s, ct), ct); var what = s.Do.Arg.Length is > 0 and < 60 ? s.Do.Arg : scene.Target;
        if ((Guard.Question(s.Do, scene) ?? (s.Risky ? new Say(what.Length > 0 ? $"أكمّل؟ \"{what}\"" : "أكمّل بهالخطوة؟", what.Length > 0 ? $"Go ahead with \"{what}\"?" : "Go ahead with this step?") : null)) is { } q)
        {
            Controlling = false;
            if (!await Ask(q)) { if (turn == _turn) { _work = null; Note(text, _arabic ? "انلغى" : "cancelled"); Again(new("تمام، ما عملت شي.", "Okay, I didn't do it.")); } return null; }
            if (turn != _turn) return null;
            if (await Task.Run(() => _hands.Moved(s.Do), ct)) { _work = null; Again(new("النافذة تغيّرت، فما كمّلت.", "The window changed, so I didn't go on.")); return null; }
            Line = new(text, text); Set(State.Working);
        }
        Controlling = s.Do.Kind != Kind.Time; Changed?.Invoke();
        var o = await Task.Run(() => _hands.Do(s.Do, ct), ct); ct.ThrowIfCancellationRequested(); return o;
    }

    /// Waits for yes or no, by voice or by button. No answer in 12 seconds means no.
    async Task<bool> Ask(Say q)
    {
        var a = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously); _answer = a; Line = q; Set(State.Asking);
        if (S.Speak) _ = _voice.Speak(q, _arabic); else _ = _voice.Tone(true);
        await Task.WhenAny(a.Task, Task.Delay(14000)); _answer = null; return a.Task.IsCompletedSuccessfully && a.Task.Result;
    }
}
