# The Fily image: the host plus the built-in plug-ins in /app/plugins.
# Build: docker build -t fily .
# NuGet and npm packages are kept in BuildKit cache mounts, so a rebuild downloads only new or
# changed packages. Clear them with: docker builder prune --filter type=exec.cachemount
# The build stage always runs on the build machine's platform: the output is portable IL and
# JavaScript, so a multi-platform build (linux/amd64,linux/arm64) compiles once and needs no emulation.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
# Plug-in frontends are built with npm and Vite (SplicerNpmBuild)
ARG NODE_VERSION=22.24.0
RUN arch=$(dpkg --print-architecture | sed 's/amd64/x64/') \
    && cd /tmp && curl -fsSLO "https://nodejs.org/dist/v$NODE_VERSION/node-v$NODE_VERSION-linux-$arch.tar.gz" \
    && curl -fsSL "https://nodejs.org/dist/v$NODE_VERSION/SHASUMS256.txt" | grep " node-v$NODE_VERSION-linux-$arch.tar.gz\$" | sha256sum -c - \
    && tar -xzf "node-v$NODE_VERSION-linux-$arch.tar.gz" -C /usr/local --strip-components=1 \
    && rm "node-v$NODE_VERSION-linux-$arch.tar.gz"
# NuGet packages go to the cache mount below. npm takes cached packages without asking the registry
# again, and skips the audit and funding requests.
ENV NUGET_PACKAGES=/root/.nuget/packages npm_config_prefer_offline=true npm_config_audit=false npm_config_fund=false npm_config_update_notifier=false
WORKDIR /src
COPY . .
RUN --mount=type=cache,target=/root/.nuget/packages \
    --mount=type=cache,target=/root/.npm \
    dotnet publish src/EByte.Fily.Host -c Release -o /app -p:FilyAnalyzers=false \
    && for plugin in plugins/*/*.csproj; do dotnet build "$plugin" -c Release -p:FilyAnalyzers=false || exit 1; done \
    && cp -r artifacts/plugins /app/plugins

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "EByte.Fily.Host.dll"]
