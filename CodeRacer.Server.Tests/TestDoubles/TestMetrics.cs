using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;

namespace CodeRacer.Server.Tests.TestDoubles;

/// <summary>
/// A meter factory of a test's own. A MetricCollector given the same factory sees only that test's
/// measurements, even while other tests record the same metrics in parallel.
/// </summary>
public static class TestMetrics
{
    public static IMeterFactory CreateMeterFactory() =>
        new ServiceCollection()
            .AddMetrics()
            .BuildServiceProvider()
            .GetRequiredService<IMeterFactory>();
}
