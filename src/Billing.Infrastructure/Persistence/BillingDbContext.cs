using Billing.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Persistence;

public class BillingDbContext : DbContext
{
    public BillingDbContext(DbContextOptions<BillingDbContext> options) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>(b =>
        {
            b.HasKey(c => c.Id);
            b.Property(c => c.Name).HasMaxLength(200).IsRequired();
            b.Property(c => c.Email).HasMaxLength(320).IsRequired();
            b.HasIndex(c => c.Email).IsUnique();
            b.HasMany(c => c.Subscriptions)
                .WithOne(s => s.Customer)
                .HasForeignKey(s => s.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Subscription>(b =>
        {
            b.HasKey(s => s.Id);
            b.Property(s => s.PlanCode).HasMaxLength(50).IsRequired();
            b.Property(s => s.Currency).HasMaxLength(3).IsRequired();
            b.Property(s => s.PriceAmount).HasPrecision(18, 2);
            b.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
            b.Property(s => s.Interval).HasConversion<string>().HasMaxLength(20);
            b.HasMany(s => s.Invoices)
                .WithOne(i => i.Subscription)
                .HasForeignKey(i => i.SubscriptionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Invoice>(b =>
        {
            b.HasKey(i => i.Id);
            b.Property(i => i.Number).HasMaxLength(30).IsRequired();
            b.HasIndex(i => i.Number).IsUnique();
            b.Property(i => i.Currency).HasMaxLength(3).IsRequired();
            b.Property(i => i.Amount).HasPrecision(18, 2);
            b.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
            b.HasMany(i => i.Lines)
                .WithOne(l => l.Invoice)
                .HasForeignKey(l => l.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InvoiceLine>(b =>
        {
            b.HasKey(l => l.Id);
            b.Property(l => l.Description).HasMaxLength(200).IsRequired();
            b.Property(l => l.UnitAmount).HasPrecision(18, 2);
            b.Ignore(l => l.LineTotal);
        });
    }
}
