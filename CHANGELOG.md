**v1.24-beta — Не опубликовано / Unreleased**

### Русский

- Исправления ошибок и багов

### English

- Bug fixes

**v1.23-beta — 29.12.2026**

### Русский

- На вкладке Tor можно выбрать браузер, системный прокси Windows или режим «Весь ПК · TUN». В режиме TUN через Tor идут TCP и запросы DNS. Остальной UDP блокируется.
- Кнопка «Запустить» подключает Tor и открывает браузер после проверки связи. Если установленный в Program Files Zen уже запущен, Honey Clit открывает отдельную копию с временным профилем.
- Мосты Tor Project можно запросить через текущий VPN и указать Россию для подбора мостов.

### English

- The Tor tab now offers Browser, Windows proxy and Entire PC · TUN. TUN routes TCP and DNS through Tor and blocks other UDP traffic.
- Launch connects to Tor and opens the browser after the connection check. If Zen installed in Program Files is already running, Honey Clit starts a separate copy with a temporary profile.
- You can request Tor Project bridges through the active VPN and select Russia as the region.

**v1.22-beta — 29.12.2026**

### Русский

- Добавлена вкладка Tor. Локальный SOCKS5 принимает доменные имена и адреса .onion без дополнительного TUN-адаптера.
- Можно выбрать obfs4, Snowflake или WebTunnel, добавить мосты вручную и включить автовыбор транспорта.
- Браузер, запущенный через вкладку Tor, получает временный профиль. При обрыве связи фильтр Windows блокирует прямые подключения этого браузера.

### English

- The Tor tab provides a local SOCKS5 proxy for domain names and .onion addresses without a separate TUN adapter.
- Choose obfs4, Snowflake or WebTunnel, paste bridge lines, or let the app select a transport.
- Browsers launched from the Tor tab use a temporary profile. A Windows filter blocks direct connections from that browser if Tor disconnects.

**v1.21-beta — 28.12.2026**

### Русский

- График трафика приостанавливает анимацию, когда открыто диалоговое окно. После закрытия график показывает свежие данные.
- Процесс восстановления сети расходует меньше памяти и завершается после отключения VPN, если сетевые настройки восстановлены.
- При обновлении нескольких подписок приложение сохраняет результаты за один раз. Ускорены разбор подписок и объединение списков серверов.
- При переходе на другую вкладку приложение освобождает строки списков серверов и подписок. Поиск и выбор сервера сохраняются.

### English

- The traffic chart pauses its animation while a dialog is open and shows current data when you close it.
- The network recovery process uses less memory and exits when the VPN disconnects and network settings have been restored.
- A subscription refresh saves all results together. Parsing subscriptions and merging server lists take less time.
- Switching tabs releases the server and subscription rows. The search query and selected server are preserved.

**v1.20-beta — 28.12.2026**

### Русский

- При импорте и обновлении подписки Honey Clit распознаёт запрос ID устройства (HWID) и сообщает о лимите устройств. Отправку ID нужно разрешить для конкретного адреса. Разрешение можно отозвать в меню подписки.
- Ссылки и ключи в окне добавления серверов скрыты. Чтобы проверить введённые данные, нажмите на значок глаза.
- Исправлен импорт Base64 с метаданными. При ошибке сохраняется прежний формат подписки.
- Ускорены поиск по серверам и чтение счётчиков трафика. Когда все подписки скрыты или автообновление отключено, таймер подписок не работает.
- Заголовок карточки изменён на «Zapret». Исправлены подсказки установщика.

### English

- Honey Clit recognizes device ID (HWID) requests and device limits when importing or refreshing subscriptions. Sending an ID requires approval for a specific address. Revoke permission in the subscription menu.
- The Add servers dialog hides links and keys. Select the eye icon to review the input.
- Fixed Base64 imports with metadata. A failed import keeps the previous subscription format.
- Server searches and traffic counter reads take less time. The subscription timer stops when all subscriptions are hidden or automatic refresh is off.
- Renamed the card to Zapret and corrected the setup instructions.

**v1.19-beta — 27.12.2026**

