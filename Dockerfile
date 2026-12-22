FROM mcr.microsoft.com/dotnet/sdk:10.0.401-alpine3.24 AS build
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/VoiceCloning.Domain/*.csproj src/VoiceCloning.Domain/
COPY src/VoiceCloning.Application/*.csproj src/VoiceCloning.Application/
COPY src/VoiceCloning.Infrastructure/*.csproj src/VoiceCloning.Infrastructure/
COPY src/VoiceCloning.Api/*.csproj src/VoiceCloning.Api/
COPY src/VoiceCloning.Worker/*.csproj src/VoiceCloning.Worker/
RUN dotnet restore src/VoiceCloning.Api && dotnet restore src/VoiceCloning.Worker
COPY src src
RUN dotnet publish src/VoiceCloning.Api -c Release --no-restore -o /app/api \
    && dotnet publish src/VoiceCloning.Worker -c Release --no-restore -o /app/worker

FROM mcr.microsoft.com/dotnet/aspnet:10.0.12-alpine3.24 AS base
WORKDIR /app
# Npgsql looks for Kerberos at the start and prints an error without it.
RUN apk add --no-cache krb5-libs && mkdir /data && chown $APP_UID /data
ENV Storage__Root=/data/files DataProtection__KeysDirectory=/data/keys Presets__Directory=/app/presets
VOLUME /data

FROM base AS worker
COPY --from=build /app/worker .
USER $APP_UID
ENTRYPOINT ["dotnet", "VoiceCloning.Worker.dll"]

FROM base AS api
RUN apk add --no-cache ffmpeg
COPY --from=build /app/api .
COPY presets presets
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --start-period=30s CMD wget -qO /dev/null http://localhost:8080/health || exit 1
ENTRYPOINT ["dotnet", "VoiceCloning.Api.dll"]
