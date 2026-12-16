# syntax=docker/dockerfile:1.7
#
# TCMS .NET backend (plan 025, the rewrite). Java stays the shipped backend until the cutover plan;
# this image runs only under compose's `dotnet` profile.
#
# BUILD CONTEXT IS THE REPO ROOT, not backend-dotnet/:
#   docker build -f backend-dotnet/Dockerfile .
# Tcms.Server embeds docs/specs/openapi.yaml (its 501 stub table is read from the contract), and a
# backend-dotnet/ context cannot see it. Dockerfile.dockerignore beside this file (BuildKit reads
# `<Dockerfile>.dockerignore`) admits backend-dotnet/ without its build output, tests and tools, plus
# that one YAML file.
#
# One image, two roles, like backend/Dockerfile: the HTTP server by default and the operator verbs
# (`docker compose run --rm migrate-dotnet`, `docker compose run --rm backend-dotnet <verb>`), because
# Program.cs dispatches a verb from the raw arguments before it builds the host. Do not add a
# server-only ENTRYPOINT wrapper: it would break the verb path silently.

# ---- Project files only, so the restore layer survives source edits ----
# A stage of its own because COPY cannot keep a directory tree of *.csproj by glob. A module plan
# adding src/Tcms.<Module>/ needs no change here.
FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS manifests
WORKDIR /repo/backend-dotnet
COPY backend-dotnet/src src
RUN find src -type f ! -name '*.csproj' -delete

# ---- Build stage ----
# The SDK comes from global.json, which the image's SDK must satisfy (10.0.405, latestFeature): the
# CLI refuses to build otherwise, so a base image that falls behind fails here, loudly.
FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
WORKDIR /repo/backend-dotnet
COPY backend-dotnet/global.json backend-dotnet/Directory.Build.props backend-dotnet/Directory.Packages.props \
     backend-dotnet/.editorconfig backend-dotnet/BannedSymbols.txt backend-dotnet/BannedSymbols.Tests.txt ./
COPY --from=manifests /repo/backend-dotnet/src src

# No --locked-mode: the solution commits no packages.lock.json yet (central versions pin every
# package exactly in Directory.Packages.props, but not the transitive graph).
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet restore src/Tcms.Server/Tcms.Server.csproj

COPY backend-dotnet/src src
COPY backend-dotnet/db db
COPY docs/specs/openapi.yaml /repo/docs/specs/openapi.yaml

# Tests are not run here: the integration suite boots Postgres through Testcontainers, which needs a
# Docker socket this stage does not have and must not be given. CI's backend-dotnet job is the gate.
# UseAppHost=false: the entrypoint is `dotnet Tcms.Server.dll`, so the native launcher is dead weight.
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet publish src/Tcms.Server/Tcms.Server.csproj -c Release -o /out --no-restore -p:UseAppHost=false \
    && test -f /out/db/migrations/V1__initial_schema.sql

# ---- Runtime stage ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble AS runtime

ARG VERSION="0.0.0"
ARG REVISION="dev"
LABEL org.opencontainers.image.title="tcms-backend-dotnet" \
      org.opencontainers.image.description="TCMS — the .NET rewrite of the API + operator verbs (plan 025)" \
      org.opencontainers.image.source="https://github.com/akotrulev/tcms" \
      org.opencontainers.image.version="${VERSION}" \
      org.opencontainers.image.revision="${REVISION}" \
      org.opencontainers.image.licenses="UNLICENSED"

# UID 10001, as backend/Dockerfile: the base image's own `app` user (1654) is an identity the base
# image controls, and 10001 keeps one owner for the blob volumes whichever backend writes them.
#
# The three blob roots, created and chowned here for backend/Dockerfile's reason: Docker seeds a fresh
# NAMED volume from the image's content at that path, ownership included, so the compose volume comes
# up owned by 10001 only because these directories exist. A bind mount takes the host's ownership and
# this buys it nothing.
RUN groupadd --gid 10001 tcms \
    && useradd --uid 10001 --gid tcms --shell /usr/sbin/nologin --no-create-home tcms \
    && mkdir -p /var/lib/tcms/evidence /var/lib/tcms/reports /var/lib/tcms/raw-reports \
    && chown -R 10001:10001 /var/lib/tcms

WORKDIR /app
COPY --from=build --chown=10001:10001 /out ./
USER 10001:10001

# The base image sets ASPNETCORE_HTTP_PORTS=8080, the Java container's port too.
EXPOSE 8080

# NO HEALTHCHECK, deliberately. aspnet:10.0-noble ships neither wget nor curl (measured 2026-12-16),
# and a shell-form probe with no client reports unhealthy forever. Compose orders the stack on
# migrate-dotnet completing instead. The cutover plan, where Docker's healthcheck is the only probe
# (backend/Dockerfile's reasoning), adds an exec-form one, e.g. a `health` verb in Tcms.Server.

ENTRYPOINT ["dotnet", "Tcms.Server.dll"]
