using System.Diagnostics.Metrics;
using ShopSphere.Services.Diagnostics;

namespace ShopSphere.Tests.Infrastructure;

/// <summary>Real instruments over a throwaway meter factory: metrics are recorded but go nowhere.</summary>
public static class TestTelemetry
{
    public static ShopSphereTelemetry Create() => new(new TestMeterFactory());

    private sealed class TestMeterFactory : IMeterFactory
    {
        public Meter Create(MeterOptions options) => new(options);
        public void Dispose() { }
    }
}
