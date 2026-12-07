using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopSphere.Core.Entities;

namespace ShopSphere.Data.Configurations;

/// <summary>Result shape of dbo.usp_GetTopProducts; not mapped to a table.</summary>
public class TopProductRowConfiguration : IEntityTypeConfiguration<TopProductRow>
{
    public void Configure(EntityTypeBuilder<TopProductRow> builder)
    {
        builder.HasNoKey().ToView(null);
        builder.Property(r => r.Revenue).HasPrecision(18, 2);
    }
}

public class OrderSummaryViewConfiguration : IEntityTypeConfiguration<OrderSummaryView>
{
    public void Configure(EntityTypeBuilder<OrderSummaryView> builder)
    {
        builder.HasNoKey().ToView("vw_OrderSummary");
        builder.Property(r => r.TotalAmount).HasPrecision(18, 2);
    }
}
