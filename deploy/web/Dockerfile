# The game server and the web player in one image (ADR 0022). Both are built beforehand, because Unity needs a license
# and more memory than the home server has: .github/workflows/deploy.yml does it, or see .docs/guides/web-deploy.md.
# Context: repository root.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
ARG WEB_PLAYER=build/WebGL/gatan
WORKDIR /app
COPY build/server .
COPY ${WEB_PLAYER} wwwroot
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Camitan.Server.dll"]