### Русский

- Добавлена умная маршрутизация через системный прокси Windows без TUN. Через VPN идут адреса из базы и отдельные сервисы с региональными ограничениями.
- База проверяется каждые 5 часов, пока выбран умный режим. Новые правила применяются без перезапуска подключения.
- YouTube и Discord можно по отдельности оставить на прямом подключении для Zapret.

### English

- Smart routing uses the Windows system proxy without TUN. It sends listed destinations and selected region-restricted services through the VPN.
- The app checks the lists every 5 hours while Smart routing is selected. New rules take effect without restarting the connection.
- YouTube and Discord can connect directly for Zapret. Each has a separate switch.

**v1.18-beta — 27.12.2026**

### Русский

- В «Кастомизации» можно настроить прозрачность карточек, фон окна, скругление и скорость анимаций.
- Встроенная палитра поддерживает HEX и RGB для акцента, рамки фокуса, подсветки и линий графика.
- В разделе «Мои стили» можно сохранить до 12 вариантов оформления.

### English

- Customization now includes card transparency, window backgrounds, corner radii and animation speed.
- The built-in color picker accepts hex and RGB values for the accent, focus ring, background tint and chart lines.
- My styles stores up to 12 personal themes.

**v1.17-beta — 27.12.2026**

### Русский

- Когда Discord работает вне VPN, а у сети нет IPv6, DNS в TUN возвращает для Discord только IPv4-адреса.

### English

- When Discord connects directly on an IPv4-only network, TUN DNS returns only IPv4 addresses for Discord.

**v1.16-beta — 27.12.2026**

### Русский

- Исправлены отступы и подсказка пинга. Из настроек убраны дублирующий переход в «Кастомизацию» и глобальная горячая клавиша.
- В окне обновления видны номер версии, ссылка на GitHub и кнопка перезапуска.

### English

- Fixed ping spacing and tooltip text. Removed the duplicate Customization link and global shortcut from Settings.
- The update dialog shows the version, a link to the GitHub release and a restart button.

**v1.15-beta — 27.12.2026**

### Русский

- Фильтр «Исключать LTE» скрывает серверы LTE в списке, поиске, избранном и трее.

### English

- Exclude LTE hides LTE servers in the list, search results, favorites and tray.

**v1.14-beta — 27.12.2026**

### Русский

- В «Маршрутизации» остались два режима. При выборе режима или изменении правил клиент сам выбирает TUN и сохраняет список.
- В режиме «Только выбранные» Windows может проверять доступ к интернету через физический адаптер. Изменена обработка DNS для Discord и проверок Windows.
- После создания адаптера TUN клиент перезапускает работающую службу Zapret. Исправлена проверка настроек при уже запущенной службе.
- Автовыбор проверяет до 18 запасных серверов. При обрыве связи или трёх проверках от 900 мс клиент может обновить подписки и сменить сервер. Если это не помогло, он повторяет запрос без VPN. Число повторов ограничено.
- На главной для серверов подписки отображается медиана задержки HTTPS через VPN. В подсказке видны разброс задержки и число неудачных проверок.

### English

- Routing now offers two modes. Choosing a mode or editing rules selects TUN and saves the list automatically.
- In Only selected mode, Windows can check internet connectivity on the physical adapter. DNS handling changed for Discord and Windows connectivity checks.
- Honey Clit restarts its running Zapret service after creating the TUN adapter. Settings validation now works with the service running.
- Automatic selection checks up to 18 backup servers. After an outage or three checks of 900 ms or more, the client can refresh subscriptions and switch servers. If this fails, it retries without the VPN. Retries are limited.
- For subscription servers, Home shows the median HTTPS delay through the VPN. Hover over the value to see delay variation and failed checks.

**v1.13-beta — 27.12.2026**

### Русский

- В разделе «Маршрутизация» режим подключения и правила теперь применяются вместе. Редактор показывает номер ошибочной строки и число приложений, доменов и подсетей.
- В «Кастомизации» можно выбрать тему, цвет акцента, фон карточки сервера и компактное меню. Сброс оформления сохраняет правила и подписки.
- График и счётчики используют общие данные. Клиент читает каталог флагов один раз за запуск.
- При сбое HTTPS автовыбор проверяет до трёх запасных серверов. История изменений открывается по нажатию на номер версии.

