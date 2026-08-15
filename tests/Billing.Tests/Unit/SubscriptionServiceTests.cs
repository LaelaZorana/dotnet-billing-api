using Billing.Application.DTOs;
using Billing.Application.Services;
using Billing.Domain.Entities;

namespace Billing.Tests.Unit;

public class SubscriptionServiceTests
{
    private readonly InMemoryCustomerRepository _customers = new();
    private readonly InMemorySubscriptionRepository _subscriptions = new();
    private readonly InMemoryInvoiceRepository _invoices = new();
    private readonly NoOpUnitOfWork _uow = new();
    private readonly FakeClock _clock = new();
    private readonly SubscriptionService _service;
    private readonly Customer _customer;

    public SubscriptionServiceTests()
    {
        _service = new SubscriptionService(_subscriptions, _customers, _invoices, _uow, _clock);
        _customer = new Customer { Name = "Ada", Email = "ada@example.com" };
        _customers.Items.Add(_customer);
    }

    private CreateSubscriptionRequest ValidRequest() =>
        new(_customer.Id, "pro-monthly", 29.99m, "usd", BillingInterval.Monthly);

    [Fact]
    public async Task CreateAsync_SetsStartDateFromClock_AndUppercasesCurrency()
    {
        var result = await _service.CreateAsync(ValidRequest());

        Assert.Equal(_clock.UtcNow, result.StartDateUtc);
        Assert.Equal("USD", result.Currency);
        Assert.Equal(SubscriptionStatus.Active, result.Status);
    }

    [Fact]
    public async Task CreateAsync_UnknownCustomer_ThrowsNotFound()
    {
        var request = new CreateSubscriptionRequest(Guid.NewGuid(), "pro", 10m, "USD", BillingInterval.Monthly);
        await Assert.ThrowsAsync<NotFoundException>(() => _service.CreateAsync(request));
    }

    [Fact]
    public async Task CancelAsync_MarksCancelled_WithTimestamp()
    {
        var created = await _service.CreateAsync(ValidRequest());

        var cancelled = await _service.CancelAsync(created.Id);

        Assert.Equal(SubscriptionStatus.Cancelled, cancelled.Status);
        Assert.Equal(_clock.UtcNow, cancelled.CancelledAtUtc);
    }

    [Fact]
    public async Task CancelAsync_AlreadyCancelled_ThrowsConflict()
    {
        var created = await _service.CreateAsync(ValidRequest());
        await _service.CancelAsync(created.Id);

        await Assert.ThrowsAsync<ConflictException>(() => _service.CancelAsync(created.Id));
    }

    [Fact]
    public async Task GenerateInvoiceAsync_CreatesSequentialNumber_AndDueDate()
    {
        var created = await _service.CreateAsync(ValidRequest());

        var invoice = await _service.GenerateInvoiceAsync(created.Id);

        Assert.Equal("INV-202608-00001", invoice.Number);
        Assert.Equal(29.99m, invoice.Amount);
        Assert.Equal(_clock.UtcNow.AddDays(30), invoice.DueAtUtc);
        Assert.Equal(InvoiceStatus.Open, invoice.Status);
    }

    [Fact]
    public async Task GenerateInvoiceAsync_CancelledSubscription_ThrowsConflict()
    {
        var created = await _service.CreateAsync(ValidRequest());
        await _service.CancelAsync(created.Id);

        await Assert.ThrowsAsync<ConflictException>(() => _service.GenerateInvoiceAsync(created.Id));
    }

    [Fact]
    public async Task ListInvoicesAsync_ReturnsInvoicesForSubscription()
    {
        var created = await _service.CreateAsync(ValidRequest());
        await _service.GenerateInvoiceAsync(created.Id);
        await _service.GenerateInvoiceAsync(created.Id);

        var invoices = await _service.ListInvoicesAsync(created.Id);

        Assert.Equal(2, invoices.Count);
    }
}
