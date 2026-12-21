# syntax=docker/dockerfile:1
# Builds the HMS API image. Build context is the repository root, because the
# shared .NET settings (global.json, Directory.*.props) live there:
#   docker build -f backend/Dockerfile .

# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, using only the project files, so Docker caches the NuGet
# download layer until a package actually changes.
# .editorconfig carries the analyzer settings (for example: generated migrations are not analysed).
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY backend/src/Hms.Domain/Hms.Domain.csproj backend/src/Hms.Domain/
COPY backend/src/Hms.Application/Hms.Application.csproj backend/src/Hms.Application/
COPY backend/src/Hms.Infrastructure/Hms.Infrastructure.csproj backend/src/Hms.Infrastructure/
COPY backend/src/Hms.Api/Hms.Api.csproj backend/src/Hms.Api/
RUN dotnet restore backend/src/Hms.Api/Hms.Api.csproj

COPY backend/src/ backend/src/
RUN dotnet publish backend/src/Hms.Api/Hms.Api.csproj \
    --configuration Release --no-restore --output /app/publish /p:UseAppHost=false

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
# The image's built-in non-root user; the API never runs as root.
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Hms.Api.dll"]
