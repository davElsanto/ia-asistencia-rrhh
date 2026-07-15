var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

builder.Services.AddHttpClient("Ollama", client =>
{
    var ollamaUrl = builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434";
    client.BaseAddress = new Uri(ollamaUrl);
    client.Timeout = TimeSpan.FromMinutes(5);
});

var app = builder.Build();

app.UseCors();

app.MapPost("/api/chat", async (ChatRequest request, IHttpClientFactory httpClientFactory) =>
{
    var client = httpClientFactory.CreateClient("Ollama");

    var ollamaRequest = new
    {
        model = request.Model ?? "llama3.2",
        messages = request.Messages,
        stream = false
    };

    var response = await client.PostAsJsonAsync("/api/chat", ollamaRequest);

    if (!response.IsSuccessStatusCode)
        return Results.Problem("Error al comunicarse con Ollama.", statusCode: (int)response.StatusCode);

    var result = await response.Content.ReadFromJsonAsync<object>();
    return Results.Ok(result);
});

app.MapGet("/api/models", async (IHttpClientFactory httpClientFactory) =>
{
    var client = httpClientFactory.CreateClient("Ollama");
    var response = await client.GetAsync("/api/tags");

    if (!response.IsSuccessStatusCode)
        return Results.Problem("No se pudo obtener la lista de modelos.", statusCode: (int)response.StatusCode);

    var result = await response.Content.ReadFromJsonAsync<object>();
    return Results.Ok(result);
});

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

record ChatMessage(string Role, string Content);
record ChatRequest(string? Model, ChatMessage[] Messages);
