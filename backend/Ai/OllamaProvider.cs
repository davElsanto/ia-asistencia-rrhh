using System.Text.Json;

class OllamaProvider(IHttpClientFactory httpClientFactory, IConfiguration config) : IAiProvider
{
    private readonly HttpClient _client = httpClientFactory.CreateClient("Ollama");
    private readonly string _model = config["Ai:Ollama:Model"] ?? "llama3";

    public async Task<string> GenerateTextAsync(ChatMessage[] messages)
    {
        var response = await _client.PostAsJsonAsync("/api/chat",
            new { model = _model, messages, stream = false });

        if (!response.IsSuccessStatusCode) return "";

        var json = await response.Content.ReadAsStringAsync();
        var doc  = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("message").GetProperty("content").GetString() ?? "";
    }

    public async Task StreamAsync(ChatMessage[] messages, HttpResponse httpResponse, CancellationToken ct = default)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/chat")
        {
            Content = JsonContent.Create(new { model = _model, messages, stream = true })
        };

        using var ollamaResp = await _client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);

        if (!ollamaResp.IsSuccessStatusCode)
        {
            httpResponse.StatusCode = (int)ollamaResp.StatusCode;
            return;
        }

        using var stream = await ollamaResp.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync(ct);
            if (!string.IsNullOrEmpty(line))
            {
                await httpResponse.WriteAsync($"data: {line}\n\n", ct);
                await httpResponse.Body.FlushAsync(ct);
            }
        }
    }
}
