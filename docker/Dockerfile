# syntax=docker/dockerfile:1.6
# MdExplorer — headless server (no Electron, no native browser launch)
# Build context MUST be the repo root (parent of this folder).
# See docker-compose.yml for the recommended invocation.

# ----------------------------------------------------------------------------
# Stage 1 — Angular client build
# Node 16 because the legacy build script targets it (see project memory).
# ----------------------------------------------------------------------------
# Two architectures (linux/amd64, linux/arm64): the client and the .NET publish always run on the machine that builds
# ($BUILDPLATFORM) and only TARGET the other architecture; what runs emulated is the SQLite stage and the runtime stage.
FROM --platform=$BUILDPLATFORM node:16-bullseye AS angular-build
WORKDIR /src/MdExplorer/client2

# Dependency layer (cached unless package*.json changes)
COPY MdExplorer/client2/package.json MdExplorer/client2/package-lock.json ./
RUN npm ci --legacy-peer-deps

# Sources + build (output lands in /src/MdExplorer/wwwroot/client2/ per angular.json)
COPY MdExplorer/client2/ ./
ENV NODE_OPTIONS=--max-old-space-size=4096
# The client version is the one committed in package.json and src/environments/version.ts: update-version.js is NOT run
# here, because it would raise the version to today's date and the image would carry a version that is not in git.
RUN npx ng build --base-href /client2/

# ----------------------------------------------------------------------------
# Stage 2 — .NET backend build & publish
# Linux target — MdExplorer.Service.csproj already has a Linux conditional
# PropertyGroup; on non-Windows it builds as net10.0 (no WindowsForms).
# .NET 10 images: no Debian tag any more (sdk/aspnet 10.0: noble, resolute, alpine — read on mcr.microsoft.com
# on 19/11/2026), so both stages are Ubuntu 24.04 (noble), the LTS closest to the former bookworm.
# ----------------------------------------------------------------------------
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0-noble AS dotnet-build
ARG TARGETARCH
WORKDIR /src

# Copy all referenced project folders. We pull them individually so the
# Docker layer cache invalidates only on the projects that actually changed.
COPY Ad.Tools.Dal.Abstractions/ ./Ad.Tools.Dal.Abstractions/
COPY Ad.Tools.Dal/ ./Ad.Tools.Dal/
COPY Ad.Tools.FluentMigrator/ ./Ad.Tools.FluentMigrator/
COPY MdExplorer.Abstractions/ ./MdExplorer.Abstractions/
# Referenced by MdExplorer.bll since the remote code roots (October 2026): it was missing here, and the image did not
# build any more (CS0234 MdExplorer.RemoteProtocol), found in the .NET 10 sprint, F4.
COPY MdExplorer.Remote.Protocol/ ./MdExplorer.Remote.Protocol/
COPY MdExplorer.bll/ ./MdExplorer.bll/
COPY MDExplorer.dal/ ./MDExplorer.dal/
COPY MdExplorer.DataAccess.Engine/ ./MdExplorer.DataAccess.Engine/
COPY MdExplorer.DataAccess.Project/ ./MdExplorer.DataAccess.Project/
COPY MdExplorer.Migrations.EngineDb/ ./MdExplorer.Migrations.EngineDb/
COPY MdExplorer.Migrations.ProjectDb/ ./MdExplorer.Migrations.ProjectDb/
COPY MdExplorer.Migrations/ ./MdExplorer.Migrations/
COPY MdExplorer/ ./MdExplorer/

# MCP stdio server (Copilot ↔ MdExplorer bridge). It's a SEPARATE project with
# no ProjectReference from the Service, but the Service csproj's PostPublish
# target publishes it self-contained into ../ElectronMdExplorer/service_payload
# during `dotnet publish` and FAILS the whole publish if the sources aren't in
# the build context. So it must be copied here.
COPY MdExplorer.Mcp/ ./MdExplorer.Mcp/

# Scheduler satellite (cron triggers for *.agent.md while the Service is off).
# Same PostPublish pattern as MdExplorer.Mcp: no ProjectReference, but the
# Service csproj publishes it during `dotnet publish` and fails loudly if the
# sources are missing from the build context. Not used at runtime in Docker
# (the Service is always on here), but required for the publish to succeed.
COPY MdExplorer.Scheduler/ ./MdExplorer.Scheduler/

