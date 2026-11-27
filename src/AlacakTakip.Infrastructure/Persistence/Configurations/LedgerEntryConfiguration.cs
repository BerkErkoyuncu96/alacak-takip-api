using AlacakTakip.Domain.Customers;
using AlacakTakip.Domain.Ledger;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlacakTakip.Infrastructure.Persistence.Configurations;

internal sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        builder.ToTable("LedgerEntries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.ComplexProperty(x => x.Amount, m => m.MapMoney("Amount", "Currency"));
        builder.Property(x => x.Direction).HasConversion<string>().HasMaxLength(10);
        builder.Property(x => x.Source).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Description).HasMaxLength(250).IsRequired();
        builder.Property(x => x.EntryDate).IsRequired();

        builder.HasOne<Customer>()
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        // Hesap ekstresi: "carinin hareketleri, tarih sırasıyla".
        builder.HasIndex(x => new { x.CustomerId, x.EntryDate });
        // "Bu faturanın/tahsilatın kaydı hangisi?" sorusu ve ters kayıt bulma.
        builder.HasIndex(x => new { x.Source, x.SourceId });
    }
}
