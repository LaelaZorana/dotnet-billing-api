namespace Billing.Domain.Entities;

public enum InvoiceStatus
{
    Open,
    Paid,
    Void
}

public class Invoice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SubscriptionId { get; set; }
    public Subscription? Subscription { get; set; }
    public string Number { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Open;
    public DateTime IssuedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime DueAtUtc { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public List<InvoiceLine> Lines { get; set; } = new();

    public void MarkPaid(DateTime nowUtc)
    {
        if (Status == InvoiceStatus.Void)
        {
            throw new InvalidOperationException("A void invoice cannot be paid.");
        }

        if (Status == InvoiceStatus.Paid)
        {
            throw new InvalidOperationException("Invoice is already paid.");
        }

        Status = InvoiceStatus.Paid;
        PaidAtUtc = nowUtc;
    }
}
