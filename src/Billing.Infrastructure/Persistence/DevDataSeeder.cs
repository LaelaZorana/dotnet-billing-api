using Billing.Domain.Entities;

namespace Billing.Infrastructure.Persistence;

/// <summary>
/// Populates a development database with realistic looking billing data.
/// Every name and email here is fictional, and the domains are reserved
/// example domains so nothing points at a real inbox.
/// </summary>
public static class DevDataSeeder
{
    private sealed record Plan(string Code, decimal MonthlyPrice, BillingInterval Interval);

    private static readonly Plan[] Plans =
    {
        new("starter-monthly", 19.00m, BillingInterval.Monthly),
        new("growth-monthly", 49.00m, BillingInterval.Monthly),
        new("scale-monthly", 129.00m, BillingInterval.Monthly),
        new("growth-yearly", 490.00m, BillingInterval.Yearly),
        new("scale-yearly", 1290.00m, BillingInterval.Yearly),
    };

    private static readonly (string Name, string Email)[] People =
    {
        ("Maya Okonkwo", "maya.okonkwo@example.com"),
        ("Daniel Whitfield", "daniel.whitfield@example.com"),
        ("Priya Raghunathan", "priya.raghunathan@example.org"),
        ("Tomasz Kowalczyk", "tomasz.kowalczyk@example.com"),
        ("Elena Vasquez", "elena.vasquez@example.net"),
        ("Marcus Lindqvist", "marcus.lindqvist@example.com"),
        ("Aisha Bello", "aisha.bello@example.org"),
        ("Jonah Petersen", "jonah.petersen@example.com"),
        ("Sofia Marchetti", "sofia.marchetti@example.net"),
        ("Ravi Chandrasekaran", "ravi.chandrasekaran@example.com"),
        ("Hannah Osei", "hannah.osei@example.org"),
        ("Lukas Brenner", "lukas.brenner@example.com"),
        ("Ingrid Halvorsen", "ingrid.halvorsen@example.net"),
        ("Carlos Menendez", "carlos.menendez@example.com"),
        ("Yuki Tanabe", "yuki.tanabe@example.org"),
        ("Fatima Al-Rashid", "fatima.alrashid@example.com"),
        ("Owen Gallagher", "owen.gallagher@example.net"),
        ("Nadia Petrova", "nadia.petrova@example.com"),
        ("Samuel Adeyemi", "samuel.adeyemi@example.org"),
        ("Greta Johansson", "greta.johansson@example.com"),
    };

    public static void Seed(BillingDbContext db, DateTime nowUtc)
    {
        // A fixed seed keeps reruns deterministic, so two people looking at
        // the same seeded database see the same records.
        var rng = new Random(20260815);
        var invoiceSequence = 0;
        var customers = new List<Customer>();

        foreach (var (name, email) in People)
        {
            var signupDaysAgo = rng.Next(120, 400);
            var customer = new Customer
            {
                Name = name,
                Email = email,
                CreatedAtUtc = nowUtc.AddDays(-signupDaysAgo),
            };

            var plan = Plans[rng.Next(Plans.Length)];
            var subscription = new Subscription
            {
                CustomerId = customer.Id,
                PlanCode = plan.Code,
                PriceAmount = plan.MonthlyPrice,
                Interval = plan.Interval,
                StartDateUtc = customer.CreatedAtUtc.AddDays(rng.Next(0, 3)),
            };

            // Roughly 60% active, 20% cancelled, 20% past due.
            var roll = rng.Next(10);
            if (roll < 2)
            {
                subscription.Status = SubscriptionStatus.Cancelled;
                subscription.CancelledAtUtc = nowUtc.AddDays(-rng.Next(10, 90));
            }
            else if (roll < 4)
            {
                subscription.Status = SubscriptionStatus.PastDue;
            }

            var months = plan.Interval == BillingInterval.Yearly ? 1 : rng.Next(3, 6);
            for (var m = months; m >= 1; m--)
            {
                var issued = nowUtc.AddMonths(-m).AddDays(rng.Next(0, 5));
                if (subscription.CancelledAtUtc is { } cancelled && issued > cancelled)
                {
                    continue;
                }

                var invoice = new Invoice
                {
                    SubscriptionId = subscription.Id,
                    Number = $"INV-{issued:yyyyMM}-{++invoiceSequence:D5}",
                    Currency = subscription.Currency,
                    IssuedAtUtc = issued,
                    DueAtUtc = issued.AddDays(30),
                };

                invoice.Lines.Add(new InvoiceLine
                {
                    InvoiceId = invoice.Id,
                    Description = $"{plan.Code} plan ({issued:MMM yyyy})",
                    Quantity = 1,
                    UnitAmount = plan.MonthlyPrice,
                });

                if (rng.Next(10) < 4)
                {
                    var extraSeats = rng.Next(1, 6);
                    invoice.Lines.Add(new InvoiceLine
                    {
                        InvoiceId = invoice.Id,
                        Description = $"Additional seats x{extraSeats}",
                        Quantity = extraSeats,
                        UnitAmount = 8.00m,
                    });
                }

                if (rng.Next(10) < 3)
                {
                    invoice.Lines.Add(new InvoiceLine
                    {
                        InvoiceId = invoice.Id,
                        Description = "Metered API usage overage",
                        Quantity = 1,
                        UnitAmount = Math.Round((decimal)(rng.NextDouble() * 40 + 5), 2),
                    });
                }

                invoice.Amount = invoice.Lines.Sum(l => l.LineTotal);

                // Older invoices are usually paid. The newest invoice on a past
                // due subscription stays open, which is what makes it past due.
                var isLatest = m == 1;
                if (subscription.Status == SubscriptionStatus.PastDue && isLatest)
                {
                    // leave open
                }
                else if (rng.Next(10) < 8)
                {
                    invoice.MarkPaid(issued.AddDays(rng.Next(1, 25)));
                }

                subscription.Invoices.Add(invoice);
            }

            customer.Subscriptions.Add(subscription);
            customers.Add(customer);
        }

        db.Customers.AddRange(customers);
        db.SaveChanges();
    }
}
