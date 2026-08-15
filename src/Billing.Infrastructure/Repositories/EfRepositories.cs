using Billing.Application.Interfaces;
using Billing.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Repositories;

public class CustomerRepository : ICustomerRepository
{
    private readonly BillingDbContext _db;
    public CustomerRepository(BillingDbContext db) => _db = db;

    public Task<Customer?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        _db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<Customer?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        _db.Customers.FirstOrDefaultAsync(c => c.Email == email.Trim().ToLower(), ct);

    public async Task<IReadOnlyList<Customer>> ListAsync(CancellationToken ct = default) =>
        await _db.Customers.AsNoTracking().OrderBy(c => c.CreatedAtUtc).ToListAsync(ct);

    public async Task AddAsync(Customer customer, CancellationToken ct = default) =>
        await _db.Customers.AddAsync(customer, ct);
}

public class SubscriptionRepository : ISubscriptionRepository
{
    private readonly BillingDbContext _db;
    public SubscriptionRepository(BillingDbContext db) => _db = db;

    public Task<Subscription?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        _db.Subscriptions.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<Subscription>> ListByCustomerAsync(Guid customerId, CancellationToken ct = default) =>
        await _db.Subscriptions.AsNoTracking()
            .Where(s => s.CustomerId == customerId)
            .OrderBy(s => s.StartDateUtc)
            .ToListAsync(ct);

    public async Task AddAsync(Subscription subscription, CancellationToken ct = default) =>
        await _db.Subscriptions.AddAsync(subscription, ct);
}

public class InvoiceRepository : IInvoiceRepository
{
    private readonly BillingDbContext _db;
    public InvoiceRepository(BillingDbContext db) => _db = db;

    public Task<Invoice?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        _db.Invoices.FirstOrDefaultAsync(i => i.Id == id, ct);

    public async Task<IReadOnlyList<Invoice>> ListBySubscriptionAsync(Guid subscriptionId, CancellationToken ct = default) =>
        await _db.Invoices.AsNoTracking()
            .Where(i => i.SubscriptionId == subscriptionId)
            .OrderBy(i => i.IssuedAtUtc)
            .ToListAsync(ct);

    public Task<int> CountAsync(CancellationToken ct = default) => _db.Invoices.CountAsync(ct);

    public async Task AddAsync(Invoice invoice, CancellationToken ct = default) =>
        await _db.Invoices.AddAsync(invoice, ct);
}

public class UnitOfWork : IUnitOfWork
{
    private readonly BillingDbContext _db;
    public UnitOfWork(BillingDbContext db) => _db = db;
    public Task SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}
