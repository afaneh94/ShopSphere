using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace ShopSphere.Services.Diagnostics;

/// <summary>
/// Business-level telemetry. Technical signals (HTTP, SQL, runtime) come from OpenTelemetry instrumentation;
/// these instruments answer product questions: how many orders, how long checkout takes, how it fails.
/// </summary>
public sealed class ShopSphereTelemetry
{
    public const string Name = "ShopSphere";

    /// <summary>Spans for work that does not start from an HTTP request (background jobs, outbox dispatch).</summary>
    public static readonly ActivitySource ActivitySource = new(Name);

    private readonly Counter<long> _ordersPlaced;
    private readonly Histogram<double> _orderValue;
    private readonly Histogram<double> _checkoutDuration;

    public ShopSphereTelemetry(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(Name);
        _ordersPlaced = meter.CreateCounter<long>("shopsphere.orders.placed", unit: "{order}",
            description: "Orders successfully placed through checkout.");
        _orderValue = meter.CreateHistogram<double>("shopsphere.orders.value", unit: "USD",
            description: "Total amount of placed orders.");
        _checkoutDuration = meter.CreateHistogram<double>("shopsphere.checkout.duration", unit: "s",
            description: "Server-side checkout duration by outcome (placed, rejected, conflict).");
    }

    public void OrderPlaced(decimal totalAmount)
    {
        _ordersPlaced.Add(1);
        _orderValue.Record((double)totalAmount);
    }

    public void CheckoutCompleted(string outcome, TimeSpan elapsed) =>
        _checkoutDuration.Record(elapsed.TotalSeconds, new KeyValuePair<string, object?>("outcome", outcome));
}

public static class CheckoutOutcome
{
    public const string Placed = "placed";
    public const string Rejected = "rejected";
    public const string Conflict = "conflict";
}
