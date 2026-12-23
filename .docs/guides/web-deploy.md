# Publishing a Release

`https://gatan.cabraljv.dev` (`http://gatan.home.arpa` on the LAN) runs the latest release, matches included ([ADR 0022](../adr/0022-releases-on-the-homelab.md)).

```bash
curl https://gatan.cabraljv.dev/healthz                   # "matches":0? A deployment ends running matches
gh release create v0.1.0 --target main --generate-notes   # build and publish
gh workflow run deploy.yml -f ref=v0.1.0                  # roll back: builds that tag again
```

## Unity license (once)

The build activates a Unity Personal license, so the repository needs three secrets. In Unity Hub, activate a free personal license (Preferences → Licenses). Then, in PowerShell:

```powershell
Get-Content C:\ProgramData\Unity\Unity_lic.ulf -Raw | gh secret set UNITY_LICENSE -R cabraljv/gatan
gh secret set UNITY_EMAIL -R cabraljv/gatan
gh secret set UNITY_PASSWORD -R cabraljv/gatan
```

An account that signs in with Google or Apple needs a Unity password first (id.unity.com → Security).

## Pieces

| Where | What |
|---|---|
| `.github/workflows/deploy.yml` | Builds web player and server, then deploys |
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
