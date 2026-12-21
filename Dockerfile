# syntax=docker/dockerfile:1

# Both bases are pinned by digest (immutable) and by an exact version tag so
# Dependabot/Renovate can bump them. aspnet 10.0.16 carries the 2026 .NET
# security fixes; sdk 10.0.405 is what the floating `sdk:10.0` tag resolved to.
FROM mcr.microsoft.com/dotnet/sdk:10.0.405@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e AS build
WORKDIR /src

COPY ./Migracion_a_C/WebApplication1 ./Migracion_a_C/WebApplication1

RUN dotnet restore ./Migracion_a_C/WebApplication1/WebApplication1/WebApplication1.csproj

RUN dotnet publish ./Migracion_a_C/WebApplication1/WebApplication1/WebApplication1.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:48d998547a4ababd526e52f9d11420393ca8671648025978813ec7f46feae8b4 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .

EXPOSE 8080

# Run unprivileged: the aspnet image ships a non-root `app` user (UID/GID 1654,
# exported as $APP_UID). Port 8080 needs no privileges.
USER $APP_UID

ENTRYPOINT ["dotnet", "WebApplication1.dll"]
