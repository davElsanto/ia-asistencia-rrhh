interface IAiProvider
{
    Task<string> GenerateTextAsync(ChatMessage[] messages);
    Task StreamAsync(ChatMessage[] messages, HttpResponse response, CancellationToken ct = default);
}
