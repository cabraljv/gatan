# Game server plus web player in one image. Build it from the repository root, after scripts/build-web:
#   docker build -f server/Dockerfile -t gatan .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY Directory.Build.props .
COPY Packages/com.camitan.foundation/Runtime Packages/com.camitan.foundation/Runtime
COPY Packages/com.camitan.game/Runtime Packages/com.camitan.game/Runtime
COPY Packages/com.camitan.bots/Runtime Packages/com.camitan.bots/Runtime
COPY Packages/com.camitan.session/Runtime Packages/com.camitan.session/Runtime
COPY Packages/com.camitan.online/Runtime Packages/com.camitan.online/Runtime
COPY server/Camitan.Server server/Camitan.Server
RUN dotnet publish server/Camitan.Server -c Release -o /app -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
COPY Builds/Web wwwroot
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Camitan.Server.dll"]
