# Publishing a Release

`https://gatan.cabraljv.dev` (`http://gatan.home.arpa` on the LAN) runs the latest release, matches included ([ADR 0022](../adr/0022-releases-on-the-homelab.md)).

With everything pushed to `main`:

```powershell
curl.exe https://gatan.cabraljv.dev/healthz                # "matches":0? A deployment ends running matches
```

```powershell
scripts/release.ps1 0.2.0
```

The script builds the web player on this PC, attaches it to the release, and publishes it; GitHub then adds the game server and deploys both ([ADR 0023](../adr/0023-web-player-built-on-the-pc.md)). To go back to an earlier release:

```powershell
gh workflow run deploy.yml -f ref=v0.1.0
```

## Pieces

| Where | What |
|---|---|
| `scripts/release.ps1` | Builds the web player and publishes the release |
| `.github/workflows/deploy.yml` | Adds the game server, then deploys |
| `Assets/Editor/CamitanWebBuild.cs` | Web player settings and build |
| `Assets/WebGLTemplates/Gatan` | The page around the game |
| `deploy/web` | The image: game server plus web player |
| `home/gatan` in `cabraljv/homelab` | Container, routes, and `deploy-app.sh gatan` |

## The same image without a release

After `scripts/build-web.ps1`, from the repository root:

```powershell
dotnet publish server/Camitan.Server -c Release -o build/server -p:UseAppHost=false
docker build -f deploy/web/Dockerfile --build-arg WEB_PLAYER=Builds/Web -t gatan .
docker run --rm -p 8080:8080 gatan
```
