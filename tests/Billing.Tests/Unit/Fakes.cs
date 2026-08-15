using Billing.Application.Interfaces;
using Billing.Domain.Entities;

namespace Billing.Tests.Unit;

public class FakeClock : IClock
{
    public DateTime UtcNow { get; set; } = new(2026, 8, 15, 12, 0, 0, DateTimeKind.Utc);
}

public class InMemoryCustomerRepository : ICustomerRepository
{
    public List<Customer> Items { get; } = new();

    public Task<Customer?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(c => c.Id == id));

    public Task<Customer?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(c => c.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<Customer>> ListAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Customer>>(Items.ToList());

    public Task AddAsync(Customer customer, CancellationToken ct = default)
    {
        Items.Add(customer);
        return Task.CompletedTask;
    }
}

public class InMemorySubscriptionRepository : ISubscriptionRepository
{
    public List<Subscription> Items { get; } = new();

    public Task<Subscription?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(s => s.Id == id));

    public Task<IReadOnlyList<Subscription>> ListByCustomerAsync(Guid customerId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Subscription>>(Items.Where(s => s.CustomerId == customerId).ToList());

    public Task AddAsync(Subscription subscription, CancellationToken ct = default)
    {
        Items.Add(subscription);
        return Task.CompletedTask;
    }
}

public class InMemoryInvoiceRepository : IInvoiceRepository
{
    public List<Invoice> Items { get; } = new();

    public Task<Invoice?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(i => i.Id == id));

    public Task<IReadOnlyList<Invoice>> ListBySubscriptionAsync(Guid subscriptionId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Invoice>>(Items.Where(i => i.SubscriptionId == subscriptionId).ToList());

    public Task<int> CountAsync(CancellationToken ct = default) => Task.FromResult(Items.Count);

    public Task AddAsync(Invoice invoice, CancellationToken ct = default)
    {
        Items.Add(invoice);
        return Task.CompletedTask;
    }
}

public class NoOpUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        SaveCount++;
        return Task.CompletedTask;
    }
}
