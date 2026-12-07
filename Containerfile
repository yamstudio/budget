# The Budget image for union (docs/hosting.md). Build for the host's architecture:
#   podman build --platform linux/arm64 -t localhost/budget:TAG .
#   podman save --format docker-archive localhost/budget:TAG | gzip > budget.tar.gz
# The UI and the managed code do not depend on the CPU much, so they are built on the build machine's own architecture and
# cross-building needs no emulation; only the final runtime layer is the target's.

# --- UI ---
FROM --platform=$BUILDPLATFORM docker.io/library/node:26-slim AS ui
WORKDIR /src/src/UI
COPY src/UI/package.json src/UI/package-lock.json ./
RUN npm ci
COPY src/UI ./
COPY src/WebApi/openapi.json ../WebApi/openapi.json
RUN npm run build

# --- API and migrate executable, published for the target architecture ---
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS publish
ARG TARGETARCH
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props global.json ./
COPY src/WebApi src/WebApi
COPY src/Migrate src/Migrate
RUN arch="$([ "$TARGETARCH" = amd64 ] && echo x64 || echo "$TARGETARCH")" \
 && dotnet publish src/WebApi -c Release -a "$arch" --no-self-contained -o /out/app \
 && dotnet publish src/Migrate -c Release -a "$arch" --no-self-contained -o /out/migrate

# --- Runtime ---
FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=publish /out/app /app
COPY --from=publish /out/migrate /migrate
COPY --from=ui /src/src/UI/dist /app/static

# The app listens on the platform's socket, so the base image's default HTTP port is cleared. The root filesystem is read-only
# and /tmp is small and memory is capped: no diagnostics socket, no concurrent GC thread.
ENV ASPNETCORE_HTTP_PORTS= \
    DOTNET_EnableDiagnostics=0 \
    DOTNET_gcConcurrent=0 \
    DOTNET_TieredPGO=0

# The descriptor (yamstudio/union docs/APP-CONTRACT.md). The label is the host name label, the unix user and the database name.
ARG UNION_LABEL=budget
LABEL union.label="$UNION_LABEL" \
      union.port-kind="unix" \
      union.database="postgres" \
      union.health-path="/health" \
      union.migrate='["/migrate/YamStudio.Belfast.Migrate"]' \
      union.public-paths="/manifest.webmanifest,/favicon.svg,/favicon.ico,/apple-touch-icon.png,/logo192.png,/logo512.png,/logo-maskable512.png"

# No USER line on purpose: the platform runs the container with --userns=keep-id, which makes the process the app's own unix
# user. An image USER can override that, and the socket and /data would then belong to a uid the host cannot use.
ENTRYPOINT ["/app/YamStudio.Belfast.WebApi"]
