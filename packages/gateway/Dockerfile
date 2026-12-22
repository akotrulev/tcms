# syntax=docker/dockerfile:1.7
#
# @tcms/gateway — the assistant gateway (plan 039). BUILD CONTEXT IS THIS DIRECTORY:
#
#     docker build --secret id=node_auth_token,env=NODE_AUTH_TOKEN packages/gateway
#
# It is not a member of the packages/ workspace and needs nothing outside its own folder:
# src/tools.generated.json is committed. Anvil's packages come from GitHub Packages, so the install
# needs a `read:packages` token. It is a BuildKit SECRET, mounted for that one RUN and never a build
# argument or a layer; .npmrc holds only the literal `${NODE_AUTH_TOKEN}`.

# ---- Build stage ----
# Node 22 for the reason packages/mcp/Dockerfile gives: it is the major CI tests on.
FROM node:22-alpine AS build
WORKDIR /app

COPY package.json package-lock.json .npmrc ./
RUN --mount=type=cache,target=/root/.npm \
    --mount=type=secret,id=node_auth_token,required=true \
    NODE_AUTH_TOKEN="$(cat /run/secrets/node_auth_token)" npm ci

COPY tsconfig.json tsconfig.lib.json ./
COPY src src
# The emitting config only. `npm run build` also type-checks the tests, which drive packages/mcp
# from outside this context; CI's `gateway` job is that gate.
RUN npx tsc -p tsconfig.lib.json
RUN npm prune --omit=dev

# ---- Runtime stage ----
FROM node:22-alpine AS runtime

ARG VERSION="0.0.0"
ARG REVISION="dev"
LABEL org.opencontainers.image.title="tcms-gateway" \
      org.opencontainers.image.description="TCMS — the assistant gateway: chat, outside assistants and AI jobs" \
      org.opencontainers.image.source="https://github.com/akotrulev/tcms" \
      org.opencontainers.image.version="${VERSION}" \
      org.opencontainers.image.revision="${REVISION}" \
      org.opencontainers.image.licenses="PolyForm-Noncommercial-1.0.0"

# tini as PID 1, so a signal Node installs no handler for is not discarded.
RUN apk add --no-cache tini \
    && addgroup -S -g 10001 app \
    && adduser -S -u 10001 -G app -s /sbin/nologin app

WORKDIR /app
COPY --from=build --chown=10001:10001 /app/package.json ./
COPY --from=build --chown=10001:10001 /app/node_modules ./node_modules
COPY --from=build --chown=10001:10001 /app/dist ./dist
USER 10001:10001

ENV NODE_ENV=production \
    TCMS_GATEWAY_HOST=0.0.0.0
EXPOSE 8787

# The gateway does not listen until the API has answered the model list, so this also says "AI is on
# at the API". `node`, so that the probe needs no client in the image.
HEALTHCHECK --interval=15s --timeout=5s --start-period=90s --start-interval=2s --retries=3 \
  CMD ["node", "-e", "fetch('http://127.0.0.1:'+(process.env.TCMS_GATEWAY_PORT||8787)+'/healthz').then(r=>process.exit(r.ok?0:1),()=>process.exit(1))"]

ENTRYPOINT ["/sbin/tini", "--"]
CMD ["node", "dist/main.js"]
