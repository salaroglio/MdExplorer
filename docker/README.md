# MdExplorer — Docker (headless, web-only)

The recipe of the public image `ghcr.io/salaroglio/mdexplorer`: MdExplorer running headless inside a Linux container,
used from the browser of the same computer. This folder is in git; only `data/`, `workspace/` and `.env` are ignored.

## What this is — and what it isn't

- ✅ **Web-only build**: only the .NET backend (`MdExplorer.Service`) + Angular
  client. **No Electron**, no native window, no system clipboard, no
  embedded `external-app` iframes that rely on spawning host processes.
- ✅ **Headless**: the browser auto-launch in `Startup.cs:374` is suppressed
  via the existing `ELECTRON_RUN_AS_NODE=1` kill-switch (zero changes to the
  committed code).
- ✅ **Loopback-only on the host**: `127.0.0.1:5000:5000`. Reachable only by
  the browser running on the same machine, mirroring Electron's posture.
- ❌ **NOT a multi-user server**. MdE has no authentication. Do not expose
  the container on the LAN (`ports: 5000:5000`) until auth is added.

## Layout

```
docker/
├── Dockerfile                  # 3-stage build (Angular → .NET publish → runtime)
├── Dockerfile.dockerignore     # BuildKit-aware ignore, keeps repo root clean
├── docker-compose.yml          # the only invocation you should need
├── data/                       # bind-mounted as /data — persistent app data
├── workspace/                  # bind-mounted as /workspace — your .md files
└── README.md
```

## Prerequisites

- **Docker 23.0+** (for the BuildKit `<dockerfile>.dockerignore` lookup)
- On Windows: **Docker Desktop with WSL2 backend**
- ~3 GB free disk for the image (Pandoc + Java JRE + Graphviz pull weight)

## Build & run

From this folder:

```bash
docker compose build
docker compose up -d
# then open: http://127.0.0.1:5000/client2/index.html
```

### macOS / Linux — nothing to configure
Bash/zsh propagate `$PWD` to child processes, so the compose fallback
`${PWD}/workspace` resolves to the bind-mount source automatically. You can
delete the `.env` file in this folder.

### Windows — set the host workspace path
PowerShell and cmd do NOT propagate `$PWD` as an environment variable to
docker-compose, so the fallback would be empty. The `.env` file in this
folder hard-codes `MDE_HOST_WORKSPACE` to the current absolute path. **If you
move the `docker/` folder, edit `.env`** to match the new location. This
value is what's substituted back into the `vscode://file/...` URLs so the
host VS Code knows which file to open.

Stop with `docker compose down`. First build is slow (Angular `npm ci` +
`dotnet publish`); subsequent builds use the layer cache and are fast unless
you touch source code.

## How the container sees the host filesystem

| Host path                | Container path | Purpose |
|--------------------------|----------------|---------|
| `docker/workspace/`      | `/workspace`   | Your markdown project(s). Open them from MdE's "Open project" dialog as `/workspace/<your-folder>`. |
| `docker/data/`           | `/data`        | Persistent: UserDB (`MdExplorer.db`), EngineDB (`MdEngine_*.db`), llama model cache, etc. Survives image rebuilds. |

Inside the container `XDG_CONFIG_HOME=/data` and `XDG_DATA_HOME=/data`, so both data roots of the backend
(`port.txt`; the databases and the Data Protection keys) land on the bind mount, in `/data/MdExplorer`.

## Known limits / things to verify

### FileSystemWatcher across the WSL2 boundary
On Windows hosts, Docker Desktop runs the container in a Linux VM (WSL2).
Bind mounts from `C:\...` use the `9p` filesystem — **inotify events from
host edits do NOT reliably propagate into the container**. If you edit `.md`
files in VSCode on the host, MdE inside the container may not see the
change until something else (e.g. another save, a refresh from the UI)
triggers a re-read.

Workarounds, in order of preference:
1. Put `workspace/` on a Linux-native location (WSL2 distro itself) and bind
   from there — inotify works.
2. Add a polling fallback in `FileSystemWatcherManager` (open question for
   later — would need a config flag).
3. Live with it: in the worst case, hit refresh from the tree.