### English

- Routing now applies the connection mode and rules together. The editor shows the invalid line number and counts apps, domains and subnets.
- Customization includes themes, accent colors, server card backgrounds and an icon-only sidebar. Resetting appearance keeps your rules and subscriptions.
- The chart and counters share the same data. The client reads the flag archive index once per run.
- If the HTTPS check fails, automatic selection checks up to three fallback servers. Click the version number to open the changelog.

**v1.12-beta — Не опубликовано / Unreleased**

### Русский

- Для российских серверов на главной странице добавлена отдельная иллюстрация в светлой и AMOLED-темах.

### English

- Russian servers now have a custom illustration on the home screen in both light and AMOLED themes.

**v1.11-beta — Не опубликовано / Unreleased**

### Русский

- На карточке активного сервера флаг занимает правую часть фона и плавно исчезает у текста. В светлой теме у маленьких флагов появилась тонкая рамка.

### English

- The active server card shows a blurred flag on the right that fades toward the text. Small flags have a thin outline in the light theme.

**v1.10-beta — Не опубликовано / Unreleased**

### Русский

- Если первый сервер при автовыборе не проходит проверку HTTPS, приложение проверяет до трёх запасных серверов и повторяет подключение.
- Первичный поиск при автовыборе ограничен шестью секундами. Серверы с недавними сбоями проверяются в последнюю очередь.

### English

- If the first automatically selected server fails the HTTPS check, the client checks up to three alternatives and retries the connection.
- The initial automatic scan stops after six seconds. Servers with recent failures rank last.

**v1.09-beta — Не опубликовано / Unreleased**

### Русский

- В светлой и AMOLED-темах кнопки, переключатели и графики теперь серые. Цвет ободка кнопки питания показывает состояние подключения.
- Пункты меню расположены по центру боковой панели. Если высоты окна не хватает, меню прокручивается отдельно.
- Флаг активного сервера отображается под наклоном и плавно исчезает при отключении.

### English

- Light and AMOLED themes now use gray buttons, switches and charts. The power button ring indicates connection status.
- The sidebar menu is vertically centered and scrolls independently in short windows.
- The active server flag appears at an angle and fades out on disconnect.

**v1.08-beta — Не опубликовано / Unreleased**

### Русский

- Исправлен сбой при закрытии меню трея. Потеря фокуса могла повторно закрыть то же окно.
- На главной странице выровнены отступы в карточке «Маршрутизация». В поиске серверов и при добавлении подписки текст начинается на одной линии с подсказкой.
- Из настроек убран раздел «Сеть». Клиент продолжает использовать сохранённые значения.

### English

- Fixed a crash when the tray menu lost focus while closing.
- Adjusted spacing in the Routing card. Typed text now aligns with placeholders in server search and subscription fields.
- Removed the Network section from Settings. The client keeps using saved values.

**v1.07-beta — Не опубликовано / Unreleased**

### Русский

- Исправлена ошибка синтаксиса фильтра WinDivert, из-за которой служба Zapret не запускалась при включении TUN. Добавлена проверка компиляции фильтров всех 24 стратегий.

### English

- Fixed a WinDivert filter syntax error that prevented Zapret from starting with TUN. Added filter compilation tests for all 24 strategies.

**v1.06-beta — Не опубликовано / Unreleased**

### Русский

- При первом подключении TUN клиент автоматически обновляет фильтр работающей встроенной службы Zapret. Фильтр исключает адреса виртуального адаптера Honey Clit. При ошибке запуска клиент возвращает прежнюю конфигурацию.

### English

- On the first TUN connection, the client automatically updates the running built-in Zapret service to exclude the Honey Clit adapter addresses. If the service fails to start, the client restores its previous configuration.

**v1.05-beta — Не опубликовано / Unreleased**

### Русский

