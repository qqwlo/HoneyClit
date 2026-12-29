![Honey Clit for Windows x64](cover.svg)

[Русский](#русский) · [English](#english) · [1.22 beta](https://github.com/qqwlo/HoneyClit/releases/tag/v1.22-beta) · [Changelog](CHANGELOG.md) · [Build](BUILD.md)

[Windows x64 · Setup](https://github.com/qqwlo/HoneyClit/releases/download/v1.22-beta/Honey-Clit-1.22-beta-Setup-x64.exe)　 [Windows x64 · Portable](https://github.com/qqwlo/HoneyClit/releases/download/v1.22-beta/Honey-Clit-1.22-beta-Portable-x64.zip)

## Русский

Honey Clit управляет прокси и VPN-подключениями в Windows. Можно направить через сервер только браузер, исключить игру из туннеля или включить системный прокси. В трее можно сменить сервер и режим подключения.

![Главная страница Honey Clit 1.22, демонстрационные данные](ru-0.png)

### Первое подключение

Нужны Windows 10 или 11 x64, .NET Framework 4.8 и своя подписка или конфигурация для VPN. Для Tor подписка не нужна. Запустите Setup или распакуйте весь архив Portable в папку с правом записи.

1. В «Подписках» нажмите «Добавить подписку» и вставьте ссылку провайдера. Для ключа `vpn://` откройте «Amnezia VPN».
2. Для правил по приложениям откройте «Маршрутизацию» и добавьте EXE. Клиент сам выберет TUN. Для системного прокси откройте «Режим подключения» на главной.
3. В «Серверах» выберите узел или включите автовыбор. На главной нажмите кнопку питания.

### Экраны и настройки

На снимках показаны демонстрационные серверы. Разверните раздел, чтобы увидеть его настройки.

<details>
<summary>Серверы и проверка связи</summary>

Найдите страну или сервер. При ручном выборе автовыбор отключается. Отключите «Исключать LTE», чтобы увидеть LTE-серверы. Клиент проверяет до 18 запасных серверов. На главной показана медиана задержки HTTPS через подключённый сервер. Нажмите на пинг для повторной проверки.

![Список серверов и задержка](ru-1.png)
</details>

<details>
<summary>Подписки и лимит трафика</summary>

Выберите интервал обновления или обновите список вручную. Скрытая подписка хранится в профиле. Её серверы исчезают из списка и автовыбора, если нет другого видимого источника. Лимит отображается, когда его передаёт провайдер.

При вставке ссылки или ключа Honey Clit скрывает текст. Нажмите на значок глаза, чтобы проверить данные.

Если нужен ID устройства, проверьте адрес в запросе и нажмите «Разрешить». Для провайдера, который требует ID сразу, перед добавлением переключите «ID устройства · По запросу» на «ID устройства · При импорте». Отправка начинается только после вашего подтверждения.

Honey Clit использует отдельный ID для каждого адреса провайдера. Разрешение действует для одной подписки и одного HTTPS-адреса (домен и порт). Чтобы отозвать его, откройте меню подписки и выберите «Отключить отправку ID». Занятое место освобождается у провайдера. Если провайдер разрешает только свои приложения, запросите совместимую ссылку.

![Подписки](ru-7.png)
</details>

<details>
<summary>Умная маршрутизация</summary>

1. Выберите сервер в разделе «Серверы». Откройте «Умный режим» и нажмите «Подключить». Режим также доступен на главной и в трее.
2. Оставьте исключения YouTube и Discord включёнными, чтобы эти сервисы работали напрямую с Zapret. Выключите нужное исключение, чтобы направить сервис через VPN. Изменения действуют для новых соединений.
3. Проверьте дату базы. Пока выбран этот режим, клиент проверяет списки каждые 5 часов. Кнопка «Обновить базу» запускает проверку вручную. При ошибке остаётся предыдущая база.

Клиент использует системный прокси Windows без виртуального адаптера. Программы, которые игнорируют настройки прокси, подключаются напрямую. Для правил по EXE используйте TUN. Сценарий настройки прокси Windows (PAC) нужно отключить до подключения.

Список охватывает домены [Re:filter](https://github.com/1andrevich/Re-filter-lists) и [itdoginfo](https://github.com/itdoginfo/allow-domains), IP и подсети [Antifilter](https://antifilter.download/), а также адреса ChatGPT, Claude и Gemini. Это открытые списки. Доступность зависит от провайдера и страны сервера. Для домена учитываются имя и заблокированные подсети. Отдельные IP из списка Antifilter проверяются при обращении по IP, чтобы не отправлять через VPN другие сайты на общем адресе.

![Умная маршрутизация в Honey Clit, демонстрационные данные](ru-8.png)
</details>

<details>
<summary>Маршрутизация по приложениям и адресам</summary>

Выберите «Только выбранные», чтобы направить через VPN приложения и адреса из списка. В режиме «Кроме выбранных» они выходят напрямую. Введите по одному домену, IP, CIDR или EXE в строке. Номер ошибки переводит курсор на нужную строку. Клиент сохраняет корректный список автоматически и перезапускает активное подключение.

Для запуска TUN нужны права администратора. В режиме «Только выбранные» Windows может использовать DNS физического адаптера. Для локального прокси укажите его адрес и порт в приложении с поддержкой HTTP или SOCKS5. Прямой режим игнорирует список.

![Редактор правил TUN](ru-2.png)
</details>

<details>
<summary>Amnezia VPN</summary>

Вставьте клиентский ключ или импортируйте файл .vpn, .json или .conf. Для AmneziaWG и WireGuard нужен один узел с полным маршрутом IPv4. Готовая конфигурация WARP подходит, если она совместима с WireGuard. Клиент не регистрирует устройства в Cloudflare.

![Импорт Amnezia VPN](ru-4.png)
</details>

<details>
<summary>Tor</summary>

![Вкладка Tor](ru-9.png)

1. Откройте **Tor** и прочитайте предупреждение. Для подключения нажмите на луковицу. Дождитесь сообщения «Tor подключён». Проверка проходит через [сервис Tor Project](https://check.torproject.org/).
2. В «Приложениях» выберите браузер. Закройте его обычные окна и нажмите «Запустить». Поддерживаются Firefox, Zen, LibreWolf, Chrome, Edge, Brave, Chromium и Vivaldi. Браузер откроется с временным профилем. Windows может запросить права администратора для фильтра.
3. Открывайте обычные сайты и адреса `.onion` в этом окне. Браузер передаёт имена через SOCKS5. При обрыве связи фильтр блокирует прямые соединения этого EXE, пока открыт временный профиль. Выход из Honey Clit закрывает этот сеанс браузера.
4. Автовыбор сначала проверяет добавленные мосты, затем встроенные obfs4 и Snowflake. Первым из встроенных проверяется последний рабочий транспорт. Для WebTunnel добавьте мост. В «Получить мосты» запросите настройки Tor Project или CAPTCHA. В «Мои мосты» можно вставить строки вручную, по одной в строке. [Другие способы получить мосты](https://support.torproject.org/tor-browser/circumvention/getting-bridges/).

Пока Tor выключен, запрос мостов выполняется вне сети Tor. Если сервис недоступен, подключитесь через Snowflake и повторите запрос. При активном соединении он пойдёт через Tor. Новые мосты применяются при следующем подключении.

В других приложениях укажите адрес из поля «Локальный SOCKS5», включите разрешение имён на прокси (`socks5h`) и отключите прямое подключение. Автоматический фильтр действует только на браузеры, запущенные с этой вкладки. Поддерживается TCP. Системный прокси и адаптеры не меняются. Включённый VPN может влиять на путь до Tor. Для защиты от отслеживания используйте [Tor Browser](https://www.torproject.org/download/).

</details>

<details>
<summary>Zapret</summary>

Zapret обрабатывает прямые подключения. Для управления службой Windows нужны права администратора. При запуске TUN Honey Clit перезапускает свою службу Zapret, если она работает. Остановленные и сторонние службы клиент не запускает.

![Состояние службы и выбор стратегии](ru-3.png)
</details>

<details>
<summary>Кастомизация</summary>

Выберите тему Windows, светлую или тёмную. Для чёрного фона в тёмной теме выберите «Фон окна» → «Без рисунка». Ползунки меняют прозрачность карточек, яркость фона, скругление и скорость анимаций.

Нажмите на разноцветный круг в строке «Цвет акцента». Выберите оттенок на шкале и точку на палитре или введите HEX либо RGB. В этой же палитре можно задать цвет рамки фокуса, подсветки и линий графика. Кнопка «Авто» возвращает цвет темы.

В «Моих стилях» есть четыре готовых варианта. Нажмите «Сохранить стиль» и введите имя, чтобы сохранить свой. Можно сохранить до 12 стилей. Сброс оформления сохраняет стили, подписки и маршрутизацию.

![Цвета и вид карточки сервера](ru-6.png)
</details>

<details>
<summary>Настройки и обновление</summary>

В настройках можно включить восстановление связи. После двух сбоев HTTPS подряд или трёх проверок от 900 мс клиент обновляет видимые подписки и ищет другой сервер. Если это не помогло, он отключает VPN и повторяет запрос. Трафик в этот момент может идти напрямую. Число повторов ограничено. Нажмите на версию внизу меню, чтобы открыть историю изменений.

Автообновление загружает пакет для установленной или portable-версии, проверяет подпись и применяет изменения при следующем запуске. Для перехода с 1.0 обновитесь вручную. Сохраняйте папку Data portable-версии под той же учётной записью Windows.

![Настройки подключения и обновления](ru-5.png)
</details>

Ссылки на подписки и конфигурации содержат данные доступа. Не прикладывайте их к сообщениям об ошибках. Windows DPAPI привязывает профиль к учётной записи пользователя. Программы под этой же учётной записью могут читать профиль. Подпись пакета обновления проверяет сам клиент. Файлы EXE этой беты не подписаны Authenticode.

## English

Honey Clit manages proxy and VPN connections on Windows. You can route a browser through a server, exclude a game from the tunnel or use the Windows system proxy. The tray menu lets you switch servers and connection modes.

![Honey Clit 1.22 home screen with sample data](en-0.png)

### First connection

Use Windows 10 or 11 x64 with .NET Framework 4.8. VPN connections require a subscription or configuration. Tor works without a subscription. Run Setup or extract the entire Portable archive to a writable folder.

1. Open Subscriptions, click Add subscription and paste your provider’s URL. For a `vpn://` key, open Amnezia VPN.
2. For per-app rules, open Routing and add an EXE. Honey Clit selects TUN automatically. To use the Windows proxy instead, open Connection mode on Home.
3. Choose a server or enable automatic selection. Click the power button on Home.

### Screens and settings

Expand a section to see the controls with sample data.

<details>
<summary>Servers and latency</summary>

Search by country or server name. Manual selection turns off automatic selection. Turn off Exclude LTE to show LTE servers. Honey Clit checks up to 18 backup servers. Home shows median HTTPS delay through the active server. Click the value to check again.

![Servers and latency](en-1.png)
</details>

<details>
<summary>Subscriptions and data usage</summary>

Choose a refresh interval or update manually. Hidden subscriptions stay in your profile. Their servers disappear from the list and automatic selection unless another visible source supplies them. The data limit appears when the provider supplies it.

Honey Clit hides pasted links and keys. Select the eye icon to review the input.

If a provider requests a device ID, check the address and select **Allow**. If the provider requires an ID on the first request, change **Device ID · Ask first** to **Device ID · On import** before adding the subscription. Honey Clit still asks for confirmation.

Each provider address gets a separate ID. Permission covers one subscription and one HTTPS origin (host and port). Select **Stop sending device ID** in the subscription menu to revoke it. Remove the device with the provider to free a slot. If a provider only accepts its own apps, ask for a compatible link.

![Subscriptions](en-7.png)
</details>

<details>
<summary>Smart routing</summary>

1. Choose a server, open **Smart routing** and click **Connect**. You can also select this mode on Home or in the tray.
2. Keep the YouTube and Discord exclusions on to use direct connections with Zapret. Turn either exclusion off to send that service through the VPN. Changes affect new connections.
3. Check the database date. Honey Clit checks the lists every 5 hours while this mode is selected. Click **Refresh database** to check manually. A failed check leaves the previous database in place.

This mode uses the Windows system proxy without a virtual adapter. Apps that ignore the system proxy connect directly. Use TUN for EXE rules. Disable any Windows proxy setup script (PAC) before connecting.

The database uses domains from [Re:filter](https://github.com/1andrevich/Re-filter-lists) and [itdoginfo](https://github.com/itdoginfo/allow-domains), IPs and subnets from [Antifilter](https://antifilter.download/) and rules for ChatGPT, Claude and Gemini. These are public lists. Availability varies by provider and server country. Named destinations match domains and blocked subnets. Individual IPs from Antifilter match literal addresses only, so other sites sharing an IP stay direct.

![Honey Clit smart routing with sample data](en-8.png)
</details>

<details>
<summary>Routing by application and address</summary>

Choose Only selected to use the VPN for listed apps and addresses. With Except selected, they connect directly. Enter one domain, IP, CIDR or EXE per line. Click an error line number to jump to it. Honey Clit saves valid rules automatically and restarts the active connection.

TUN requires administrator rights. In Only selected mode, Windows can use DNS on the physical adapter. For a local proxy, enter its address and port in an HTTP or SOCKS5 client. Direct mode ignores the list.

![TUN rule editor](en-2.png)
</details>

<details>
<summary>Amnezia VPN</summary>

Paste a client key or import a .vpn, .json or .conf file. AmneziaWG and WireGuard require one peer and a full IPv4 route. Compatible WARP configurations can be imported. New WARP device registration is unavailable.

![Amnezia VPN import](en-4.png)
</details>

<details>
<summary>Tor</summary>

![Tor tab](en-9.png)

1. Open **Tor**, read the warning and select the onion. Wait for “Tor is connected”. Honey Clit checks the connection using the [Tor Project service](https://check.torproject.org/).
2. Choose a browser under Applications. Close its regular windows and select Launch. Firefox, Zen, LibreWolf, Chrome, Edge, Brave, Chromium and Vivaldi are supported. The browser uses a temporary profile. Windows may ask for administrator permission to apply the filter.
3. Open regular sites and `.onion` addresses in that window. The browser passes hostnames to SOCKS5. If Tor disconnects, the filter blocks direct connections from that executable while the temporary profile remains open. Exiting Honey Clit closes that browser session.
4. Automatic selection tries your bridges first and then the built-in obfs4 and Snowflake transports, starting with the last one that worked. WebTunnel requires a bridge. Open Get bridges to request settings or a CAPTCHA from Tor Project. In My bridges, paste one bridge per line. [Other ways to get bridges](https://support.torproject.org/tor-browser/circumvention/getting-bridges/).

When Tor is off, the bridge request goes outside Tor. If the service is unreachable, connect using Snowflake and try again. Once connected, requests go through Tor. New bridges take effect the next time you connect.

For other applications, use the displayed local SOCKS5 address, enable remote DNS (`socks5h`) and turn off direct fallback in the application. Automatic filtering applies only to browsers launched from this tab. The proxy supports TCP. Tor leaves the system proxy and adapters unchanged. An active VPN may affect the route to Tor. For tracking protection, use [Tor Browser](https://www.torproject.org/download/).

</details>

<details>
<summary>Zapret</summary>

Zapret handles direct connections. Managing the Windows service requires administrator rights. When TUN starts, Honey Clit restarts its own Zapret service if it is running. It leaves stopped and third-party services alone.

![Service status and strategy](en-3.png)
</details>

<details>
<summary>Customization</summary>

Choose System, Light or Dark. For a black background in Dark mode, select **Window background → Solid**. Use the sliders to adjust card transparency, background intensity, corner radii and animation speed.

Click the multicolor circle under **Accent color**. Pick a hue and a point on the palette, or enter a hex or RGB value. The same picker sets the focus ring, background tint and chart lines. **Auto** restores the theme color.

**My styles** includes four presets. Click **Save style** and enter a name to save your own. You can keep up to 12 styles. Resetting appearance keeps saved styles, subscriptions and routing rules.

![Appearance and card preview](en-6.png)
</details>

<details>
<summary>Settings and updates</summary>

Enable connection recovery in Settings. After two consecutive HTTPS failures or three checks of 900 ms or more, Honey Clit refreshes visible subscriptions and looks for another server. If this fails, it disconnects the VPN and retries. Traffic may go directly during this step. Retries are limited. Click the version number in the sidebar for the changelog.

Automatic updates download the package for your edition, verify its signature and apply it on the next launch. Upgrade manually from 1.0. Keep the portable Data folder under the same Windows account.

![Connection and update settings](en-5.png)
</details>

Subscription URLs and configurations contain access credentials. Omit them from issue reports. Windows DPAPI ties the profile to your Windows account. Other programs under that account can read it. The client verifies update package signatures. The EXE files in this beta do not have Authenticode signatures.

## Source

[Desktop](App.cs) · [UI](UI) · [Pages](Views) · [Updater](Updates.cs) · [Native transport](NativeWarp) · [Installer](packaging) · [Tests](tests)

[Tor Expert Bundle](https://download.torproject.org/tor/) · [sing-box](https://github.com/SagerNet/sing-box) · [Flowseal](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0) · [WinDivert](https://github.com/basil00/WinDivert) · [Flags](https://flagpedia.net/download)
