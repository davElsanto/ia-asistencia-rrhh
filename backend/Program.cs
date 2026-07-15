using System.Text.Json;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

// ── Registro de HttpClients ───────────────────────────────────────────────────
builder.Services.AddHttpClient("Ollama", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Ai:Ollama:BaseUrl"] ?? "http://localhost:11434");
    client.Timeout = TimeSpan.FromMinutes(10);
});

builder.Services.AddHttpClient("Claude", client =>
{
    client.BaseAddress = new Uri("https://api.anthropic.com/");
    client.Timeout = TimeSpan.FromMinutes(10);
    var apiKey = builder.Configuration["Ai:Claude:ApiKey"] ?? "";
    client.DefaultRequestHeaders.Add("x-api-key", apiKey);
    client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
});

builder.Services.AddHttpClient("Gemini", client =>
{
    client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/");
    client.Timeout = TimeSpan.FromMinutes(10);
});

builder.Services.AddHttpClient("Groq", client =>
{
    client.BaseAddress = new Uri("https://api.groq.com/openai/v1/");
    client.Timeout = TimeSpan.FromMinutes(10);
    var apiKey = builder.Configuration["Ai:Groq:ApiKey"] ?? "";
    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");
});

// ── Proveedor de IA (configurable) ───────────────────────────────────────────
builder.Services.AddSingleton<IAiProvider>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var factory = sp.GetRequiredService<IHttpClientFactory>();
    return config["Ai:Provider"] switch
    {
        "Claude" => new ClaudeProvider(factory, config),
        "Gemini" => new GeminiProvider(factory, config),
        "Groq"   => new GroqProvider(factory, config),
        _        => new OllamaProvider(factory, config)
    };
});

var connectionString = builder.Configuration.GetConnectionString("SQLite")!;
builder.Services.AddSingleton(new MarcacionesRepository(connectionString));

var app = builder.Build();

app.UseCors();

DbInitializer.Initialize(
    connectionString,
    app.Configuration["Database:SchemaPath"]!,
    app.Configuration["Database:SeedPath"]!);

// ── Chat ─────────────────────────────────────────────────────────────────────
app.MapPost("/api/chat", async (
    ChatRequest request,
    IAiProvider ai,
    MarcacionesRepository db,
    HttpResponse httpResponse) =>
{
    var userQuestion = request.Messages.LastOrDefault(m => m.Role == "user")?.Content ?? "";

    // PASO 1: Generar SQL
    var sqlMessages = new[]
    {
        new ChatMessage("system", SystemPrompts.SqlGenerator),
        new ChatMessage("user",   userQuestion)
    };

    string queryResults = "Sin datos disponibles.";
    var rawSql = await ai.GenerateTextAsync(sqlMessages);
    var sql    = ExtractSql(rawSql);

    if (!string.IsNullOrWhiteSpace(sql))
    {
        try   { queryResults = await db.ExecuteSelectAsync(sql); }
        catch (Exception ex) { queryResults = $"Error al ejecutar la consulta: {ex.Message}"; }
    }

    // PASO 2: Responder con streaming
    var answerMessages = request.Messages.ToList();
    answerMessages.Insert(0, new ChatMessage("system", SystemPrompts.AnswerFormatter(queryResults)));

    httpResponse.Headers.ContentType = "text/event-stream";
    httpResponse.Headers.Append("Cache-Control", "no-cache");
    httpResponse.Headers.Append("X-Accel-Buffering", "no");

    await ai.StreamAsync([.. answerMessages], httpResponse);
});

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

// ── Helpers ───────────────────────────────────────────────────────────────────
static string ExtractSql(string response)
{
    var trimmed = response.Trim();
    var block   = Regex.Match(trimmed, @"```(?:sql)?\s*([\s\S]+?)```", RegexOptions.IgnoreCase);
    if (block.Success) return block.Groups[1].Value.Trim();
    var select  = Regex.Match(trimmed, @"SELECT[\s\S]+", RegexOptions.IgnoreCase);
    if (select.Success) return select.Value.Trim();
    return trimmed;
}

// ── Records ───────────────────────────────────────────────────────────────────
record ChatMessage(string Role, string Content);
record ChatRequest(string? Model, ChatMessage[] Messages);
