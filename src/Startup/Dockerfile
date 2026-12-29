FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS base
WORKDIR /app

# tzdata provides the IANA time zones (e.g. America/Argentina/Buenos_Aires) for the server time zone setting.
# icu-data-full: icu-libs alone brings the English culture data only, so a player's language like
# "pl" isn't found and every player gets the English texts.
RUN apk add --no-cache icu-libs icu-data-full tzdata
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

EXPOSE 8080
EXPOSE 45901
EXPOSE 45902
EXPOSE 45903
EXPOSE 45904
EXPOSE 45905
EXPOSE 45906
EXPOSE 44405
EXPOSE 45980

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

# OpenMU-YANG: disable telemetry/logo, collapse restore+build+publish into one pass,
# reuse BuildKit NuGet cache, skip .nupkg packing and diagnostic analyzers (source generators still run).
# Pass --build-arg RUN_ANALYZERS=true to re-enable analyzers during image builds.
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1
ARG RUN_ANALYZERS=false

COPY . .

WORKDIR /src/Startup

RUN --mount=type=cache,id=openmu-nuget,target=/root/.nuget/packages \
    dotnet publish "MUnique.OpenMU.Startup.csproj" \
        -c Release \
        -o /app/publish \
        -p:ci=true \
        -p:GeneratePackageOnBuild=false \
        -p:RunAnalyzersDuringBuild=${RUN_ANALYZERS}

FROM base AS final
WORKDIR /app

COPY --from=build /app/publish .

# The container runs as a non-root user, but /app belongs to root. Directories the
# application writes to have to be created and made writable beforehand - the data
# protection key ring among them, which protects the admin panel sessions.
RUN mkdir -p /app/logs /app/data-protection-keys && chmod 777 /app/logs /app/data-protection-keys

ARG APP_UID=1000
USER ${APP_UID}

ENTRYPOINT ["dotnet", "MUnique.OpenMU.Startup.dll", "-autostart"]
