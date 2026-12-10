# syntax=docker/dockerfile:1
# Pati İz backend — çok aşamalı imaj. Build bağlamı: backend/
# Hedefler:  --target api (varsayılan, son aşama)  |  --target worker

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Önce yalnız proje dosyaları: restore katmanı kod değişikliklerinde önbellekten gelir.
COPY global.json Directory.Build.props ./
COPY src/PatiIz.Domain/PatiIz.Domain.csproj src/PatiIz.Domain/
COPY src/PatiIz.Application/PatiIz.Application.csproj src/PatiIz.Application/
COPY src/PatiIz.Infrastructure/PatiIz.Infrastructure.csproj src/PatiIz.Infrastructure/
COPY src/PatiIz.Api/PatiIz.Api.csproj src/PatiIz.Api/
COPY src/PatiIz.Worker/PatiIz.Worker.csproj src/PatiIz.Worker/
RUN dotnet restore src/PatiIz.Api/PatiIz.Api.csproj \
    && dotnet restore src/PatiIz.Worker/PatiIz.Worker.csproj

COPY src/ src/
RUN dotnet publish src/PatiIz.Api/PatiIz.Api.csproj -c Release -o /out/api --no-restore -p:UseAppHost=false \
    && dotnet publish src/PatiIz.Worker/PatiIz.Worker.csproj -c Release -o /out/worker --no-restore -p:UseAppHost=false

# Ortak çalışma zamanı: Infrastructure ASP.NET Core Identity kullandığı için worker da aspnet imajında çalışır.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# curl yalnız Compose sağlık kontrolü için.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && apt-get clean \
    && rm -rf /var/lib/apt/lists/*
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1
WORKDIR /app

FROM runtime AS worker
COPY --from=build /out/worker .
ENV Worker__HeartbeatFile=/tmp/patiiz-worker.heartbeat
USER $APP_UID
ENTRYPOINT ["dotnet", "PatiIz.Worker.dll"]

FROM runtime AS api
COPY --from=build /out/api .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "PatiIz.Api.dll"]
