# Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/ ./src/
RUN dotnet publish src/SaigonBite.Web/SaigonBite.Web.csproj -c Release -o /app

# Run
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# Render passes the port in $PORT (falls back to 8080 locally).
CMD ASPNETCORE_URLS=http://+:${PORT:-8080} dotnet SaigonBite.Web.dll
