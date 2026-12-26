# Build context: the repository root (see compose.yaml).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY . .
RUN dotnet publish src/Presenters/Genealogie.Api -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
WORKDIR /app
COPY --from=build /app .
# A named volume takes the ownership of the directory it is mounted on, so the non-root user can write there.
COPY scripts/snapshot.sh scripts/read-one-time-code.sh /app/
RUN mkdir -p /app/data /app/keys /app/documents /app/backups \
    && chown "$APP_UID" /app/data /app/keys /app/documents /app/backups \
    && chmod 700 /app/data /app/keys /app/documents /app/backups
USER $APP_UID
ENTRYPOINT ["dotnet", "Genealogie.Api.dll"]
