# API image (TSD §8.1). Build context: housing-scheme-tracker-backend/
#   docker build -f housing-scheme-tracker-backend/Dockerfile .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG APP_VERSION=0.0.0
WORKDIR /src

# Restore first, so the package layer is cached until a project file changes.
COPY Directory.Build.props ./
COPY housing-scheme-tracker-common/housing-scheme-tracker-common.csproj housing-scheme-tracker-common/
COPY housing-scheme-tracker-dal/housing-scheme-tracker-dal.csproj housing-scheme-tracker-dal/
COPY housing-scheme-tracker-bal/housing-scheme-tracker-bal.csproj housing-scheme-tracker-bal/
COPY housing-scheme-tracker-backend/housing-scheme-tracker-backend.csproj housing-scheme-tracker-backend/
RUN dotnet restore housing-scheme-tracker-backend/housing-scheme-tracker-backend.csproj

COPY housing-scheme-tracker-common/ housing-scheme-tracker-common/
COPY housing-scheme-tracker-dal/ housing-scheme-tracker-dal/
COPY housing-scheme-tracker-bal/ housing-scheme-tracker-bal/
COPY housing-scheme-tracker-backend/ housing-scheme-tracker-backend/
RUN dotnet publish housing-scheme-tracker-backend/housing-scheme-tracker-backend.csproj \
        --configuration Release \
        --no-restore \
        --output /app \
        -p:InformationalVersion=${APP_VERSION} \
        -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS runtime
ARG APP_VERSION=0.0.0
ARG GIT_SHA=unknown
LABEL org.opencontainers.image.title="housing-scheme-tracker-api" \
      org.opencontainers.image.version="${APP_VERSION}" \
      org.opencontainers.image.revision="${GIT_SHA}"

WORKDIR /app
COPY --from=build /app ./

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

# Chiseled images run as the non-root `app` user (UID 1654) by default.
HEALTHCHECK --interval=15s --timeout=5s --start-period=20s --retries=3 \
    CMD ["dotnet", "housing-scheme-tracker-backend.dll", "--healthcheck"]

ENTRYPOINT ["dotnet", "housing-scheme-tracker-backend.dll"]
