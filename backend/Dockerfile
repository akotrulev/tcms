# syntax=docker/dockerfile:1.7
#
# TCMS backend (.NET). The one image the local stack and every deployment run.
#
# BUILD CONTEXT IS THE REPO ROOT, not backend/:
#   docker build -f backend/Dockerfile .
# Tcms.Server embeds docs/specs/openapi.yaml (its 501 stub table is read from the contract), and a
# backend/ context cannot see it. Dockerfile.dockerignore beside this file (BuildKit reads
# `<Dockerfile>.dockerignore`) admits backend/ without its build output, tests and tools, plus
# that one YAML file.
#
# One image, two roles: the HTTP server by default and the operator verbs
# (`docker compose run --rm migrate`, `docker compose run --rm backend <verb>`), because Program.cs
# dispatches a verb from the raw arguments before it builds the host. Do not add a server-only
# ENTRYPOINT wrapper: it would break the verb path silently.

# ---- Project files only, so the restore layer survives source edits ----
# A stage of its own because COPY cannot keep a directory tree of *.csproj by glob. A new
# src/Tcms.<Module>/ needs no change here.
FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS manifests
WORKDIR /repo/backend
COPY backend/src src
RUN find src -type f ! -name '*.csproj' -delete

# ---- Build stage ----
# The SDK comes from global.json, which the image's SDK must satisfy (10.0.405, latestFeature): the
# CLI refuses to build otherwise, so a base image that falls behind fails here, loudly.
FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
WORKDIR /repo/backend
COPY backend/global.json backend/Directory.Build.props backend/Directory.Packages.props \
     backend/.editorconfig backend/BannedSymbols.txt backend/BannedSymbols.Tests.txt ./
COPY --from=manifests /repo/backend/src src

# No --locked-mode: the solution commits no packages.lock.json yet (central versions pin every
# package exactly in Directory.Packages.props, but not the transitive graph).
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet restore src/Tcms.Server/Tcms.Server.csproj

COPY backend/src src
COPY backend/db db
COPY docs/specs/openapi.yaml /repo/docs/specs/openapi.yaml

# Tests are not run here: the integration suite boots Postgres through Testcontainers, which needs a
# Docker socket this stage does not have and must not be given. CI is the gate.
# UseAppHost=false: the entrypoint is `dotnet Tcms.Server.dll`, so the native launcher is dead weight.
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet publish src/Tcms.Server/Tcms.Server.csproj -c Release -o /out --no-restore -p:UseAppHost=false \
    && test -f /out/db/migrations/V1__initial_schema.sql

# ---- Runtime stage ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble AS runtime

ARG VERSION="0.0.0"
ARG REVISION="dev"
LABEL org.opencontainers.image.title="tcms-backend" \
      org.opencontainers.image.description="TCMS — multi-company test case management, .NET API + operator CLI" \
      org.opencontainers.image.source="https://github.com/akotrulev/tcms" \
      org.opencontainers.image.version="${VERSION}" \
      org.opencontainers.image.revision="${REVISION}" \
      org.opencontainers.image.licenses="UNLICENSED"

# UID 10001, the identity that owns the blobs on every host: the base image's own `app` user (1654) is
# one the base image controls, and a deployment's bind-mounted directories are already chowned to 10001.
#
# The three blob roots are created and chowned here because Docker seeds a fresh NAMED volume from the
# image's content at that path, ownership included, so the compose volume comes up owned by 10001 only
# because these directories exist. A bind mount takes the host's ownership and this buys it nothing.
RUN groupadd --gid 10001 tcms \
    && useradd --uid 10001 --gid tcms --shell /usr/sbin/nologin --no-create-home tcms \
    && mkdir -p /var/lib/tcms/evidence /var/lib/tcms/reports /var/lib/tcms/raw-reports \
    && chown -R 10001:10001 /var/lib/tcms

WORKDIR /app
COPY --from=build --chown=10001:10001 /out ./
USER 10001:10001

# The base image sets ASPNETCORE_HTTP_PORTS=8080, the port the `health` verb reads.
EXPOSE 8080

# Exec form, through the image's own `health` verb: aspnet:10.0-noble ships neither wget nor curl, and
# a shell-form probe with no client reports unhealthy forever. The verb asks readiness, which checks
# the database. `deploy.yml` and `deploy.sh` wait on this status.
HEALTHCHECK --interval=30s --timeout=5s --start-period=90s --retries=3 CMD ["dotnet", "Tcms.Server.dll", "health"]

ENTRYPOINT ["dotnet", "Tcms.Server.dll"]
