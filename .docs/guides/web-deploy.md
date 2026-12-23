# Publishing the Web Version

`https://gatan.cabraljv.dev` (`http://gatan.home.arpa` on the LAN) serves the WebGL build of the latest release ([ADR 0020](../adr/0020-web-build-on-the-homelab.md)).

```bash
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
| `.github/workflows/deploy.yml` | WebGL build, then deploy |
| `Assets/WebGLTemplates/Gatan` | The page around the game |
| `deploy/web` | nginx image |
| `home/gatan` in `cabraljv/homelab` | Container, routes, and `deploy-app.sh gatan` |
