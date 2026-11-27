using AlacakTakip.Domain.Customers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlacakTakip.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.TaxNumber).HasMaxLength(11).IsRequired();
        builder.Property(x => x.Iban).HasMaxLength(26);
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => x.TaxNumber).IsUnique();
    }
}
