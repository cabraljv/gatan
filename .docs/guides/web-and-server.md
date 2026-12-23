# Web player and server

One server process delivers the browser player and runs the online matches ([ADR 0020](../adr/0020-web-player.md), [ADR 0021](../adr/0021-online-play.md)).

## Build the web player

Needs Unity with the Web Build Support module.

```powershell
scripts/build-web.ps1          # release
scripts/build-web.ps1 -Fast    # quicker compile, larger and slower player
```

The build works in its own project copy, `Builds/WebProject`, so the editor can stay open. The first run imports the whole project. The player lands in `Builds/Web`; the log is `Builds/web-build.log`.

## Run it on this machine

```powershell
dotnet run --project server/Camitan.Server -c Release -- --Urls http://localhost:8080 --WebPlayer ../../Builds/Web
```

Open `http://localhost:8080`. A browser is one player, because the identity is stored per address. To test with a second player, use another browser, a private window, or a second address such as `http://ana.localhost:8080`.

In the Unity editor, *Play online* uses the server set in the `Online Server` field of `SampleMatchApp` (`ws://localhost:8080/ws` by default).

## Host it

Releases go to the homelab by themselves; [Publishing a release](web-deploy.md) explains that and how to build the same image by hand for any other machine.

### Behind a proxy

The homelab uses Traefik and a Cloudflare tunnel, which pass WebSockets on without settings. Another proxy must forward WebSocket upgrades on `/ws`; the client switches to `wss` by itself when the page is https. With nginx:

```nginx
location / {
    proxy_pass http://127.0.0.1:8080;
    proxy_http_version 1.1;
    proxy_set_header Upgrade $http_upgrade;
    proxy_set_header Connection "upgrade";
    proxy_set_header Host $host;
    proxy_read_timeout 1h;
}
```

The server limits message size, message rate, and the total number of connections. It does not limit connections per address, so do that in the proxy when it is public.

### Settings

`server/Camitan.Server/appsettings.json`, section `Game`; in a container, use environment variables such as `Game__TurnSeconds=90`.

| Setting | Default | Meaning |
|---|---|---|
| `TurnSeconds` | 60 | Thinking time per turn |
| `ResponseSeconds` | 20 | Time to answer an offer or to discard |
| `AbsentTurnSeconds` | 15 | Turn time after two expired turns in a row |
| `BotTakeoverSeconds` | 20 | When a bot plays for a lost connection |
| `QueueFillSeconds` | 30 | When bots complete a match with two or three people |
| `TradeOffersPerTurn` | 6 | Offers one player may make per turn |
| `VictoryPointTarget` | 10 | Points to win |
| `MaxConnections` | 200 | Open connections |

`/healthz` reports connected players, the queue, and running matches. Matches live in memory: restarting the container ends them, so update when it shows none.

The player and the server come from the same version. A browser still showing an older page is asked to reload when it goes online.
