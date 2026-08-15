using System.Net;
using System.Net.Http.Json;
using Billing.Application.DTOs;
using Billing.Domain.Entities;

namespace Billing.Tests.Integration;

public class ApiIntegrationTests : IClassFixture<BillingApiFactory>
{
    private readonly HttpClient _client;

    public ApiIntegrationTests(BillingApiFactory factory) => _client = factory.CreateClient();

    private async Task<CustomerResponse> CreateCustomerAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/customers", new CreateCustomerRequest("Test User", email));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CustomerResponse>())!;
    }

    private async Task<SubscriptionResponse> CreateSubscriptionAsync(Guid customerId)
    {
        var request = new CreateSubscriptionRequest(customerId, "pro-monthly", 29.99m, "USD", BillingInterval.Monthly);
        var response = await _client.PostAsJsonAsync("/api/subscriptions", request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SubscriptionResponse>())!;
    }

    [Fact]
    public async Task HealthCheck_ReturnsHealthy()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SwaggerDocument_IsServed()
    {
        var response = await _client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CreateCustomer_Returns201_WithLocationHeader()
    {
        var response = await _client.PostAsJsonAsync("/api/customers",
            new CreateCustomerRequest("Grace Hopper", "grace@example.com"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var body = await response.Content.ReadFromJsonAsync<CustomerResponse>();
        Assert.NotNull(body);
        Assert.Equal("grace@example.com", body!.Email);
    }

    [Fact]
    public async Task CreateCustomer_InvalidEmail_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/customers",
            new CreateCustomerRequest("Bad Email", "not-an-email"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateCustomer_DuplicateEmail_Returns409()
    {
        await CreateCustomerAsync("dupe@example.com");
        var response = await _client.PostAsJsonAsync("/api/customers",
            new CreateCustomerRequest("Dupe", "dupe@example.com"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task GetCustomer_Unknown_Returns404()
    {
        var response = await _client.GetAsync($"/api/customers/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SubscriptionLifecycle_CreateInvoiceCancel_Succeeds()
    {
        var customer = await CreateCustomerAsync("lifecycle@example.com");
        var subscription = await CreateSubscriptionAsync(customer.Id);
        Assert.Equal(SubscriptionStatus.Active, subscription.Status);

        var invoiceResponse = await _client.PostAsync($"/api/subscriptions/{subscription.Id}/invoices", null);
        Assert.Equal(HttpStatusCode.Created, invoiceResponse.StatusCode);
        var invoice = await invoiceResponse.Content.ReadFromJsonAsync<InvoiceResponse>();
        Assert.Equal(29.99m, invoice!.Amount);

        var listResponse = await _client.GetAsync($"/api/subscriptions/{subscription.Id}/invoices");
        var invoices = await listResponse.Content.ReadFromJsonAsync<List<InvoiceResponse>>();
        Assert.Single(invoices!);

        var cancelResponse = await _client.PostAsync($"/api/subscriptions/{subscription.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);
        var cancelled = await cancelResponse.Content.ReadFromJsonAsync<SubscriptionResponse>();
        Assert.Equal(SubscriptionStatus.Cancelled, cancelled!.Status);

        var secondCancel = await _client.PostAsync($"/api/subscriptions/{subscription.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, secondCancel.StatusCode);

        var invoiceAfterCancel = await _client.PostAsync($"/api/subscriptions/{subscription.Id}/invoices", null);
        Assert.Equal(HttpStatusCode.Conflict, invoiceAfterCancel.StatusCode);
    }

    [Fact]
    public async Task CreateSubscription_UnknownCustomer_Returns404()
    {
        var request = new CreateSubscriptionRequest(Guid.NewGuid(), "pro", 10m, "USD", BillingInterval.Monthly);
        var response = await _client.PostAsJsonAsync("/api/subscriptions", request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateSubscription_InvalidPrice_Returns400()
    {
        var customer = await CreateCustomerAsync("price@example.com");
        var request = new CreateSubscriptionRequest(customer.Id, "pro", -5m, "USD", BillingInterval.Monthly);
        var response = await _client.PostAsJsonAsync("/api/subscriptions", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
