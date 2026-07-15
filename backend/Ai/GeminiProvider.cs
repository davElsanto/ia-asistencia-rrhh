using System.Text.Json;
using System.Text.Json.Nodes;

class GeminiProvider(IHttpClientFactory httpClientFactory, IConfiguration config) : IAiProvider
{
    private readonly HttpClient _client  = httpClientFactory.CreateClient("Gemini");
    private readonly string _model      = config["Ai:Gemini:Model"]  ?? "gemini-2.0-flash";
    private readonly string _apiKey     = config["Ai:Gemini:ApiKey"] ?? "";

    public async Task<string> GenerateTextAsync(ChatMessage[] messages)
    {
        var (system, contents) = SplitMessages(messages);
        var body = BuildBody(system, contents);

        var response = await _client.PostAsJsonAsync(
            $"v1beta/models/{_model}:generateContent?key={_apiKey}", body);

        if (!response.IsSuccessStatusCode)
        {
            Console.Error.WriteLine($"[Gemini SQL] {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            return "";
        }

        var json = await response.Content.ReadAsStringAsync();
        var doc  = JsonDocument.Parse(json);
        return doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text").GetString() ?? "";
    }

    public async Task StreamAsync(ChatMessage[] messages, HttpResponse httpResponse, CancellationToken ct = default)
    {
        var (system, contents) = SplitMessages(messages);
        var body = BuildBody(system, contents);

        var req = new HttpRequestMessage(HttpMethod.Post,
            $"v1beta/models/{_model}:streamGenerateContent?key={_apiKey}&alt=sse")
        {
            Content = JsonContent.Create(body)
        };

        using var geminiResp = await _client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);

        if (!geminiResp.IsSuccessStatusCode)
        {
            var errorBody = await geminiResp.Content.ReadAsStringAsync(ct);
            Console.Error.WriteLine($"[Gemini] {(int)geminiResp.StatusCode}: {errorBody}");
            httpResponse.StatusCode = (int)geminiResp.StatusCode;
            await httpResponse.WriteAsync($"data: {errorBody}\n\n", ct);
            return;
        }

        using var stream = await geminiResp.Content.ReadAsStreamAsync(ct);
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
                var text = doc.RootElement
                    .GetProperty("candidates")[0]
                    .GetProperty("content")
                    .GetProperty("parts")[0]
                    .GetProperty("text").GetString() ?? "";

                var chunk = JsonSerializer.Serialize(new { message = new { content = text }, done = false });
                await httpResponse.WriteAsync($"data: {chunk}\n\n", ct);
                await httpResponse.Body.FlushAsync(ct);
            }
            catch { }
        }

        var done = JsonSerializer.Serialize(new { message = new { content = "" }, done = true });
        await httpResponse.WriteAsync($"data: {done}\n\n", ct);
        await httpResponse.Body.FlushAsync(ct);
    }

    private static JsonObject BuildBody(string? system, JsonArray contents)
    {
        var body = new JsonObject { ["contents"] = contents };
        if (system is not null)
            body["system_instruction"] = new JsonObject
            {
                ["parts"] = new JsonArray { new JsonObject { ["text"] = system } }
            };
        return body;
    }

    private static (string? system, JsonArray contents) SplitMessages(ChatMessage[] messages)
    {
        var system   = messages.FirstOrDefault(m => m.Role == "system")?.Content;
        var contents = new JsonArray();

        foreach (var msg in messages.Where(m => m.Role != "system"))
        {
            contents.Add(new JsonObject
            {
                ["role"]  = msg.Role == "assistant" ? "model" : "user",
                ["parts"] = new JsonArray { new JsonObject { ["text"] = msg.Content } }
            });
        }

        return (system, contents);
    }
}
