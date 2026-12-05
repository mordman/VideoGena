# ---- Этап 1: сборка + тесты ----
# Тесты запускаются внутри сборки образа: интеграционные тесты с реальными
# Chromium/ffmpeg пропускаются автоматически (их нет в sdk-образе),
# остальные 160+ тестов обязаны пройти.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Копируем проекты и восстанавливаем пакеты (кэшируемый слой).
COPY CssVideoApi.slnx ./
COPY src/CssVideoApi.Domain/CssVideoApi.Domain.csproj src/CssVideoApi.Domain/
COPY src/CssVideoApi.Application/CssVideoApi.Application.csproj src/CssVideoApi.Application/
COPY src/CssVideoApi.Infrastructure/CssVideoApi.Infrastructure.csproj src/CssVideoApi.Infrastructure/
COPY src/CssVideoApi.Host/CssVideoApi.Host.csproj src/CssVideoApi.Host/
COPY tests/CssVideoApi.Domain.Tests/CssVideoApi.Domain.Tests.csproj tests/CssVideoApi.Domain.Tests/
COPY tests/CssVideoApi.Application.Tests/CssVideoApi.Application.Tests.csproj tests/CssVideoApi.Application.Tests/
COPY tests/CssVideoApi.Infrastructure.Tests/CssVideoApi.Infrastructure.Tests.csproj tests/CssVideoApi.Infrastructure.Tests/
COPY tests/CssVideoApi.Api.Tests/CssVideoApi.Api.Tests.csproj tests/CssVideoApi.Api.Tests/
RUN dotnet restore CssVideoApi.slnx

# Копируем исходники и запускаем тесты (последовательно — стабильнее
# на машинах с низким лимитом потоков; см. run-tests.sh).
COPY src/ src/
COPY tests/ tests/
RUN for p in tests/CssVideoApi.Domain.Tests tests/CssVideoApi.Application.Tests \
            tests/CssVideoApi.Infrastructure.Tests tests/CssVideoApi.Api.Tests; \
    do dotnet test "$p" -c Release --no-restore --nologo || exit 1; done

# Публикация.
RUN dotnet publish src/CssVideoApi.Host/CssVideoApi.Host.csproj \
    -c Release --no-restore -o /app/publish /p:UseAppHost=false --nologo

# ---- Этап 2: рантайм ----
# aspnet:10.0 слушает 8080 (ASPNETCORE_HTTP_PORTS). Системный Chromium из apt
# (не браузеры Playwright) + ffmpeg + шрифты с кириллицей.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        chromium \
        ffmpeg \
        fonts-liberation2 \
        fonts-dejavu-core \
        curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .

# Системный Chromium: рендерер добавит --no-sandbox/--disable-dev-shm-usage.
ENV RENDERING__CHROMIUMEXECUTABLEPATH=/usr/bin/chromium

# Готовые видео кладём в volume /app/data/videos.
ENV STORAGE__ROOT=/app/data/videos
VOLUME /app/data

EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl -fsS http://localhost:8080/api/health || exit 1

# dotnet-образы создают непривилегированного пользователя APP_UID (1654).
USER $APP_UID
ENTRYPOINT ["dotnet", "CssVideoApi.Host.dll"]