- Исправлен конфликт TUN и встроенного Zapret, из-за которого зависали HTTPS-запросы. Honey Clit приостанавливает работающую службу Zapret на время TUN и запускает её после отключения.

### English

- Fixed HTTPS requests hanging when TUN and built-in Zapret ran together. Honey Clit pauses the running Zapret service while TUN is active and restarts it on disconnect.

**v1.04-beta — Не опубликовано / Unreleased**

### Русский

- В TUN с правилами EXE локальный прокси остаётся доступен приложениям, которые запомнили его адрес. Оба пути используют одни правила маршрутизации.
- В окне «Процессы» вместе с дочерними процессами можно добавить запущенные EXE из того же пакета WindowsApps.

### English

- TUN with EXE rules keeps the local proxy available to apps that cached its address. Both paths use the same routing rules.
- The process picker can include running executables from the same WindowsApps package along with child processes.

**v1.03-beta — Не опубликовано / Unreleased**

### Русский

- На главной странице за карточкой активного сервера появляется флаг его страны. Фон меняется при смене страны и исчезает при отключении.

### English

- The active server card on Home shows its country flag in the background. The flag changes with the country and disappears on disconnect.

**v1.02-beta — Не опубликовано / Unreleased**

### Русский

- В разделе подписок можно выбрать ссылки, JSON или YAML. В автоматическом режиме клиент запрашивает другой формат при ошибке разбора или HTTP 406.
- Добавлен импорт ссылок Hysteria2, JSON Xray и sing-box, простых списков Clash YAML.
- Перед включением системного прокси клиент проверяет HTTPS через выбранный сервер.
- В TUN клиент ждёт обновления списка интерфейсов для правил по процессам. В списке приложений можно добавить запущенные дочерние процессы.
- Импорт WireGuard принимает повторяющиеся Address и AllowedIPs, а также PresharedKey. Удалена регистрация через недокументированный API Cloudflare.
- История изменений открывается при первом показе окна новой версии и по нажатию на номер версии.
- Добавлен импорт клиентских ключей AmneziaWG и WireGuard из vpn:// и файлов .vpn, .json и .conf. Серверы доступны на главной, в общем списке и в трее.
- Клиент распознаёт отказ провайдера в Base64 и прекращает повторные запросы.
- В TUN правила EXE теперь учитывают разный регистр букв в имени и пути. Полный путь ограничивает правило указанной папкой.

### English

- Subscriptions now offer links, JSON and YAML. Auto mode retries another format after a parse error or HTTP 406.
- Added Hysteria2 links, Xray and sing-box JSON, and simple Clash YAML lists.
- The client checks HTTPS through the selected server before enabling the system proxy.
- TUN waits for the interface list to refresh when using process rules. The app picker can include running child processes.
- WireGuard imports now accept repeated Address and AllowedIPs entries and PresharedKey. Removed registration through an undocumented Cloudflare API.
- The changelog opens on the first visible launch of each version and when you click the version number.
- Import AmneziaWG and WireGuard client keys from vpn:// links and .vpn, .json or .conf files. Select servers on Home, in Servers or from the tray.
- The client stops retrying when it detects a Base64-encoded provider refusal.
- TUN matches executable names and paths case-insensitively. Full paths still restrict the rule to the specified folder.

**v1.01-beta — 22.12.2026**

### Русский

- Добавлены автоматическая и ручная проверка обновлений через GitHub для обеих версий.
- Клиент проверяет подпись пакета и пытается восстановить файлы при сбое замены.
- Номер версии виден в боковой панели и настройках.

### English

- Added automatic and manual GitHub update checks for both editions.
- The client verifies package signatures and attempts rollback if replacement fails.
- The sidebar and Settings show the version.

**v0.3.1-beta.1 — 21.12.2026**

### Русский

- Первая бета для Windows x64 вышла в виде установщика и архива Portable.
- Добавлены подписки, выбор сервера, профили WARP и маршрутизация приложений через TUN.

### English

- Released the first Windows x64 beta as an installer and a portable archive.
- Added subscriptions, server selection, WARP profiles and per-app routing in TUN mode.
