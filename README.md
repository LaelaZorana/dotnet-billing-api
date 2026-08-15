# Billing API

A subscription billing API in ASP.NET Core 8, built to show how I structure a real backend rather than a demo that only looks finished. It's small on purpose but every layer earns its place, and the whole thing runs offline with SQLite so you can clone it and have it working in under a minute.

## Architecture

People often assume clean architecture means a pile of ceremony for a CRUD app, but the split here is doing real work because each project has one reason to change.

```
src/
  Billing.Domain          Entities and invariants (Customer, Subscription, Invoice)
  Billing.Application     Services, DTOs, validation, repository interfaces
  Billing.Infrastructure  EF Core DbContext, SQLite repositories, unit of work
  Billing.Api             Controllers, DI wiring, Swagger, health checks, Serilog
tests/
  Billing.Tests           xUnit unit tests plus WebApplicationFactory integration tests
```

Dependencies point inward. The Domain knows nothing about EF Core, the Application layer talks to repository interfaces it owns, and Infrastructure implements them with EF Core against SQLite. That's why the unit tests run against small in memory fakes with no database at all, while the integration tests boot the real HTTP pipeline over an in memory SQLite connection.

A few choices worth calling out:

- Enums are stored as strings, so the database stays readable when you open it directly.
- Time comes from an injected `IClock`, which makes invoice numbers and cancellation timestamps deterministic in tests.
- Errors map to RFC 7807 problem details. Validation failures return 400, missing records 404, and business conflicts like double cancelling return 409.
- FluentValidation guards the request DTOs, and the domain entities still enforce their own invariants because input validation isn't the same thing as business rules.

## Endpoints

| Method | Route | What it does |
|--------|-------|--------------|
| POST | /api/customers | Create a customer (email must be unique) |
| GET | /api/customers | List customers |
| GET | /api/customers/{id} | Get one customer |
| POST | /api/subscriptions | Create a subscription for a customer |
| GET | /api/subscriptions/{id} | Get one subscription |
| POST | /api/subscriptions/{id}/cancel | Cancel a subscription |
| POST | /api/subscriptions/{id}/invoices | Generate an invoice for the current period |
| GET | /api/subscriptions/{id}/invoices | List a subscription's invoices |
| GET | /health | Health check, includes a database probe |
| GET | /swagger | Interactive OpenAPI docs |

## Running it

You need the .NET 8 SDK and nothing else. SQLite is bundled.

```bash
dotnet run --project src/Billing.Api
```

Then open http://localhost:5000/swagger (or whatever port Kestrel prints). The database file is created on first run.

### Seeding development data

An empty billing system doesn't tell you much, so there's a dev-only seeder that fills the database with data shaped like real usage:

```bash
dotnet run --project src/Billing.Api -- --seed
```

That drops and recreates the database, writes about 20 customers with fictional names on reserved example domains, one subscription each across five plans, and a few months of invoices with line items (base plan, extra seats, usage overage). Subscription states are mixed, roughly 60% active, 20% cancelled, 20% past due, and older invoices are mostly paid while newer ones stay open. A past due subscription always has its latest invoice open, because that's what past due means. The generator uses a fixed random seed, so reruns produce the same dataset.

The seeder refuses to run outside the Development environment, and it exits after seeding rather than starting the server. Run the normal command afterwards and browse the data through Swagger.

Or with Docker:

```bash
docker build -t billing-api .
docker run -p 8080:8080 billing-api
```

## Testing

```bash
dotnet test
```

That runs 20 tests. The unit tests cover the application services against hand written fakes, so they check behavior like email normalization, invoice numbering, and cancel semantics without touching a database. The integration tests spin up the full app through `WebApplicationFactory` on an in memory SQLite connection and exercise the HTTP layer end to end, including validation failures, 404s, 409 conflicts, and the whole create, invoice, cancel lifecycle.

## CI/CD

`.github/workflows/ci.yml` restores, builds, tests, and publishes the API as a build artifact on every push and pull request. Two deploy jobs sit behind a manual trigger as commented skeletons, one per cloud, because deploy credentials belong in repo secrets and not in a portfolio repo.

## Deploying

Both cloud paths are documented with concrete CLI steps, environment config, secrets handling, and health check wiring:

- [DEPLOY-AWS.md](DEPLOY-AWS.md) covers ECS Fargate with RDS.
- [DEPLOY-AZURE.md](DEPLOY-AZURE.md) covers App Service with Azure SQL.

## License

MIT. See [LICENSE](LICENSE).
