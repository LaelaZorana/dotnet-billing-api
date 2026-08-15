namespace Billing.Domain.Entities;

public enum SubscriptionStatus
{
    Active,
    Cancelled,
    PastDue
}

public enum BillingInterval
{
    Monthly,
    Yearly
}

public class Subscription
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string PlanCode { get; set; } = string.Empty;
    public decimal PriceAmount { get; set; }
    public string Currency { get; set; } = "USD";
    public BillingInterval Interval { get; set; } = BillingInterval.Monthly;
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;
    public DateTime StartDateUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CancelledAtUtc { get; set; }
    public List<Invoice> Invoices { get; set; } = new();

    public void Cancel(DateTime nowUtc)
    {
        if (Status == SubscriptionStatus.Cancelled)
        {
            throw new InvalidOperationException("Subscription is already cancelled.");
        }

        Status = SubscriptionStatus.Cancelled;
        CancelledAtUtc = nowUtc;
    }
}