# The reader of what System.Data.SQLite.dll imports, and the table it is compared with (arm64, see stage 2b).
COPY docker/sqlite-interop/ ./docker/sqlite-interop/

# Drop the prebuilt Angular bundle into the backend's wwwroot before publish
# so it's picked up as static content by UseStaticFiles().
RUN rm -rf /src/MdExplorer/wwwroot/client2
COPY --from=angular-build /src/MdExplorer/wwwroot/client2/ /src/MdExplorer/wwwroot/client2/

# Docker-only patch: bind on 0.0.0.0 inside the container. The host-side
# mapping in docker-compose.yml restricts exposure to 127.0.0.1, so this
# does NOT make the service reachable from the LAN.
RUN sed -i 's|http://127\.0\.0\.1|http://0.0.0.0|g' MdExplorer/Program.cs

# (Until the .NET 10 sprint a Docker-only patch added System.Drawing.Common 8.0.0 here. MdExplorer.Service.csproj
# now references System.Drawing.Common itself, on every OS: the patch would have added a second, older reference.)

# MdEngine.db and MdExplorer.db are listed as <EmbeddedResource> in the csproj
# but live in *.db (gitignored), so they don't reach the build context. Create
# empty placeholders — at runtime, FluentMigrator generates schemas from
# scratch (same code path as "user opens a brand-new project").
RUN touch /src/MdExplorer/MdEngine.db /src/MdExplorer/MdExplorer.db

WORKDIR /src/MdExplorer
RUN case "$TARGETARCH" in amd64) RID=linux-x64 ;; arm64) RID=linux-arm64 ;; *) echo "architecture not supported: $TARGETARCH" >&2; exit 1 ;; esac \
    && dotnet publish MdExplorer.Service.csproj \
        -c Release \
        -r $RID \
        --no-self-contained \
        /p:UseAppHost=false \
        -o /app/publish \
    # The core of tree-sitter: MdExplorer.Features.csproj copies the linux-x64 one whenever the runtime is Linux (a
    # library project does not receive the runtime of who publishes it). Here the one of the target replaces it.
    && cp /root/.nuget/packages/treesitter.dotnet/1.3.0/runtimes/$RID/native/libtree-sitter.so /app/publish/libtree-sitter.so \
    # arm64: the table of SQLite's renamed entry points (stage 2b) must be the one of the System.Data.SQLite.dll shipped.
    && if [ "$TARGETARCH" = "arm64" ]; then \
        # From a folder without a project: from /src/MdExplorer `dotnet run` would start the Service itself, and never end.
        (cd /tmp && dotnet run /src/docker/sqlite-interop/dump-imports.cs -- /app/publish/System.Data.SQLite.dll) \
            | awk -F'\t' '$1=="SQLite.Interop.dll"{print $4}' | sort -u > /tmp/si-used \
        && grep -o 'SI[0-9a-f]\{16\}' /src/docker/sqlite-interop/interop-aliases.h | sort -u > /tmp/si-table \
        && cmp /tmp/si-used /tmp/si-table \
        || { echo "docker/sqlite-interop/interop-aliases.h does not match System.Data.SQLite.dll: regenerate it (see its README)" >&2; exit 1; }; \
    fi

# ----------------------------------------------------------------------------
# Stage 2b — SQLite.Interop for linux/arm64
# System.Data.SQLite.Core 1.0.119 (the provider of every database of the Service, through NHibernate) ships its native
# library for linux-x64 only. For arm64 it is compiled here from the official sources of the SAME version (archive checked
# by its SHA-256), together with the table of the renamed entry points that the managed assembly calls: the why and the
# how are in docker/sqlite-interop/README.md. On amd64 the stage is empty: the library is the one of the NuGet package.
# ----------------------------------------------------------------------------
FROM ubuntu:24.04 AS native-arm64
RUN apt-get update && apt-get install -y --no-install-recommends gcc libc6-dev zlib1g-dev binutils curl ca-certificates unzip \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /sqlite
COPY docker/sqlite-interop/build-interop.sh docker/sqlite-interop/interop-aliases.h ./
RUN curl -fsSL -o src.zip https://system.data.sqlite.org/blobs/1.0.119.0/sqlite-netFx-source-1.0.119.0.zip \
    && echo "258bd0a766fc9dc678398ca366868354b2bbe22bda90a4bd2fd505489d1a5d83  src.zip" | sha256sum -c - \
    && unzip -q src.zip 'SQLite.Interop/src/*' && mkdir -p /native \
    && sh ./build-interop.sh /sqlite/SQLite.Interop/src/generic /sqlite/interop-aliases.h /native/SQLite.Interop.dll

