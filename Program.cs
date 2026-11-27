using System.Text.Json.Serialization;
using FinanceTracker.Services;

var builder = WebApplication.CreateBuilder(args);

// Bind to Render's PORT environment variable (defaults to 10000)
var port = Environment.GetEnvironmentVariable("PORT") ?? "10000";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSingleton<ITransactionService, InMemoryTransactionService>();

var app = builder.Build();

// Enable Swagger in all environments so the hosted API can be tested easily
app.UseSwagger();
app.UseSwaggerUI();

app.UseAuthorization();

// Root and health check endpoints for Render
app.MapGet("/", () => Results.Ok(new
{
    service = "FinanceTracker API",
    status = "running",
    docs = "/swagger",
    endpoints = new[]
    {
        "GET /health",
        "GET /api/transactions",
        "GET /api/transactions/{id}",
        "POST /api/transactions",
        "PUT /api/transactions/{id}",
        "DELETE /api/transactions/{id}",
        "GET /api/transactions/summary"
    }
}));

app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow }));

app.MapControllers();

app.Run();
