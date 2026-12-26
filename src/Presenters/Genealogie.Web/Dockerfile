# Build context: the repository root (see compose.yaml).
FROM node:24-alpine AS client
WORKDIR /client
COPY src/Presenters/Genealogie.Web/ClientApp/package.json src/Presenters/Genealogie.Web/ClientApp/package-lock.json ./
RUN npm ci
COPY src/Presenters/Genealogie.Web/ClientApp/ .
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY . .
RUN dotnet publish src/Presenters/Genealogie.Web -c Release -o /app -p:BuildClient=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
WORKDIR /app
COPY --from=build /app .
COPY --from=client /client/dist/genealogie-web/browser ./wwwroot
USER $APP_UID
ENTRYPOINT ["dotnet", "Genealogie.Web.dll"]