FROM ubuntu:24.04 AS native-amd64
RUN mkdir -p /native

FROM native-${TARGETARCH} AS native

# ----------------------------------------------------------------------------
# Stage 3 — Runtime
# Installs MdExplorer runtime deps: pandoc (export), graphviz (PlantUML
# fallback), java (PlantUML jar), fonts (Pandoc/PDF), libsqlite3 (NHibernate).
# ----------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble AS runtime
ARG TARGETARCH

RUN apt-get update && apt-get install -y --no-install-recommends \
        pandoc \
        graphviz \
        default-jre-headless \
        fontconfig \
        fonts-dejavu \
        fonts-liberation \
        libsqlite3-0 \
        curl \
        ca-certificates \
        locales \
        git \
        openssh-client \
    && locale-gen en_US.UTF-8 \
    && rm -rf /var/lib/apt/lists/*

ENV LANG=en_US.UTF-8 LC_ALL=en_US.UTF-8

# ----------------------------------------------------------------------------
# GitHub Copilot CLI — the backend spawns `copilot --acp` (see
# CopilotAcpSession / CopilotProcessLauncher) to power the in-app AI chat.
# On Linux the launcher resolves a bare "copilot" via PATH, so the CLI must be
# installed globally. It's a Node package (@github/copilot) and requires
# Node.js 22+, so we pull the NodeSource 22.x repo first.
# ----------------------------------------------------------------------------
RUN curl -fsSL https://deb.nodesource.com/setup_22.x | bash - \
    && apt-get update && apt-get install -y --no-install-recommends nodejs \
    && npm install -g @github/copilot \
    && npm cache clean --force \
    && rm -rf /var/lib/apt/lists/*

# ----------------------------------------------------------------------------
# The other three engines of MarkAgent and of the agents: Claude Code, OpenAI Codex, opencode. MdExplorer resolves each
# by its bare name on the PATH (`claude`, `codex`, `opencode`), like `copilot`. A separate layer, so that changing
# this list does not reinstall Node and Copilot. bubblewrap is Codex's Linux sandbox: Codex ships its own copy, the
# system one is there for the case in which Codex looks for it on the PATH.
# ⚠️ Codex's sandbox needs user namespaces: in a container it works only with
#    security_opt: [seccomp=unconfined, apparmor=unconfined]   (measured on 12/12/2026, see docker/README.md).
# ----------------------------------------------------------------------------
RUN apt-get update && apt-get install -y --no-install-recommends bubblewrap \
    && npm install -g @anthropic-ai/claude-code @openai/codex opencode-ai \
    && npm cache clean --force \
    && rm -rf /var/lib/apt/lists/*

# LibGit2Sharp reads user.name / user.email from ~/.gitconfig (or system).
# Without a default identity, GitService.GetCurrentUser does .First() on an
# empty config sequence and throws 500 on any code path that touches it
# (Create new .md file, commit, etc.). Provide a sensible default — the user
# can override later through MdE's git settings UI.
RUN printf '[user]\n\temail = mdexplorer@local\n\tname = MdExplorer\n[safe]\n\tdirectory = *\n' > /root/.gitconfig

# Headless container — these env vars short-circuit Electron-related code paths:
#   - skip auto browser launch (Startup.cs OpenUrl)
#   - skip file logging (Program.cs) — logs go to stdout, captured by `docker logs`
ENV ELECTRON_RUN_AS_NODE=1

# Redirect Environment.SpecialFolder.ApplicationData (which on Linux maps to
# $XDG_CONFIG_HOME, defaulting to ~/.config) onto a persistent volume.
# This is where the Service writes port.txt and where the MCP server looks for it.
ENV XDG_CONFIG_HOME=/data

# ...and the OTHER data root: CrossPlatformPath.GetAppDataDirectory() reads
# $XDG_DATA_HOME (falling back to ~/.local/share), NOT $XDG_CONFIG_HOME. Without
# this line the UserDB (MdExplorer.db), the engine DBs and the Data Protection
# keys landed in /root/.local/share/MdExplorer -- INSIDE the container layer, so
# `docker compose down && up` silently threw away the project list and, worse,
# the keys that decrypt the stored Atlassian API token. Both roots now resolve to
# /data/MdExplorer, on the volume.
ENV XDG_DATA_HOME=/data

# Sign-ins and settings of the engines, on the volume as well, so that they survive an image update:
#   Claude Code  $CLAUDE_CONFIG_DIR (credentials, .claude.json with the MCP server MdExplorer registers)
#   Codex        $CODEX_HOME        (auth.json, config.toml with the MCP server MdExplorer registers)
#   opencode     $XDG_CONFIG_HOME/opencode and $XDG_DATA_HOME/opencode: already /data/opencode
#   Copilot      ~/.copilot -> /data/copilot (the symlink of the entry point, below)
# MdExplorer reads the same two variables when it registers its MCP server (ClaudeCodeMcp, CodexMcp).
ENV CLAUDE_CONFIG_DIR=/data/claude
ENV CODEX_HOME=/data/codex

WORKDIR /app
COPY --from=dotnet-build /app/publish/ ./
# arm64 only (the folder is empty on amd64): the SQLite.Interop compiled in stage 2b.
COPY --from=native /native/ ./
# arm64 only: the Graphviz that MdExplorer carries (Binaries/Graphviz/linux/dot, where PlantumlServer looks for it) is
# linux-x64. The one of Ubuntu, installed above, takes its place.
RUN if [ "$TARGETARCH" = "arm64" ]; then \
        rm -rf /app/Binaries/Graphviz/linux && mkdir -p /app/Binaries/Graphviz/linux \
        && ln -s /usr/bin/dot /app/Binaries/Graphviz/linux/dot; \
    fi

# --- MdExplorer MCP stdio server (isolated) ---------------------------------
# Published self-contained into its OWN folder so its assembly closure (newer
# System.Text.Json / Microsoft.Extensions.Hosting) can never collide with the
# framework-dependent Service that lives directly in /app. The Service's
# PostPublish target emitted it into service_payload during the build stage.
#
# ProjectsManager.CreateCopilotCliMcpConfig writes ~/.copilot/mcp-config.json
# pointing Copilot at "<AppContext.BaseDirectory>/MdExplorer.Mcp" (i.e.
# /app/MdExplorer.Mcp). We satisfy that lookup with a tiny wrapper that execs
# the real self-contained binary in /app/mcp — keeping the two closures apart.
#
# The Service's PostPublish target now emits the MCP into the isolated
# service_payload/mcp subfolder (McpPublishDest, see MdExplorer.Service.csproj),
# so we copy THAT subfolder — not the whole service_payload — straight into
# /app/mcp (otherwise the binary would land at /app/mcp/mcp/MdExplorer.Mcp).
COPY --from=dotnet-build /src/ElectronMdExplorer/service_payload/mcp/ /app/mcp/
RUN printf '#!/bin/sh\nexec /app/mcp/MdExplorer.Mcp "$@"\n' > /app/MdExplorer.Mcp \
    && chmod +x /app/MdExplorer.Mcp /app/mcp/MdExplorer.Mcp

RUN mkdir -p /data /workspace
VOLUME ["/data", "/workspace"]

EXPOSE 5000

# Entry point: pin ~/.copilot onto the persistent /data volume BEFORE the
# backend starts, so (a) the MCP config MdE writes there and (b) Copilot CLI
# credentials from an interactive `/login` both survive container recreation.
# HOME stays /root (keeps /root/.gitconfig identity), we just symlink the dir.
# First positional arg = port; combined with the sed patch above the host binds
# to 0.0.0.0:5000 inside the container.
RUN printf '%s\n' \
    '#!/bin/sh' \
    'set -e' \
    'mkdir -p /data/copilot /data/claude /data/codex' \
    'ln -sfn /data/copilot /root/.copilot' \
    'exec dotnet MdExplorer.Service.dll "$@"' \
    > /usr/local/bin/mde-entrypoint.sh \
    && chmod +x /usr/local/bin/mde-entrypoint.sh

ENTRYPOINT ["/usr/local/bin/mde-entrypoint.sh"]
CMD ["5000"]
