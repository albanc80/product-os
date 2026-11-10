# syntax=docker/dockerfile:1
# Build context is the Product-OS solution root (see docker-compose.yml).

# ---- Build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first (copy only project files so the restore layer caches on manifest changes).
COPY src/ProductOs.Domain/ProductOs.Domain.csproj                 src/ProductOs.Domain/
COPY src/ProductOs.Application/ProductOs.Application.csproj        src/ProductOs.Application/
COPY src/ProductOs.Infrastructure/ProductOs.Infrastructure.csproj src/ProductOs.Infrastructure/
COPY src/ProductOs.Api/ProductOs.Api.csproj                       src/ProductOs.Api/
RUN dotnet restore src/ProductOs.Api/ProductOs.Api.csproj

# Copy the rest of the sources and publish.
COPY src/ src/
RUN dotnet publish src/ProductOs.Api/ProductOs.Api.csproj -c Release -o /app /p:UseAppHost=false

# ---- Runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# curl is used by the compose healthcheck; run as a non-root user.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -m 0700 /app/local-settings \
    && chown app /app/local-settings

COPY --from=build /app ./
USER app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "ProductOs.Api.dll"]
