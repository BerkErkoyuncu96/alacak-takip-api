using AlacakTakip.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlacakTakip.Infrastructure.Persistence.Configurations;

/// <summary>
/// Money'yi ayrı tablo yerine sahibi olan tablonun iki kolonu olarak saklar (EF Core complex type).
/// decimal(18,2): para için asla float/double kullanılmaz.
/// </summary>
internal static class MoneyMappingExtensions
{
    public static void MapMoney(this ComplexPropertyBuilder<Money> builder, string amountColumn, string currencyColumn)
    {
        builder.Property(m => m.Amount)
            .HasColumnName(amountColumn)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(m => m.Currency)
            .HasColumnName(currencyColumn)
            .HasMaxLength(3)
            .IsFixedLength()
            .IsRequired();
    }
}
