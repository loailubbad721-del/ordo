using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Ordo.App;

/// The smart mode: sends the recording and what's on screen to Google's Gemini with the user's own key, and gets a plan back.
public sealed class Cloud(Settings s, string? server)
{
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(25) }; readonly string _base = server ?? "https://generativelanguage.googleapis.com";
    static readonly string[] Models = ["gemini-flash-latest", "gemini-flash-lite-latest"]; static readonly JsonSerializerOptions Plain = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    int _model, _simpler;

    public bool On => s.Smart && s.SmartKey.Length > 0;

    /// The key is stored encrypted for this Windows user.
    public static string Lock(string key) => key.Length == 0 ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key), null, DataProtectionScope.CurrentUser));
    static string Unlock(string v) { try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(v), null, DataProtectionScope.CurrentUser)); } catch { return ""; } }

    public sealed class Refused(string why, Say say) : Exception(why) { public Say Say { get; } = say; }

    static Refused Why(HttpStatusCode code, string body) => (int)code switch
    {
        400 when body.Contains("API_KEY") || body.Contains("API key") => new("key", new("مفتاح الوضع الذكي غلط. انسخه من جديد.", "The smart mode key isn't right. Copy it again.")),
        400 when body.Contains("location") => new("region", new("جوجل ما بتوفّر الخدمة ببلدك.", "Google doesn't offer this service in your country.")),
        401 or 403 => new("key", new("جوجل رفضت مفتاح الوضع الذكي.", "Google refused the smart mode key.")),
        429 => new("limit", new("خلص الحد المجاني من جوجل لهلأ. جرّب بعد شوي.", "Google's free limit is used up for now. Try again in a while.")),
        _ => new($"HTTP {(int)code}", new("خدمة جوجل مش عم ترد. بكمّل بالوضع العادي.", "Google's service isn't answering. I'm using the basic mode."))
    };

    /// Tries the key on a real request. Null when it works; otherwise what is wrong.
    public async Task<Say?> Test(string key)
    {
        try
        {
            using var stop = new CancellationTokenSource(20000);
            var plan = await Next(new(), [Text(Mind.Describe(new("explorer", "", [], [], false))), Text("The person says: افتح المفكرة")], stop.Token, key);
            return plan.Steps is [{ Do.Kind: Kind.Open }, ..] ? null : new("المفتاح شغّال، بس الجواب ما كان واضح. جرّب كمان مرة.", "The key works, but the answer wasn't clear. Please try again.");
        }
        catch (Refused e) { return e.Say; }
        catch (Exception e) when (e is OperationCanceledException or FormatException) { return new("ما قدرت أوصل لجوجل. تأكد من الإنترنت والمفتاح.", "I couldn't reach Google. Check the internet and the key."); }
    }

    static byte[] Wav(float[] a)
    {
        var m = new MemoryStream(); var w = new BinaryWriter(m); var gain = Math.Min(6f, .8f / Math.Max(.02f, a.Max(Math.Abs))); w.Write("RIFF"u8); w.Write(36 + a.Length * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(16000); w.Write(32000); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(a.Length * 2);
        foreach (var v in a) w.Write((short)Math.Clamp(v * gain * 32767, -32768, 32767)); return m.ToArray();
    }
    static JsonObject Text(string t) => new() { ["text"] = t };
    static JsonObject Data(string type, byte[] b) => new() { ["inlineData"] = new JsonObject { ["mimeType"] = type, ["data"] = Convert.ToBase64String(b) } };

    /// One request and everything said and seen since, so the model can check its own work.
    public sealed class Talk { internal readonly JsonArray Turns = []; }

    readonly Queue<(string heard, string did)> _before = new();
    public void Remember(string heard, string did) { _before.Enqueue((heard, did)); while (_before.Count > 6) _before.Dequeue(); }

    public Task<Plan> Start(Talk t, float[] audio, View v, byte[]? picture, CancellationToken ct)
    {
        var past = _before.Count == 0 ? "" : "Earlier requests, oldest first:\n" + string.Join('\n', _before.Select(x => $"- \"{x.heard}\" -> {x.did}")) + "\n\n";
        return Next(t, [Text(past + Mind.Describe(v)), .. picture is null ? [] : (JsonObject[])[Data("image/jpeg", picture)], Text("The person's speech:"), Data("audio/wav", Wav(audio))], ct);
    }
    public Task<Plan> Go(Talk t, string result, View v, byte[]? picture, CancellationToken ct) => Next(t, [Text("Result: " + result + "\n\n" + Mind.Describe(v)), .. picture is null ? [] : (JsonObject[])[Data("image/jpeg", picture)]], ct);

    async Task<HttpResponseMessage> Post(HttpRequestMessage q, CancellationToken ct)
    {
        try { return await _http.SendAsync(q, ct); }
        catch (Exception e) when (e is HttpRequestException || (e is OperationCanceledException && !ct.IsCancellationRequested)) { throw new Refused("offline", new("ما في اتصال بجوجل. بكمّل بالوضع العادي.", "I can't reach Google. I'm using the basic mode.")); }
    }

    long _warm;
    /// Opens the connection while the person is still speaking, so the request itself doesn't wait for it. Carries no data.
    public void Warm()
    {
        if (!On || Environment.TickCount64 - _warm < 50000 && _warm != 0) return; _warm = Environment.TickCount64;
        _ = Task.Run(async () => { try { using var r = await _http.GetAsync(_base + "/"); } catch { } });
    }

    /// Hears the answer to a confirmation. Only a clear yes counts as one.
    public async Task<bool?> Agreed(float[] audio, string question, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["contents"] = new JsonArray(new JsonObject { ["role"] = "user", ["parts"] = new JsonArray(Text($"A person was asked: \"{question}\". Their spoken answer, probably in Levantine Arabic or English, follows. Answer yes only if they clearly agree, no if they refuse or hesitate, other if the recording is noise or not an answer."), Data("audio/wav", Wav(audio))) }),
            ["generationConfig"] = new JsonObject { ["temperature"] = 0, ["responseMimeType"] = "application/json", ["responseJsonSchema"] = JsonNode.Parse("""{"type":"object","properties":{"answer":{"type":"string","enum":["yes","no","other"]}},"required":["answer"]}""") }
        };
        using var q = new HttpRequestMessage(HttpMethod.Post, $"{_base}/v1beta/models/{Models[_model]}:generateContent") { Content = new StringContent(body.ToJsonString(Plain), Encoding.UTF8, "application/json") }; q.Headers.Add("x-goog-api-key", Unlock(s.SmartKey));
        using var r = await Post(q, ct); var back = await r.Content.ReadAsStringAsync(ct); if (!r.IsSuccessStatusCode) throw Why(r.StatusCode, back);
        var ps = JsonNode.Parse(back)?["candidates"]?[0]?["content"]?["parts"] as JsonArray; var t = ps is null ? "" : string.Concat(ps.Where(p => p?["thought"]?.GetValue<bool>() != true).Select(p => p?["text"]?.GetValue<string>()));
        return t.Contains("\"yes\"") ? true : t.Contains("\"no\"") ? false : null;
    }

    async Task<Plan> Next(Talk t, JsonObject[] parts, CancellationToken ct, string? key = null)
    {
        foreach (var old in t.Turns.OfType<JsonObject>()) if (old["parts"] is JsonArray p) for (var i = p.Count - 1; i >= 0; i--) if (p[i]?["inlineData"]?["mimeType"]?.GetValue<string>() == "image/jpeg") p.RemoveAt(i);      // only the newest picture matters
        t.Turns.Add(new JsonObject { ["role"] = "user", ["parts"] = new JsonArray([.. parts]) });
        int moves = 0, unread = 0; for (var tries = 0; ; tries++)
        {
            var config = new JsonObject { ["temperature"] = .2, ["maxOutputTokens"] = 6000, ["responseMimeType"] = "application/json" }; if (_simpler < 3) config["responseJsonSchema"] = JsonSerializer.SerializeToNode(Mind.Schema); if (_simpler < 2) config["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = _simpler < 1 && t.Turns.Count == 1 ? "MINIMAL" : "LOW" };      // a quick first answer; more care once there is something to check
            var body = new JsonObject { ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(Text(Mind.Rules)) }, ["contents"] = t.Turns.DeepClone(), ["generationConfig"] = config };
            using var q = new HttpRequestMessage(HttpMethod.Post, $"{_base}/v1beta/models/{Models[_model]}:generateContent") { Content = new StringContent(body.ToJsonString(Plain), Encoding.UTF8, "application/json") }; q.Headers.Add("x-goog-api-key", key ?? Unlock(s.SmartKey));
            using var r = await Post(q, ct); var back = await r.Content.ReadAsStringAsync(ct);
            if (r.IsSuccessStatusCode)
            {
                var c = JsonNode.Parse(back)?["candidates"]?[0]?["content"]; var text = c?["parts"] is JsonArray ps ? string.Concat(ps.Where(p => p?["thought"]?.GetValue<bool>() != true).Select(p => p?["text"]?.GetValue<string>())) : "";
                if (Mind.Read(text) is { } plan) { t.Turns.Add(c!.DeepClone()); return plan; }
                Settings.Log("smart: unreadable answer, finish " + JsonNode.Parse(back)?["candidates"]?[0]?["finishReason"]); if (unread++ < 1) continue; throw new Refused("answer", new("ما وصلني جواب واضح. جرّب كمان مرة.", "I didn't get a clear answer. Please try again."));
            }
            Settings.Log($"smart: {(int)r.StatusCode} from {Models[_model]}: {(back.Length > 400 ? back[..400] : back).ReplaceLineEndings(" ")}");
            if (r.StatusCode == HttpStatusCode.BadRequest && _simpler < 3 && !back.Contains("API key") && !back.Contains("API_KEY") && !back.Contains("location")) { _simpler++; continue; }      // a model that doesn't know an option still gets the instructions
            if ((int)r.StatusCode is 404 or 429 or 500 or 503 && moves++ < Models.Length) { _model = (_model + 1) % Models.Length; continue; }
            throw Why(r.StatusCode, back);
        }
    }
}
