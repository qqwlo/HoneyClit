# Build • Сборка

Windows x64 · .NET Framework 4.8 · PowerShell 7 · Go 1.27.5

From the repository root, run one of these commands. The first build downloads Go dependencies and a pinned sing-box archive. The build compiles HoneyWarp locally. The output folder contains the client and runtime dependencies.

Из корня репозитория выполните одну из команд. Первая сборка загружает зависимости Go и архив sing-box с проверкой SHA-256. HoneyWarp собирается локально. В папке результата находятся клиент и компоненты для его запуска.

```powershell
./build.ps1
./build.ps1 -Dev -DevFolder portable
```

| Command | Output |
| --- | --- |
| Default | `dist/Honey Clit.exe` |
| Portable | `build/portable/Honey Clit.exe` |

For a local test build use `./build.ps1 -Test Smoke` then `./dist/Smoke.exe`. The update test expects both ZIP files and their .sig files from [the release](https://github.com/qqwlo/HoneyClit/releases/tag/v1.22-beta) under `release/1.22-beta`, plus both local builds under `build/installer` and `build/portable`. The official signing key is not part of this repository. Independent builds should turn off automatic updates if they need to retain local changes.

Для локальной проверки выполните `./build.ps1 -Test Smoke`, затем `./dist/Smoke.exe`. Закрытый ключ официальной сборки в репозиторий не входит. Для сохранения собственных изменений в локальной сборке отключите автоматические обновления.

[Update design / Обновления](packaging/UPDATES.md) · [Flowseal license](Vendor/LICENSE-Flowseal.txt) · [HoneyWarp dependencies](Vendor/LICENSE-Warp.txt)

## Smart routing tests

Build and run `SmartTest` to test loopback routing, rule reload and proxy recovery in a temporary HKCU key. Pass `download` to use the current lists. `SmartLive --selected-server` sends HTTPS requests to the test sites in tests/SmartLive.cs using an isolated core and your selected subscription server. Add `--relay` to download the lists through that server. These tests leave the desktop proxy and TUN configuration in place.

## Tor Expert Bundle

The build uses [Tor Expert Bundle 16.0.4 for Windows x64](https://dist.torproject.org/torbrowser/16.0.4/) and verifies the archive against the [published SHA-256](https://dist.torproject.org/torbrowser/16.0.4/sha256sums-signed-build.txt). Only Tor, Lyrebird, the transport configuration and licenses are embedded. The executable files are extracted and checked when a user starts Tor or requests bridges. To use a local archive, run the following command before the first build.

Для сборки нужен Tor Expert Bundle 16.0.4 под Windows x64. Скрипт проверяет SHA-256 архива и содержимое кэша. В приложение входят Tor, Lyrebird, настройки транспортов и лицензии. Они распаковываются при первом запуске Tor или запросе мостов. Чтобы использовать локальный архив, перед первой сборкой выполните команду ниже.

```powershell
./tools/tor-bundle.ps1 -Archive ./tor-expert-bundle-windows-x86_64-16.0.4.tar.gz
```

## Regression tests

Run `./tests/run.ps1` from PowerShell 7 with the build dependencies installed. Logs go to `build/*-regression.log`. The suite uses test profiles and loopback listeners. FeedHttp tests device permissions with an in-process handler. It sends no device ID to a provider. The suite does not install a system service or apply an update.

Запустите `./tests/run.ps1` в PowerShell 7 после установки зависимостей. Журналы находятся в `build/*-regression.log`. Тесты работают на временных профилях и локальных соединениях. FeedHttp проверяет ID устройства на имитации ответов провайдера без отправки ID в сеть. Набор тестов не устанавливает системные службы и не применяет обновления.

TorFence uses temporary Windows Filtering Platform rules on the test process only. It reports a skip without administrator rights. The following optional test uses a temporary profile, contacts Tor Project over a real Tor connection and checks both HTTPS and an official onion service. It returns a nonzero exit code if either check fails.

TorFence ставит временные фильтры Windows только на тестовый процесс. Без прав администратора он сообщает о пропуске. Следующая проверка создаёт временный профиль и обращается к Tor Project через Tor по HTTPS и по адресу .onion. Если любой из запросов не проходит, код возврата будет ненулевым.

```powershell
./build.ps1 -Test TorLive
./dist/TorLive.exe auto
```
