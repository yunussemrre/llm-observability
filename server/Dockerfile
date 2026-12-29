# Build context: the repository root (shared build settings live there).
#   docker build -f server/Dockerfile -t llm-observability-server .

FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

# Restore first: this layer is reused until a project file or package version changes.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY server/src/LlmObservability.Server/LlmObservability.Server.csproj server/src/LlmObservability.Server/
RUN dotnet restore server/src/LlmObservability.Server/LlmObservability.Server.csproj

COPY server/src/ server/src/
RUN dotnet publish server/src/LlmObservability.Server/LlmObservability.Server.csproj \
    --no-restore -c Release -o /app -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
WORKDIR /app
COPY --from=build /app ./

# Non-root user that ships with the image. It listens on 8080 (the image's default port).
USER $APP_UID
EXPOSE 8080

# Migrations run before the server listens, so "healthy" also means the schema is up to date.
HEALTHCHECK --interval=5s --timeout=3s --start-period=60s --retries=5 \
    CMD wget -q -O /dev/null http://127.0.0.1:8080/health || exit 1

ENTRYPOINT ["dotnet", "LlmObservability.Server.dll"]
