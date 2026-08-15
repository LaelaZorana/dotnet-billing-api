using Billing.Application.DTOs;
using Billing.Application.Services;
using Billing.Domain.Entities;

namespace Billing.Tests.Unit;

public class CustomerServiceTests
{
    private readonly InMemoryCustomerRepository _repo = new();
    private readonly NoOpUnitOfWork _uow = new();
    private readonly CustomerService _service;

    public CustomerServiceTests() => _service = new CustomerService(_repo, _uow);

    [Fact]
    public async Task CreateAsync_PersistsCustomer_AndNormalizesEmail()
    {
        var result = await _service.CreateAsync(new CreateCustomerRequest("  Ada Lovelace ".Trim(), "Ada@Example.COM"));

        Assert.Equal("Ada Lovelace", result.Name);
        Assert.Equal("ada@example.com", result.Email);
        Assert.Single(_repo.Items);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_DuplicateEmail_ThrowsConflict()
    {
        await _service.CreateAsync(new CreateCustomerRequest("Ada", "ada@example.com"));

        await Assert.ThrowsAsync<ConflictException>(() =>
            _service.CreateAsync(new CreateCustomerRequest("Ada Again", "ada@example.com")));
    }

    [Fact]
    public async Task GetAsync_UnknownId_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ListAsync_ReturnsAllCustomers()
    {
        _repo.Items.Add(new Customer { Name = "A", Email = "a@example.com" });
        _repo.Items.Add(new Customer { Name = "B", Email = "b@example.com" });

        var result = await _service.ListAsync();

        Assert.Equal(2, result.Count);
    }
}
