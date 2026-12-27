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

For a local test build use `./build.ps1 -Test Smoke` then `./dist/Smoke.exe`. The update test expects both ZIP files and their .sig files from [the release](https://github.com/qqwlo/HoneyClit/releases/tag/v1.19-beta) under `release/1.19-beta`, plus both local builds under `build/installer` and `build/portable`. The official signing key is not part of this repository. Independent builds should turn off automatic updates if they need to retain local changes.

Для локальной проверки выполните `./build.ps1 -Test Smoke`, затем `./dist/Smoke.exe`. Закрытый ключ официальной сборки в репозиторий не входит. Для сохранения собственных изменений в локальной сборке отключите автоматические обновления.

[Update design / Обновления](packaging/UPDATES.md) · [Flowseal license](Vendor/LICENSE-Flowseal.txt) · [HoneyWarp dependencies](Vendor/LICENSE-Warp.txt)

## Smart routing tests

Build and run `SmartTest` to test loopback routing, rule reload and proxy recovery in a temporary HKCU key. Pass `download` to use the current lists. `SmartLive --selected-server` sends HTTPS requests to the test sites in tests/SmartLive.cs using an isolated core and your selected subscription server. Add `--relay` to download the lists through that server. These tests leave the desktop proxy and TUN configuration in place.
