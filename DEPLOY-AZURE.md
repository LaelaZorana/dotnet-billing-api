# Deploying to Azure (App Service + Azure SQL)

You might expect Azure to need a container pipeline like the AWS path, but App Service can run the framework dependent publish output directly, so the fastest route is a zip deploy with no Docker involved. If you'd rather run the container image from the repo's Dockerfile, App Service supports that too and the steps at the end cover it.

Prerequisites: the `az` CLI logged in (`az login`) with a subscription selected, plus the .NET 8 SDK for the publish step.

## 1. Resource group and App Service plan

```bash
LOCATION=eastus
RG=billing-rg

az group create --name $RG --location $LOCATION
az appservice plan create --name billing-plan --resource-group $RG \
  --sku B1 --is-linux
az webapp create --name billing-api-prod --resource-group $RG \
  --plan billing-plan --runtime "DOTNETCORE:8.0"
```

B1 is the cheapest tier that supports always on, which matters because a cold app fails its first health probe.

## 2. Create the database

Same story as the AWS doc: SQLite is for local dev, so production points EF Core at Azure SQL. Switching means adding the `Microsoft.EntityFrameworkCore.SqlServer` package and swapping `UseSqlite` for `UseSqlServer` in `Program.cs`, which is the whole change because everything else talks to interfaces.

```bash
SQL_PASSWORD=$(openssl rand -base64 24)

az sql server create --name billing-sql-prod --resource-group $RG \
  --location $LOCATION --admin-user billing_admin \
  --admin-password "$SQL_PASSWORD"

az sql db create --resource-group $RG --server billing-sql-prod \
  --name billing --service-objective Basic

az sql server firewall-rule create --resource-group $RG \
  --server billing-sql-prod --name AllowAzureServices \
  --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0
```

That firewall rule allows Azure services to reach the server, which is what lets App Service connect. For anything beyond a portfolio deploy you'd use a private endpoint instead.

## 3. Secrets handling

Don't put the connection string in appsettings or in the repo. App Service application settings are injected as environment variables, and the `ConnectionStrings__Billing` name maps straight onto the app's `ConnectionStrings:Billing` config key.

```bash
az webapp config appsettings set --name billing-api-prod --resource-group $RG \
  --settings \
  ASPNETCORE_ENVIRONMENT=Production \
  ConnectionStrings__Billing="Server=tcp:billing-sql-prod.database.windows.net,1433;Database=billing;User ID=billing_admin;Password=$SQL_PASSWORD;Encrypt=true;"
```

The cleaner setup is Key Vault references, where the app setting holds a pointer and the secret lives in the vault:

```bash
az keyvault create --name billing-kv-prod --resource-group $RG --location $LOCATION
az keyvault secret set --vault-name billing-kv-prod \
  --name BillingConnectionString --value "<connection-string>"

az webapp identity assign --name billing-api-prod --resource-group $RG
az keyvault set-policy --name billing-kv-prod \
  --object-id <principal-id-from-previous-command> \
  --secret-permissions get

az webapp config appsettings set --name billing-api-prod --resource-group $RG \
  --settings ConnectionStrings__Billing="@Microsoft.KeyVault(SecretUri=https://billing-kv-prod.vault.azure.net/secrets/BillingConnectionString/)"
```

## 4. Publish and deploy

```bash
dotnet publish src/Billing.Api/Billing.Api.csproj -c Release -o publish
cd publish && zip -r ../app.zip . && cd ..

az webapp deploy --name billing-api-prod --resource-group $RG \
  --src-path app.zip --type zip
```

## 5. Health check wiring

App Service has a built in health check feature that pings a path you choose and pulls unhealthy instances out of rotation, so point it at the app's `/health` endpoint, which already includes the EF Core database probe.

```bash
az webapp config set --name billing-api-prod --resource-group $RG \
  --generic-configurations '{"healthCheckPath": "/health"}'
az webapp config set --name billing-api-prod --resource-group $RG --always-on true
```

Verify the deploy:

```bash
curl https://billing-api-prod.azurewebsites.net/health
# expected: Healthy
```

## 6. Container variant

If you want parity with the AWS path, push the Dockerfile image to Azure Container Registry and run that instead:

```bash
az acr create --name billingacr --resource-group $RG --sku Basic --admin-enabled true
az acr build --registry billingacr --image billing-api:v1 .

az webapp create --name billing-api-prod --resource-group $RG \
  --plan billing-plan --deployment-container-image-name billingacr.azurecr.io/billing-api:v1
az webapp config appsettings set --name billing-api-prod --resource-group $RG \
  --settings WEBSITES_PORT=8080
```

The commented `deploy-azure` job in `.github/workflows/ci.yml` automates the zip deploy once you add an `AZURE_CREDENTIALS` service principal secret to the repo, which you create with `az ad sp create-for-rbac --sdk-auth` scoped to the resource group.
