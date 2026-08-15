using Billing.Application.Interfaces;
using Billing.Application.Services;
using Billing.Application.Validation;
using Billing.Infrastructure.Persistence;
using Billing.Infrastructure.Repositories;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, config) => config
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console());

    builder.Services.AddControllers();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
        {
            Title = "Billing API",
            Version = "v1",
            Description = "A subscription billing API with customers, subscriptions, and invoices."
        });
    });

    var connectionString = builder.Configuration.GetConnectionString("Billing") ?? "Data Source=billing.db";
    builder.Services.AddDbContext<BillingDbContext>(options => options.UseSqlite(connectionString));

    builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
    builder.Services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
    builder.Services.AddScoped<IInvoiceRepository, InvoiceRepository>();
    builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
    builder.Services.AddSingleton<IClock, SystemClock>();
    builder.Services.AddScoped<CustomerService>();
    builder.Services.AddScoped<SubscriptionService>();
    builder.Services.AddValidatorsFromAssemblyContaining<CreateCustomerRequestValidator>();

    builder.Services.AddHealthChecks()
        .AddDbContextCheck<BillingDbContext>("database");

    var app = builder.Build();

    if (!app.Environment.IsEnvironment("Testing"))
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();

        if (args.Contains("--seed"))
        {
            if (!app.Environment.IsDevelopment())
            {
                Log.Fatal("--seed only runs in the Development environment.");
                return;
            }

            db.Database.EnsureDeleted();
            db.Database.EnsureCreated();
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            DevDataSeeder.Seed(db, clock.UtcNow);
            Log.Information("Seeded development data: {Customers} customers, {Subscriptions} subscriptions, {Invoices} invoices.",
                db.Customers.Count(), db.Subscriptions.Count(), db.Invoices.Count());
            return;
        }

        db.Database.EnsureCreated();
    }

    app.UseSerilogRequestLogging();
    app.UseSwagger();
    app.UseSwaggerUI();
    app.MapHealthChecks("/health");
    app.MapControllers();

    app.Run();
}
catch (Exception ex) when (ex.GetType().Name is not "HostAbortedException" and not "StopTheHostException")
{
    Log.Fatal(ex, "Host terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program { }
