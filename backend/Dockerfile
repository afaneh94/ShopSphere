# syntax=docker/dockerfile:1
# Multi-stage build for the ShopSphere API: SDK image to build, slim ASP.NET runtime image to run.
# Build context is the repository root so the shared .editorconfig (analyzer severities) applies:
#   docker build -f backend/Dockerfile -t shopsphere-api .

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Restore in its own layer: only invalidated when project files or central package versions change.
COPY backend/Directory.Build.props backend/Directory.Packages.props backend/
COPY backend/src/ShopSphere.Core/ShopSphere.Core.csproj backend/src/ShopSphere.Core/
COPY backend/src/ShopSphere.Data/ShopSphere.Data.csproj backend/src/ShopSphere.Data/
COPY backend/src/ShopSphere.Services/ShopSphere.Services.csproj backend/src/ShopSphere.Services/
COPY backend/src/ShopSphere.Api/ShopSphere.Api.csproj backend/src/ShopSphere.Api/
RUN dotnet restore backend/src/ShopSphere.Api/ShopSphere.Api.csproj

COPY .editorconfig ./
COPY backend/src/ backend/src/
RUN dotnet publish backend/src/ShopSphere.Api/ShopSphere.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
# curl only serves the container HEALTHCHECK; the aspnet base image ships without an HTTP client.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
# Built-in non-root user of the .NET images (UID 1654).
USER $APP_UID
HEALTHCHECK --interval=15s --timeout=3s --start-period=30s --retries=3 \
    CMD curl --fail --silent http://localhost:8080/health/live || exit 1
ENTRYPOINT ["dotnet", "ShopSphere.Api.dll"]
