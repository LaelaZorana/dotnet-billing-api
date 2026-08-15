using Billing.Application.DTOs;
using Billing.Application.Interfaces;
using Billing.Domain.Entities;

namespace Billing.Application.Services;

public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message) { }
}

public class ConflictException : Exception
{
    public ConflictException(string message) : base(message) { }
}

public class CustomerService
{
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _uow;

    public CustomerService(ICustomerRepository customers, IUnitOfWork uow)
    {
        _customers = customers;
        _uow = uow;
    }

    public async Task<CustomerResponse> CreateAsync(CreateCustomerRequest request, CancellationToken ct = default)
    {
        var existing = await _customers.GetByEmailAsync(request.Email, ct);
        if (existing is not null)
        {
            throw new ConflictException($"A customer with email '{request.Email}' already exists.");
        }

        var customer = new Customer { Name = request.Name.Trim(), Email = request.Email.Trim().ToLowerInvariant() };
        await _customers.AddAsync(customer, ct);
        await _uow.SaveChangesAsync(ct);
        return ToResponse(customer);
    }

    public async Task<CustomerResponse> GetAsync(Guid id, CancellationToken ct = default)
    {
        var customer = await _customers.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Customer '{id}' was not found.");
        return ToResponse(customer);
    }

    public async Task<IReadOnlyList<CustomerResponse>> ListAsync(CancellationToken ct = default)
    {
        var customers = await _customers.ListAsync(ct);
        return customers.Select(ToResponse).ToList();
    }

    private static CustomerResponse ToResponse(Customer c) => new(c.Id, c.Name, c.Email, c.CreatedAtUtc);
}

public class SubscriptionService
{
    private readonly ISubscriptionRepository _subscriptions;
    private readonly ICustomerRepository _customers;
    private readonly IInvoiceRepository _invoices;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;

    public SubscriptionService(
        ISubscriptionRepository subscriptions,
        ICustomerRepository customers,
        IInvoiceRepository invoices,
        IUnitOfWork uow,
        IClock clock)
    {
        _subscriptions = subscriptions;
        _customers = customers;
        _invoices = invoices;
        _uow = uow;
        _clock = clock;
    }

    public async Task<SubscriptionResponse> CreateAsync(CreateSubscriptionRequest request, CancellationToken ct = default)
    {
        _ = await _customers.GetByIdAsync(request.CustomerId, ct)
            ?? throw new NotFoundException($"Customer '{request.CustomerId}' was not found.");

        var subscription = new Subscription
        {
            CustomerId = request.CustomerId,
            PlanCode = request.PlanCode.Trim(),
            PriceAmount = request.PriceAmount,
            Currency = request.Currency.Trim().ToUpperInvariant(),
            Interval = request.Interval,
            StartDateUtc = _clock.UtcNow
        };

        await _subscriptions.AddAsync(subscription, ct);
        await _uow.SaveChangesAsync(ct);
        return ToResponse(subscription);
    }

    public async Task<SubscriptionResponse> GetAsync(Guid id, CancellationToken ct = default)
    {
        var subscription = await _subscriptions.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Subscription '{id}' was not found.");
        return ToResponse(subscription);
    }

    public async Task<SubscriptionResponse> CancelAsync(Guid id, CancellationToken ct = default)
    {
        var subscription = await _subscriptions.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Subscription '{id}' was not found.");

        if (subscription.Status == SubscriptionStatus.Cancelled)
        {
            throw new ConflictException($"Subscription '{id}' is already cancelled.");
        }

        subscription.Cancel(_clock.UtcNow);
        await _uow.SaveChangesAsync(ct);
        return ToResponse(subscription);
    }

    public async Task<InvoiceResponse> GenerateInvoiceAsync(Guid subscriptionId, CancellationToken ct = default)
    {
        var subscription = await _subscriptions.GetByIdAsync(subscriptionId, ct)
            ?? throw new NotFoundException($"Subscription '{subscriptionId}' was not found.");

        if (subscription.Status == SubscriptionStatus.Cancelled)
        {
            throw new ConflictException("Cannot invoice a cancelled subscription.");
        }

        var now = _clock.UtcNow;
        var sequence = await _invoices.CountAsync(ct) + 1;
        var invoice = new Invoice
        {
            SubscriptionId = subscription.Id,
            Number = $"INV-{now:yyyyMM}-{sequence:D5}",
            Amount = subscription.PriceAmount,
            Currency = subscription.Currency,
            IssuedAtUtc = now,
            DueAtUtc = now.AddDays(30)
        };

        await _invoices.AddAsync(invoice, ct);
        await _uow.SaveChangesAsync(ct);
        return ToInvoiceResponse(invoice);
    }

    public async Task<IReadOnlyList<InvoiceResponse>> ListInvoicesAsync(Guid subscriptionId, CancellationToken ct = default)
    {
        _ = await _subscriptions.GetByIdAsync(subscriptionId, ct)
            ?? throw new NotFoundException($"Subscription '{subscriptionId}' was not found.");
        var invoices = await _invoices.ListBySubscriptionAsync(subscriptionId, ct);
        return invoices.Select(ToInvoiceResponse).ToList();
    }

    private static SubscriptionResponse ToResponse(Subscription s) =>
        new(s.Id, s.CustomerId, s.PlanCode, s.PriceAmount, s.Currency, s.Interval, s.Status, s.StartDateUtc, s.CancelledAtUtc);

    private static InvoiceResponse ToInvoiceResponse(Invoice i) =>
        new(i.Id, i.SubscriptionId, i.Number, i.Amount, i.Currency, i.Status, i.IssuedAtUtc, i.DueAtUtc, i.PaidAtUtc);
}
