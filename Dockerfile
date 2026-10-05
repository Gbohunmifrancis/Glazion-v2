FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app

# Copy sln and csproj files for layer caching
COPY *.slnx .
COPY src/Glazion.Domain/Glazion.Domain.csproj src/Glazion.Domain/
COPY src/Glazion.Application/Glazion.Application.csproj src/Glazion.Application/
COPY src/Glazion.Infrastructure/Glazion.Infrastructure.csproj src/Glazion.Infrastructure/
COPY src/Glazion.Api/Glazion.Api.csproj src/Glazion.Api/
COPY tests/Glazion.Application.Tests/Glazion.Application.Tests.csproj tests/Glazion.Application.Tests/

RUN dotnet restore

# Copy all source code and build
COPY . .
WORKDIR /app/src/Glazion.Api
RUN dotnet publish -c Release -o /out /p:UseAppHost=false

# Runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

# Add curl for docker healthchecks
RUN apk add --no-cache curl

# Run as non-root user
RUN adduser -D -u 1000 appuser
USER appuser

COPY --from=build --chown=appuser:appuser /out .

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

ENTRYPOINT ["dotnet", "Glazion.Api.dll"]
