# Build stage
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Copy solution and project files
COPY ClarissaBot.Core/ClarissaBot.Core.csproj ClarissaBot.Core/
COPY ClarissaBot.Api/ClarissaBot.Api.csproj ClarissaBot.Api/

# Restore dependencies
RUN dotnet restore ClarissaBot.Api/ClarissaBot.Api.csproj

# Copy source code
COPY ClarissaBot.Core/ ClarissaBot.Core/
COPY ClarissaBot.Api/ ClarissaBot.Api/

# Build and publish (with restore to ensure all packages are available)
WORKDIR /src/ClarissaBot.Api
RUN dotnet publish -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

COPY --from=build /app/publish .

# Use the built-in non-root user
USER app

# Workstation GC keeps memory use low, and turning diagnostics off allows a read-only file system
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0 \
    DOTNET_EnableDiagnostics=0

EXPOSE 8080

ENTRYPOINT ["dotnet", "ClarissaBot.Api.dll"]
