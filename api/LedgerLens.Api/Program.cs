using Anthropic;
using LedgerLens.Api;
using LedgerLens.Api.Endpoints;
using LedgerLens.Api.Extraction;
using LedgerLens.Api.Infrastructure;
using LedgerLens.Api.Review;
using LedgerLens.Api.Samples;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ExtractionOptions>(builder.Configuration.GetSection(ExtractionOptions.Section));
builder.Services.ConfigureHttpJsonOptions(o => Json.Configure(o.SerializerOptions));
builder.Services.AddProblemDetails();

var maxMb = builder.Configuration.GetValue($"{ExtractionOptions.Section}:MaxFileSizeMb", 5);
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = (maxMb + 1) * 1024L * 1024L);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = (maxMb + 2) * 1024L * 1024L);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SampleLibrary>();
builder.Services.AddSingleton<DocumentChecker>();
builder.Services.AddSingleton(sp =>
{
    var o = sp.GetRequiredService<IOptions<ExtractionOptions>>().Value;
    return new DailyQuota(o.DailyLimitPerVisitor, o.DailyLimitGlobal, sp.GetRequiredService<TimeProvider>());
});

// Live mode reads documents with Claude; demo mode returns prepared results for the samples.
var extraction = builder.Configuration.GetSection(ExtractionOptions.Section).Get<ExtractionOptions>() ?? new();
var mode = extraction.ResolveMode(builder.Configuration["ANTHROPIC_API_KEY"]);
if (mode == ExtractionMode.Live)
{
    builder.Services.AddSingleton(_ => new AnthropicClient());
    builder.Services.AddSingleton<IDocumentExtractor, ClaudeDocumentExtractor>();
}
else
{
    builder.Services.AddSingleton<IDocumentExtractor>(sp => new DemoDocumentExtractor(sp.GetRequiredService<SampleLibrary>()));
}

// On hosts that put a proxy in front of the app (Render, Fly.io, Azure), the visitor's IP
// arrives in X-Forwarded-For. Trust it only when configured, or anyone could fake it.
if (builder.Configuration.GetValue<bool>("Proxy:TrustForwardedHeaders"))
{
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.ForwardLimit = 1;
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
    });
}

builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
{
    var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    if (origins.Length > 0) p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
}));

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Proxy:TrustForwardedHeaders")) app.UseForwardedHeaders();

app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new { error = "Something went wrong on the server. Please try again." });
}));

app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    await next();
});

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));
app.MapApi();

// Unknown API paths get a JSON 404; any other path is handled by the Angular app,
// whose build is copied into wwwroot for production.
app.MapFallback("/api/{**path}", () => Results.Json(new { error = "Not found." }, statusCode: StatusCodes.Status404NotFound));
app.MapFallbackToFile("index.html");

app.Logger.LogInformation("LedgerLens is running in {Mode} mode", mode == ExtractionMode.Live ? "live" : "demo");
app.Run();

public partial class Program;