### LLamaSharp native binaries
The backend downloads CPU/GPU `libllama.so` on demand. We've installed
`libsqlite3-0` but not CUDA. **GPU embedding will not work**; CPU embedding
should work but is slower. To pin the model so it isn't re-downloaded on
every rebuild, point AI-Models at `/data/AI-Models` (TODO: check the
backend's lookup path).

### Things that simply won't work
- **External app embedding** (`.mdeapps.json` → iframe with `electronAPI`):
  the renderer is now the user's browser, there's no `preload.js`. Native
  apps spawned via IPC are unavailable.
- **System clipboard / paste-from-clipboard image editor**: cross-origin
  clipboard access in a plain browser works only via Clipboard API
  permissions and only over HTTPS in many cases. May need https-proxy.
- **Git authentication via Windows credential manager**: replaced with `gh`
  CLI or SSH inside the container if needed.

## GitHub Copilot CLI (in-app AI chat)

The image ships **Node.js 22 + the `@github/copilot` CLI** and the
**`MdExplorer.Mcp`** stdio bridge (self-contained, isolated in `/app/mcp`). The
backend spawns `copilot --acp` for the AI chat exactly as the Electron build
does; MdE writes `~/.copilot/mcp-config.json` so Copilot can call MdE's tools.

You still have to **authenticate** Copilot. Two ways:

### A. Headless token (recommended)
Copilot reads a token from `COPILOT_GITHUB_TOKEN`, then `GH_TOKEN`, then
`GITHUB_TOKEN` (in that order) and authenticates in the background — no browser,
no prompt.

1. Create a token on github.com:
   - **Fine-grained PAT** (Settings → Developer settings → Fine-grained tokens)
     with the **"Copilot Requests"** permission (classic PATs are not supported by the CLI).
   - Your account needs an active Copilot subscription.
2. Put it in `docker/.env`:
   ```
   COPILOT_GITHUB_TOKEN=github_pat_xxxxx…
   ```
3. `docker compose up -d`. The chat works immediately.

The token is passed straight to the CLI as an env var; it is **not** persisted
to disk inside the container.

### B. Interactive login (device flow)
Leave `COPILOT_GITHUB_TOKEN` blank and log in once:

```bash
docker compose exec mde copilot login --device-code
```

Follow the device-code URL on your host browser. The stored OAuth credentials
land in `~/.copilot`, which the container **symlinks onto `./data`** — so the
login survives `docker compose down`/`up` and image rebuilds. Re-run `/login`
only if you wipe `./data`.

> Precedence note: if `COPILOT_GITHUB_TOKEN`/`GH_TOKEN`/`GITHUB_TOKEN` is set, it
> silently overrides any stored `/login` credentials.

## The one source-tree patch we make

The Dockerfile runs:

```sh
sed -i 's|http://127\.0\.0\.1|http://0.0.0.0|g' MdExplorer/Program.cs
```

This rewrites the default Kestrel binding **inside the build stage only**.
The committed source is untouched. Without this patch, Docker would publish
port 5000 to a process that listens only on the container's loopback —
unreachable from the host.

The host-side mapping in `docker-compose.yml` (`127.0.0.1:5000:5000`) keeps
the service accessible only to localhost-on-the-host, regardless.

## Open punch list (where this is honest about being half-baked)

- [ ] First-run UX: opening a project at `/workspace/<dir>` works in
      principle, but the "open folder" picker may behave oddly in a browser
      vs Electron's native dialog. May need a server-side directory picker.
- [ ] Llama model paths: confirm they resolve under `XDG_CONFIG_HOME` and
      survive rebuilds without redownload.
- [ ] Health endpoint for `docker compose`'s `healthcheck:` block.
- [ ] Tag/version: pin `mdexplorer:dev` to something more descriptive.
- [ ] Try without `--legacy-peer-deps` once Angular is upgraded.

## The other engines: Claude Code, Codex, opencode

Since image `3.15.249-2` the three are installed next to Copilot (`claude`, `codex`, `opencode` on the PATH, about 1.1 GB
more). MdExplorer finds them like on a desktop: the engine is the one of the project (`harness.target` in
`.development.yml`) or the one chosen in MarkAgent, and at the opening of the project MdExplorer registers its MCP server
for that engine.

Sign in once, from a terminal on the host; the sign-in stays in `./data` and survives an image update:

| Engine | Sign in | Where it stays |
|---|---|---|
| Claude Code | `docker compose exec mde claude auth login` (a link, then the code); or `CLAUDE_CODE_OAUTH_TOKEN` / `ANTHROPIC_API_KEY` | `data/claude` (`CLAUDE_CONFIG_DIR`) |
| Codex | `docker compose exec mde codex login --device-auth` (a link and a one-time code) | `data/codex` (`CODEX_HOME`) |
| opencode | `docker compose exec mde opencode auth login` | `data/opencode` |
| Copilot | `docker compose exec mde copilot login --device-code`; or `COPILOT_GITHUB_TOKEN` | `data/copilot` |

`copilot login` without `--device-code` waits for the browser on a port inside the container, and never ends.

**Codex and its sandbox.** Codex runs every command inside bubblewrap, which needs Linux user namespaces. Measured on
12/12/2026 (Docker 29, Ubuntu host): in a default container `bwrap: No permissions to create a new namespace`; with
`seccomp=unconfined` alone, or with `SYS_ADMIN`, it still fails; it works only with both
`security_opt: [seccomp=unconfined, apparmor=unconfined]`. The two lines are in the compose files, commented: they take
away two protections between the container and the host, so they are a choice of who uses Codex.

Tried in the image: the three engines found by MdExplorer, the MCP server registered for each on the volume, Codex's
sandbox with the two lines, the four sign-in commands starting without a browser. NOT tried: a real chat turn, which needs
an account.

## Two architectures: linux/amd64 and linux/arm64

Since `3.15.249-3` the tag is an index with two images; Docker takes the one of the computer (a Mac with an Apple
processor: arm64). In the Dockerfile the client and the .NET publish run on the machine that builds and only target the
other architecture; the SQLite stage and the runtime stage run emulated (QEMU).

What is different in the arm64 image:

| What | Why | How |
|---|---|---|
| `SQLite.Interop.dll` | System.Data.SQLite 1.0.119 has no native library for linux-arm64 | compiled from the official sources with the table of the renamed entry points: `sqlite-interop/README.md` |
| `Binaries/Graphviz/linux/dot` | the Graphviz MdExplorer carries is linux-x64 | a link to the `dot` of Ubuntu |
| `libtree-sitter.so` | the Features project always copies the linux-x64 one | replaced after the publish with the one of the target |
| missing | the C/C++ compiler add-on of the code graph is published for linux-x64 only | C and C++ in the code graph do not work |

Building arm64 on an x64 machine needs the emulation, once per boot:
`docker run --privileged --rm tonistiigi/binfmt --install arm64` (to remove it: `--uninstall qemu-aarch64`).

```bash
docker buildx build --platform linux/arm64 -f docker/Dockerfile -t mdexplorer:dev-arm64 --load ..
docker tag mdexplorer:dev-arm64 ghcr.io/salaroglio/mdexplorer:<version>-arm64 && docker push ghcr.io/salaroglio/mdexplorer:<version>-arm64
docker buildx imagetools create -t ghcr.io/salaroglio/mdexplorer:<version> -t ghcr.io/salaroglio/mdexplorer:latest \
    ghcr.io/salaroglio/mdexplorer:<version of the amd64 image> ghcr.io/salaroglio/mdexplorer:<version>-arm64
```

Tried on 12/12/2026 under emulation only (no ARM machine): start, databases, a class diagram through Graphviz, the MCP
server, the data after recreating the container, the four engines answering `--version`. NOT tried on a real ARM
processor, and Codex's sandbox on Docker Desktop is not measured.

## Releasing the image

The tag is the package number of the installers (`ElectronMdExplorer/package.json`), for example `3.15.249`, plus `latest`.
The client version inside the image is the one committed in `MdExplorer/client2/package.json`: the build does not raise it.

```bash
cd docker && docker compose build                      # builds mdexplorer:dev from the repo
docker tag mdexplorer:dev ghcr.io/salaroglio/mdexplorer:<version>
docker tag mdexplorer:dev ghcr.io/salaroglio/mdexplorer:latest
docker push ghcr.io/salaroglio/mdexplorer:<version> && docker push ghcr.io/salaroglio/mdexplorer:latest
```

On Windows `release-docker.ps1 <version>` does the same and refuses a tag that already exists. Before pushing, try the
image: start it on scratch `data/` and `workspace/` folders, open a project, render a document with a PlantUML diagram,
recreate the container and check that the project list is still there. After pushing, the Docker section of the site
(`_src/content/*/download/index.md`) names the example tag and the size.
