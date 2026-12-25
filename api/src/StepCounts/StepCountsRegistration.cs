// ----------------------------------------------------------------------------
//  StepCountsRegistration - wires the step counts into the app (analytics/02), so
//  Program.cs needs one line. Reuses the telemetry storage account: no new resource.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.StepCounts;

public static class StepCountsRegistration
{
    /// <param name="services">The app's services.</param>
    /// <param name="storageConnectionString">Telemetry storage. Blank means totals stay in memory.</param>
    public static IServiceCollection AddStepCounts(this IServiceCollection services, string? storageConnectionString)
    {
        services.AddSingleton<IStepTotalsStore>(_ => string.IsNullOrWhiteSpace(storageConnectionString)
            ? new InMemoryStepTotalsStore()
            : new TableStorageStepTotalsStore(storageConnectionString));
        services.AddSingleton<StepCounter>();
        services.AddHostedService<StepFlushService>();
        return services;
    }
}
