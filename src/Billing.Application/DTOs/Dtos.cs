using Billing.Domain.Entities;

namespace Billing.Application.DTOs;

public record CreateCustomerRequest(string Name, string Email);

public record CustomerResponse(Guid Id, string Name, string Email, DateTime CreatedAtUtc);

public record CreateSubscriptionRequest(
    Guid CustomerId,
    string PlanCode,
    decimal PriceAmount,
    string Currency,
    BillingInterval Interval);

public record SubscriptionResponse(
    Guid Id,
    Guid CustomerId,
    string PlanCode,
    decimal PriceAmount,
    string Currency,
    BillingInterval Interval,
    SubscriptionStatus Status,
    DateTime StartDateUtc,
    DateTime? CancelledAtUtc);

public record InvoiceResponse(
    Guid Id,
    Guid SubscriptionId,
    string Number,
    decimal Amount,
    string Currency,
    InvoiceStatus Status,
    DateTime IssuedAtUtc,
    DateTime DueAtUtc,
    DateTime? PaidAtUtc);
