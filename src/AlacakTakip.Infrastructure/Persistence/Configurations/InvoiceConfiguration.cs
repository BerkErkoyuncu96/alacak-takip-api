using AlacakTakip.Domain.Customers;
using AlacakTakip.Domain.Invoices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlacakTakip.Infrastructure.Persistence.Configurations;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Number).HasMaxLength(50).IsRequired();
        builder.ComplexProperty(x => x.Amount, m => m.MapMoney("Amount", "Currency"));
        builder.ComplexProperty(x => x.PaidAmount, m => m.MapMoney("PaidAmount", "PaidCurrency"));
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.Ignore(x => x.RemainingAmount);
        builder.Ignore(x => x.IsFullyPaid);

        builder.HasOne<Customer>()
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        // Aynı caride aynı fatura numarası iki kez olamaz.
        builder.HasIndex(x => new { x.CustomerId, x.Number }).IsUnique();
        // Aging raporu ve mahsup "carinin faturaları, vadeye göre" sorgular.
        builder.HasIndex(x => new { x.CustomerId, x.DueDate });
    }
}
