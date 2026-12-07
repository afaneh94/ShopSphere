# Multi-stage build for the ShopSphere API
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Restore first (cached layer as long as project files don't change)
COPY ShopSphere.sln ./
COPY src/ShopSphere.Core/ShopSphere.Core.csproj src/ShopSphere.Core/
COPY src/ShopSphere.Data/ShopSphere.Data.csproj src/ShopSphere.Data/
COPY src/ShopSphere.Services/ShopSphere.Services.csproj src/ShopSphere.Services/
COPY src/ShopSphere.Api/ShopSphere.Api.csproj src/ShopSphere.Api/
COPY tests/ShopSphere.Tests/ShopSphere.Tests.csproj tests/ShopSphere.Tests/
RUN dotnet restore

COPY . .
RUN dotnet publish src/ShopSphere.Api/ShopSphere.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "ShopSphere.Api.dll"]
