FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Billing.sln ./
COPY src/Billing.Domain/Billing.Domain.csproj src/Billing.Domain/
COPY src/Billing.Application/Billing.Application.csproj src/Billing.Application/
COPY src/Billing.Infrastructure/Billing.Infrastructure.csproj src/Billing.Infrastructure/
COPY src/Billing.Api/Billing.Api.csproj src/Billing.Api/
RUN dotnet restore src/Billing.Api/Billing.Api.csproj

COPY src/ src/
RUN dotnet publish src/Billing.Api/Billing.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

# Health checks are wired at the platform level (ALB target group on AWS,
# App Service health check on Azure) against GET /health. The aspnet runtime
# image has no curl, so there is no Docker-level HEALTHCHECK here.

USER $APP_UID
ENTRYPOINT ["dotnet", "Billing.Api.dll"]
