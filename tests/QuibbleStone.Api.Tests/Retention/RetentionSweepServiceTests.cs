// ----------------------------------------------------------------------------
//  RetentionSweepServiceTests - which stores the daily job may touch, that one failing
//  store does not stop the rest, what it logs, and that the app really starts it
//  (platform-devops/09).
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuibbleStone.Api.PublishedTales;
using QuibbleStone.Api.Retention;
using QuibbleStone.Api.Telemetry;
using QuibbleStone.Api.Vault;

namespace QuibbleStone.Api.Tests.Retention;

public class RetentionSweepServiceTests
{
    [Fact]
    public void Only_stores_with_a_retention_rule_can_be_swept()
    {
        // Adding a type here is a decision to let a daily job delete from it. Purchases,
        // accounts, and the signed-in cloud gallery must never appear.
        var swept = typeof(IExpiringStore).Assembly.GetTypes()
            .Where(type => type.IsClass && type.IsAssignableTo(typeof(IExpiringStore)))
            .Select(type => type.Name).Order();

        Assert.Equal(
            [nameof(InMemoryVaultStore), nameof(TableStoragePublishedTaleStore), nameof(TableStorageTelemetrySink), nameof(TableStorageVaultStore)],
            swept);
    }

    [Fact]
    public async Task One_failing_store_does_not_stop_the_next_and_its_message_is_not_logged()
    {
        var vault = new InMemoryVaultStore();
        await vault.SaveAsync(new VaultTale("vault-id", "tale-id", "A tale", [], "Sam", DateTimeOffset.UtcNow.AddDays(-100)));
        var telemetry = new ExpiringTelemetrySink();
        var log = new ListLogger();

        // Sweep order is vault, tales, telemetry: the failure sits between two that work.
        await new RetentionSweepService(vault, new FailingTaleStore(), telemetry, log).SweepOnceAsync();

        Assert.True(telemetry.Swept);
        Assert.Contains("Retention sweep deleted 1 expired saved stories.", log.Lines);
        Assert.Contains(log.Lines, line => line.Contains("failed for FailingTaleStore (InvalidOperationException"));
        Assert.DoesNotContain(log.Lines, line => line.Contains("vault-id") || line.Contains("tale-id") || line.Contains("secret"));
    }

    [Fact]
    public async Task The_app_starts_the_daily_job()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Development"));

        Assert.Single(factory.Services.GetServices<IHostedService>().OfType<RetentionSweepService>());
    }

    // A published-tale store whose sweep always fails with a message that must stay private.
    private sealed class FailingTaleStore : IPublishedTaleStore, IExpiringStore
    {
        private readonly DisabledPublishedTaleStore _inner = new();

        public Task<IReadOnlyList<DeletedCount>> DeleteExpiredAsync(DateTimeOffset now, CancellationToken ct = default) =>
            throw new InvalidOperationException("secret row key");

        public bool IsEnabled => true;
        public Task PublishAsync(PublishedTale tale, CancellationToken ct = default) => _inner.PublishAsync(tale, ct);
        public Task<PublishedTale?> GetAsync(string slug, CancellationToken ct = default) => _inner.GetAsync(slug, ct);
        public Task RevokeAsync(string slug, CancellationToken ct = default) => _inner.RevokeAsync(slug, ct);
        public Task<TaleModerationState?> ReportAsync(string slug, int threshold, CancellationToken ct = default) => _inner.ReportAsync(slug, threshold, ct);
        public Task<TaleModerationState> GetModerationAsync(string slug, CancellationToken ct = default) => _inner.GetModerationAsync(slug, ct);
        public Task<IReadOnlyList<ReportedTaleView>> ListHiddenAsync(CancellationToken ct = default) => _inner.ListHiddenAsync(ct);
        public Task<bool> ConfirmHiddenAsync(string slug, CancellationToken ct = default) => _inner.ConfirmHiddenAsync(slug, ct);
        public Task<bool> RestoreAsync(string slug, CancellationToken ct = default) => _inner.RestoreAsync(slug, ct);
        public Task<bool> RestoreFromTakedownAsync(string slug, bool confirmed, CancellationToken ct = default) => _inner.RestoreFromTakedownAsync(slug, confirmed, ct);
    }

    private sealed class ExpiringTelemetrySink : ITelemetrySink, IExpiringStore
    {
        public bool Swept { get; private set; }
        public Task RecordServeAsync(ServeEvent serveEvent, CancellationToken ct = default) => Task.CompletedTask;
        public Task RecordFeedbackAsync(FeedbackEvent feedbackEvent, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<DeletedCount>> DeleteExpiredAsync(DateTimeOffset now, CancellationToken ct = default)
        {
            Swept = true;
            return Task.FromResult<IReadOnlyList<DeletedCount>>([]);
        }
    }

    private sealed class ListLogger : ILogger<RetentionSweepService>
    {
        public List<string> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add(formatter(state, exception) + exception);
    }
}
