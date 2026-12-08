
# Build with one of the export targets, e.g.
#   docker build --target bepinex-mod --output type=local,dest=build\bepinex .
#   docker build --target standalone-mod --output type=local,dest=build\standalone .
# No game files are needed: game, Unity and BepInEx assemblies come from NuGet.

# Standalone loader (version.dll), cross-compiled for Windows with MinGW.
FROM debian:bookworm-slim AS loader
RUN apt-get update && apt-get install -y --no-install-recommends gcc-mingw-w64-x86-64 && rm -rf /var/lib/apt/lists/*
WORKDIR /loader
COPY src/Loader/version.c src/Loader/version.def ./
RUN x86_64-w64-mingw32-gcc -shared -O2 -s -static-libgcc -o version.dll version.c version.def

FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:65f3c7c6a25a239ab3e6719f2896147e7b68242ff2d8818dd70498bde6ef8bea AS build
WORKDIR /app
# The whole folder, .git included, so the version can come from git tags.
COPY . ./
RUN command -v git >/dev/null || (apt-get update && apt-get install -y --no-install-recommends git)
COPY --from=loader /loader/version.dll build/version.dll
# true/false from the docker-build scripts (git status on the host); empty = check git status here.
ARG GIT_DIRTY=
# Output goes outside /app: a new folder in the repo would count as an uncommitted change and make the next build -dev.
# BepInEx mod -> /out/mod_zacharyacoon_recent-players_v*.dll
RUN dotnet publish RecentPlayers.csproj -o /out -p:GitDirty=$GIT_DIRTY
# Standalone mod -> /out-standalone/version.dll and /out-standalone/mod_zacharyacoon_recent-players_v*.dll
RUN dotnet build src/Standalone -c Release -p:Install=false -p:OutDir2=/out-standalone -p:GitDirty=$GIT_DIRTY

# Export stages: only the built files, so `docker build --output` writes just those.
FROM scratch AS bepinex-mod
COPY --from=build /out/mod_zacharyacoon_recent-players_*.dll /

FROM scratch AS standalone-mod
COPY --from=build /out-standalone/ /
