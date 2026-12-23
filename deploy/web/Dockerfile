# The game server and the web player in one image (ADR 0022). Both are built beforehand, because neither Unity nor the
# .NET SDK fits on the home server: see .github/workflows/deploy.yml and .docs/guides/web-deploy.md.
# Context: repository root.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
ARG WEB_PLAYER=build/WebGL/gatan
WORKDIR /app
COPY build/server .
COPY ${WEB_PLAYER} wwwroot
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Camitan.Server.dll"]
