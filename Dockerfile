FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:65f3c7c6a25a239ab3e6719f2896147e7b68242ff2d8818dd70498bde6ef8bea AS build
WORKDIR /app
COPY . ./
RUN command -v git >/dev/null || (apt-get update && apt-get install -y --no-install-recommends git)
# build/bepinex/mod_zacharyacoon_recent-players_v*.dll
RUN dotnet publish RecentPlayers.csproj -o build/bepinex
# build/thunderstore.io/lethalcompany_zacharyacoon_recentplayers_v*.zip
RUN pwsh ./thunderstore-zip.ps1

FROM scratch AS bepinex-mod
COPY --from=build /app/build/bepinex/mod_zacharyacoon_recent-players_*.dll /bepinex/
COPY --from=build /app/build/thunderstore.io/ /thunderstore.io/
