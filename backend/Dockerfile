# syntax=docker/dockerfile:1
# Pati İz API — çok aşamalı imaj. Build bağlamı: backend/

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Önce yalnız proje dosyaları: restore katmanı kod değişikliklerinde önbellekten gelir.
COPY global.json Directory.Build.props ./
COPY src/PatiIz.Domain/PatiIz.Domain.csproj src/PatiIz.Domain/
COPY src/PatiIz.Application/PatiIz.Application.csproj src/PatiIz.Application/
COPY src/PatiIz.Infrastructure/PatiIz.Infrastructure.csproj src/PatiIz.Infrastructure/
COPY src/PatiIz.Api/PatiIz.Api.csproj src/PatiIz.Api/
RUN dotnet restore src/PatiIz.Api/PatiIz.Api.csproj

COPY src/ src/
RUN dotnet publish src/PatiIz.Api/PatiIz.Api.csproj -c Release -o /app --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# curl yalnız Compose sağlık kontrolü için.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && apt-get clean \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "PatiIz.Api.dll"]
