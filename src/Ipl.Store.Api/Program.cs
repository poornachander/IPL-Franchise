using Ipl.Store.Api;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<IStore, InMemoryStore>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("client", httpContext =>
    {
        var key = httpContext.Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua : httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
});

var app = builder.Build();

app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault() ?? Guid.NewGuid().ToString();
    context.Response.Headers["X-Correlation-ID"] = correlationId;
    context.Items["CorrelationId"] = correlationId;
    await next();
});

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        var exception = feature?.Error;
        var correlationId = context.Items["CorrelationId"]?.ToString();

        if (exception is ApiException api)
        {
            context.Response.StatusCode = api.Status;
            context.Response.ContentType = "application/problem+json";
            var problem = new ProblemDetails
            {
                Status = api.Status,
                Title = api.Title,
                Detail = api.Message,
                Instance = context.Request.Path,
                Extensions = new Dictionary<string, object?> { ["correlationId"] = correlationId, ["errors"] = api.Errors }
            };
            await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
            return;
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";
        var unexpected = new ProblemDetails
        {
            Status = 500,
            Title = "Unexpected server error",
            Detail = "An unexpected error occurred.",
            Instance = context.Request.Path,
            Extensions = new Dictionary<string, object?> { ["correlationId"] = correlationId }
        };
        await context.Response.WriteAsync(JsonSerializer.Serialize(unexpected));
    });
});

app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthorization();
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapControllers().RequireRateLimiting("client");
app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

app.Run();

public partial class Program;
