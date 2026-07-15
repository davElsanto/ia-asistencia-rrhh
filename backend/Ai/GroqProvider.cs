using System.Text.Json;
using System.Text.Json.Nodes;

class GroqProvider(IHttpClientFactory httpClientFactory, IConfiguration config) : IAiProvider
{
    private readonly HttpClient _client = httpClientFactory.CreateClient("Groq");
    private readonly string _model     = config["Ai:Groq:Model"] ?? "llama-3.3-70b-versatile";

    public async Task<string> GenerateTextAsync(ChatMessage[] messages)
    {
        var body = BuildBody(messages, stream: false);
        var response = await _client.PostAsJsonAsync("chat/completions", body);

        if (!response.IsSuccessStatusCode)
        {
            Console.Error.WriteLine($"[Groq SQL] {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            return "";
        }

        var json = await response.Content.ReadAsStringAsync();
        var doc  = JsonDocument.Parse(json);
        return doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content").GetString() ?? "";
    }

    public async Task StreamAsync(ChatMessage[] messages, HttpResponse httpResponse, CancellationToken ct = default)
    {
        var body = BuildBody(messages, stream: true);

        var req = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = JsonContent.Create(body)
        };

        using var groqResp = await _client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);

        if (!groqResp.IsSuccessStatusCode)
        {
            var errorBody = await groqResp.Content.ReadAsStringAsync(ct);
            Console.Error.WriteLine($"[Groq] {(int)groqResp.StatusCode}: {errorBody}");
            httpResponse.StatusCode = (int)groqResp.StatusCode;
            await httpResponse.WriteAsync($"data: {errorBody}\n\n", ct);
            return;
        }

        using var stream = await groqResp.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync(ct);
            if (string.IsNullOrEmpty(line) || !line.StartsWith("data: ")) continue;

            var data = line["data: ".Length..];
            if (data == "[DONE]") break;

            try
            {
                var doc   = JsonDocument.Parse(data);
                var delta = doc.RootElement.GetProperty("choices")[0].GetProperty("delta");

                if (delta.TryGetProperty("content", out var contentProp) && contentProp.ValueKind != JsonValueKind.Null)
                {
                    var text  = contentProp.GetString() ?? "";
                    var chunk = JsonSerializer.Serialize(new { message = new { content = text }, done = false });
                    await httpResponse.WriteAsync($"data: {chunk}\n\n", ct);
                    await httpResponse.Body.FlushAsync(ct);
                }
            }
            catch { }
        }

        var done = JsonSerializer.Serialize(new { message = new { content = "" }, done = true });
        await httpResponse.WriteAsync($"data: {done}\n\n", ct);
        await httpResponse.Body.FlushAsync(ct);
    }

    private JsonObject BuildBody(ChatMessage[] messages, bool stream) =>
        new()
        {
            ["model"]    = _model,
            ["stream"]   = stream,
            ["messages"] = JsonSerializer.SerializeToNode(
                messages.Select(m => new { role = m.Role, content = m.Content }).ToArray())
        };
}
