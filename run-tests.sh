#!/usr/bin/env bash
# Запуск всех тестов. Проекты выполняются ПОСЛЕДОВАТЕЛЬНО:
# параллельные тест-хосты + headless Chromium на машинах с низким лимитом потоков
# (kernel.threads-max) могут исчерпать лимит — pthread_create в Chromium падает.
# Последовательный запуск стабилен везде.
set -euo pipefail
cd "$(dirname "$0")"

for project in \
  tests/CssVideoApi.Domain.Tests \
  tests/CssVideoApi.Application.Tests \
  tests/CssVideoApi.Infrastructure.Tests \
  tests/CssVideoApi.Api.Tests
do
  echo "== $project"
  dotnet test "$project" -v q --nologo
done

echo "Все тесты пройдены."
