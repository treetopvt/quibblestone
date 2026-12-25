// ----------------------------------------------------------------------------
//  StepFlushService - saves the counted steps every few seconds, and once more when the
//  app shuts down cleanly (analytics/02). With nothing counted it touches no storage.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.StepCounts;

public sealed class StepFlushService(StepCounter counter) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await counter.FlushAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutting down. StopAsync does the last save.
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await counter.FlushAsync(cancellationToken);
    }
}
