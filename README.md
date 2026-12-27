![Honey Clit for Windows x64](cover.svg)

[Русский](#русский) · [English](#english) · [1.18 beta](https://github.com/qqwlo/HoneyClit/releases/tag/v1.18-beta) · [Changelog](CHANGELOG.md) · [Build](BUILD.md)

[Windows x64 · Setup](https://github.com/qqwlo/HoneyClit/releases/download/v1.18-beta/Honey-Clit-1.18-beta-Setup-x64.exe)　 [Windows x64 · Portable](https://github.com/qqwlo/HoneyClit/releases/download/v1.18-beta/Honey-Clit-1.18-beta-Portable-x64.zip)

## Русский

Honey Clit управляет прокси и VPN-подключениями в Windows. Можно направить через сервер только браузер, исключить игру из туннеля или включить системный прокси. В трее можно сменить сервер и режим подключения.

![Главная страница Honey Clit 1.18, демонстрационные данные](ru-0.png)

### Первое подключение

Нужны Windows 10 или 11 x64, .NET Framework 4.8 и своя подписка или конфигурация. Запустите Setup или распакуйте весь архив Portable в папку с правом записи.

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

![Подписки](ru-7.png)
</details>

<details>
<summary>Маршрутизация по приложениям и адресам</summary>

Выберите «Только выбранные», чтобы направить через VPN приложения и адреса из списка. В режиме «Кроме выбранных» они выходят напрямую. Введите по одному домену, IP, CIDR или EXE в строке. Номер ошибки переводит курсор на нужную строку. Клиент сохраняет корректный список автоматически и перезапускает активное подключение.

Для запуска TUN нужны права администратора. В режиме «Только выбранные» Windows может использовать DNS физического адаптера. Для локального прокси укажите его адрес и порт в приложении с поддержкой HTTP или SOCKS5. Прямой режим игнорирует список.

![Редактор правил TUN](ru-2.png)
</details>

<details>
<summary>Amnezia VPN</summary>

Вставьте клиентский ключ или импортируйте файл .vpn, .json или .conf. Для AmneziaWG и WireGuard нужен один узел с полным маршрутом IPv4. Можно импортировать совместимую конфигурацию WARP. Регистрация новых устройств WARP недоступна.

![Импорт Amnezia VPN](ru-4.png)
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

![Honey Clit 1.18 home screen with sample data](en-0.png)

### First connection

Use Windows 10 or 11 x64 with .NET Framework 4.8. Bring your own subscription or configuration. Run Setup or extract the entire Portable archive to a writable folder.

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

![Subscriptions](en-7.png)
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

[sing-box](https://github.com/SagerNet/sing-box) · [Flowseal](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0) · [WinDivert](https://github.com/basil00/WinDivert) · [Flags](https://flagpedia.net/download)
