using LedgerLens.Api.Domain;
using LedgerLens.Api.Extraction;
using LedgerLens.Api.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LedgerLens.Tests.Integration;

/// <summary>The real app in demo mode (no API key), with an optional fake "live" extractor.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public IDocumentExtractor? LiveExtractor { get; init; }
    public int PerVisitorLimit { get; init; } = 10;
    public TestClock Clock { get; } = TestClock.At(2026, 12, 24);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ANTHROPIC_API_KEY", "");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<DailyQuota>();
            services.AddSingleton(new DailyQuota(PerVisitorLimit, 100, Clock));
            services.RemoveAll<IDocumentExtractor>();
            if (LiveExtractor is not null)
                services.AddSingleton(LiveExtractor);
            else
                services.AddSingleton<IDocumentExtractor>(sp =>
                    new DemoDocumentExtractor(sp.GetRequiredService<LedgerLens.Api.Samples.SampleLibrary>(), TimeSpan.Zero));
        });
    }
}

/// <summary>Stands in for Claude: returns a fixed document, or fails when asked to.</summary>
public sealed class FakeLiveExtractor : IDocumentExtractor
{
    public bool Fail { get; set; }
    public int Calls { get; private set; }
    public string Source => "claude";

    public Task<ExtractedDocument> ExtractAsync(IncomingFile file, CancellationToken cancellationToken)
    {
        Calls++;
        if (Fail) throw new ExtractionException("The AI service returned an error. Please try again.");
        return Task.FromResult(Docs.Valid());
    }
}
