using System.Text.Json;
using System.Text.Json.Nodes;

class ClaudeProvider(IHttpClientFactory httpClientFactory, IConfiguration config) : IAiProvider
{
    private readonly HttpClient _client = httpClientFactory.CreateClient("Claude");
    private readonly string _model = config["Ai:Claude:Model"] ?? "claude-sonnet-4-6";

    public async Task<string> GenerateTextAsync(ChatMessage[] messages)
    {
        var (system, userMessages) = SplitMessages(messages);
        var body = BuildBody(system, userMessages, stream: false, maxTokens: 1024);

        var response = await _client.PostAsJsonAsync("v1/messages", body);
        if (!response.IsSuccessStatusCode)
        {
            Console.Error.WriteLine($"[Claude SQL] {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            return "";
        }

        var json = await response.Content.ReadAsStringAsync();
        var doc  = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("content")[0].GetProperty("text").GetString() ?? "";
    }

    public async Task StreamAsync(ChatMessage[] messages, HttpResponse httpResponse, CancellationToken ct = default)
    {
        var (system, userMessages) = SplitMessages(messages);
        var body = BuildBody(system, userMessages, stream: true, maxTokens: 4096);

        var req = new HttpRequestMessage(HttpMethod.Post, "v1/messages")
        {
            Content = JsonContent.Create(body)
        };

        using var claudeResp = await _client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!claudeResp.IsSuccessStatusCode)
        {
            var errorBody = await claudeResp.Content.ReadAsStringAsync(ct);
            Console.Error.WriteLine($"[Claude] {(int)claudeResp.StatusCode}: {errorBody}");
            httpResponse.StatusCode = (int)claudeResp.StatusCode;
            await httpResponse.WriteAsync($"data: {errorBody}\n\n", ct);
            return;
        }

        using var stream = await claudeResp.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync(ct);
            if (string.IsNullOrEmpty(line) || !line.StartsWith("data: ")) continue;

            var data = line["data: ".Length..];
            if (data == "[DONE]") break;

            try
            {
                var doc  = JsonDocument.Parse(data);
                var type = doc.RootElement.GetProperty("type").GetString();

                if (type == "content_block_delta")
                {
                    var delta = doc.RootElement.GetProperty("delta");
                    if (delta.GetProperty("type").GetString() == "text_delta")
                    {
                        var text  = delta.GetProperty("text").GetString() ?? "";
                        var chunk = JsonSerializer.Serialize(new { message = new { content = text }, done = false });
                        await httpResponse.WriteAsync($"data: {chunk}\n\n", ct);
                        await httpResponse.Body.FlushAsync(ct);
                    }
                }
                else if (type == "message_stop")
                {
                    var done = JsonSerializer.Serialize(new { message = new { content = "" }, done = true });
                    await httpResponse.WriteAsync($"data: {done}\n\n", ct);
                    await httpResponse.Body.FlushAsync(ct);
                }
            }
            catch { }
        }
    }

    private JsonObject BuildBody(string? system, object[] messages, bool stream, int maxTokens)
    {
        var body = new JsonObject
        {
            ["model"]      = _model,
            ["max_tokens"] = maxTokens,
            ["stream"]     = stream,
            ["messages"]   = JsonSerializer.SerializeToNode(messages)
        };
        if (system is not null) body["system"] = system;
        return body;
    }

    private static (string? system, object[] messages) SplitMessages(ChatMessage[] messages)
    {
        var system = messages.FirstOrDefault(m => m.Role == "system")?.Content;
        var userMessages = messages
            .Where(m => m.Role != "system")
            .Select(m => new { role = m.Role, content = m.Content })
            .ToArray<object>();
        return (system, userMessages);
    }
}
