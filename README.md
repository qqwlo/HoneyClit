![Honey Clit for Windows](cover.svg)

<div align="center">

**[Setup · x64](https://github.com/qqwlo/HoneyClit/releases/download/v1.01-beta/Honey-Clit-1.01-beta-Setup-x64.exe)　·　[Portable · x64](https://github.com/qqwlo/HoneyClit/releases/download/v1.01-beta/Honey-Clit-1.01-beta-Portable-x64.zip)　·　[1.01 Beta](https://github.com/qqwlo/HoneyClit/releases/tag/v1.01-beta)**

[Русский](#русский)　·　[English](#english)　·　[Changelog](CHANGELOG.md)　·　[Build](BUILD.md)

</div>

| Русский | English |
| --- | --- |
| **Быстрая смена подключения** — серверы подписок и WARP доступны из трея. | **Switch from the tray** between subscription servers and WARP profiles. |
| **Контроль трафика** — направьте через прокси только нужные программы. | **Route selected apps** while the rest connect directly. |
| **Восстановление связи** — клиент может обновить подписку и выбрать другой сервер. | **Recover after a failure** by refreshing subscriptions and trying another server. |
| **Обновления с проверкой подписи** — настройки и подписки сохраняются. | **Signed updates** keep your settings and subscriptions in place. |

![Honey Clit · 1.01 beta · демонстрационные данные](ru-0.png)

## Русский

**Первый запуск** · Windows 10/11 x64 и .NET Framework 4.8. Установите Setup или распакуйте весь архив Portable в личную папку с правом записи. Готовых подписок нет.

1. Добавьте свою ссылку в «Подписках» или создайте профиль в Cloudflare WARP.
2. Для обычного браузера начните с системного режима. Для отдельных приложений выберите TUN.
3. Выберите сервер и нажмите «Подключиться». Откройте нужный сайт и проверьте график на главной.

**Переход с 1.0** · Один раз обновитесь вручную. Выйдите через трей и запустите Setup. Для Portable перенесите свою папку Data в новую распакованную версию под той же учётной записью Windows.

### Руководство по разделам

Раскройте любой пункт, чтобы увидеть экран с демонстрационными данными.

<details>
<summary><b>Главная и трей · управление соединением</b></summary>

Нажмите кнопку питания для подключения. Зелёное кольцо показывает нормальное соединение, оранжевое предупреждает о задержке, красное — о потере связи. В меню графика выберите период и скорость или накопленный объём. Солнце и луна переключают оформление. Правый клик по значку в трее открывает серверы, WARP, режим и профиль. Для полного закрытия выберите «Выйти».

![Главная и трей · управление соединением](ru-0.png)

</details>

<details>
<summary><b>Подписки · импорт, лимиты и обновление списка</b></summary>

Нажмите «Добавить подписку» и вставьте HTTPS-ссылку провайдера. Укажите интервал обновления или обновите список вручную. Скрытая подписка остаётся в профиле, но её серверы исключаются из списка и автовыбора, если нет другого видимого источника. Лимит и остаток появляются, когда их сообщает провайдер.

![Подписки · импорт, лимиты и обновление списка](ru-7.png)

</details>

<details>
<summary><b>Серверы · пинг, избранное и автовыбор</b></summary>

Найдите страну или название, проверьте пинг и выберите узел вручную. Через меню строки добавьте его в избранное. Для автоматического выбора укажите приоритет стабильности, скорости или избранного. Включите исключение LTE, чтобы такие серверы остались доступны только вручную.

![Серверы · пинг, избранное и автовыбор](ru-1.png)

</details>

<details>
<summary><b>Маршрутизация · какой режим выбрать</b></summary>

**Локальный** — для программ с собственными настройками прокси. Укажите в них 127.0.0.1 и порт из настроек. **Системный** подходит программам, которые читают настройки прокси Windows. **TUN** нужен для правил по процессам и может потребовать прав администратора. **Прямой** отключает проксирование.

Пример для браузера — выберите TUN → «Только выбранные» → «Процессы», добавьте браузер и нажмите «Применить». Для обратного правила выберите «Кроме выбранных». В список также можно добавить домены, IP-адреса и подсети.

![Маршрутизация · какой режим выбрать](ru-2.png)

</details>

<details>
<summary><b>Cloudflare WARP · создание и импорт</b></summary>

Выберите вариант AmneziaWG, настройте IPv6 и нажмите «Создать профиль». Перед регистрацией ознакомьтесь с условиями Cloudflare. Альтернатива — импорт собственного файла .conf. Профиль выбирается вручную и заменяет активное подключение к серверу подписки. Доступность зависит от сети.

![Cloudflare WARP · создание и импорт](ru-4.png)

</details>

<details>
<summary><b>Zapret · отдельная служба Windows</b></summary>

Проверьте состояние модуля и результаты предварительных проверок. Выберите стратегию и примените её, только если нужна служба. Управление службой запрашивает права администратора. Перед удалением клиента удалите установленную им службу из этого раздела.

![Zapret · отдельная служба Windows](ru-3.png)

</details>

<details>
<summary><b>Настройки · восстановление и обновления</b></summary>

Выберите язык, тему, цвет, анимации, поведение при закрытии и горячую клавишу. Для сбоев можно включить повторное подключение и обновление подписок со сменой сервера. Порт, таймаут, число параллельных проверок, интервал проверки связи и MTU находятся ниже.

Автообновление программы проверяет GitHub через 15 секунд после запуска и затем каждые 6 часов. Для ручной проверки нажмите «Проверить обновления». После загрузки выйдите через трей и запустите клиент заново. Обновление не прерывает активный сеанс самостоятельно.

![Настройки · восстановление и обновления](ru-5.png)

</details>

**Приватность** · Не публикуйте ссылки подписок, конфигурации WARP или папку Data. Профиль защищён Windows DPAPI для текущего пользователя. Программы, работающие под той же учётной записью, могут прочитать его. Подпись пакетов обновления не заменяет цифровую подпись Windows. Файлы EXE этой беты не подписаны Authenticode.

## English

**First run** · Windows 10/11 x64 and .NET Framework 4.8. Run Setup or extract the entire Portable archive to a writable personal folder. No subscriptions are bundled.

1. Add your provider URL under Subscriptions or create a Cloudflare WARP profile.
2. Start with System for browsers that use Windows proxy settings. Choose TUN for individual apps.
3. Select a server and click Connect. Open a site and check the activity graph on Home.

**Moving from 1.0** · Upgrade manually once. Exit from the tray and run Setup. For Portable, transfer your own Data folder to the newly extracted edition under the same Windows account.

![Honey Clit · 1.01 beta · demo data](en-0.png)

### Feature guide

Expand a section for instructions and a screenshot with sample data.

<details>
<summary><b>Home and tray · connection controls</b></summary>

Press the power button to connect. Green indicates a healthy connection, orange indicates high latency and red indicates lost connectivity. Choose a time range and switch between speed and cumulative traffic in the chart menu. Use the sun or moon to switch themes. Right-click the tray icon for servers, WARP, mode and profile. Choose Exit to quit completely.

![Home and tray · connection controls](en-0.png)

</details>

<details>
<summary><b>Subscriptions · import, quota and refresh</b></summary>

Choose Add subscription and paste your provider’s HTTPS URL. Set a refresh interval or refresh manually. Hiding a subscription keeps it saved but excludes its servers from the list and automatic selection unless another visible source provides them. Quota and remaining data depend on provider metadata.

![Subscriptions · import, quota and refresh](en-7.png)

</details>

<details>
<summary><b>Servers · latency, favorites and automatic selection</b></summary>

Search by country or name, run a latency test and click a server. Use the row menu to add favorites. Automatic selection can favor stability, speed or favorites. Exclude LTE to keep those servers available only for manual selection.

![Servers · latency, favorites and automatic selection](en-1.png)

</details>

<details>
<summary><b>Routing · choosing a mode</b></summary>

**Local** works with apps configured to use 127.0.0.1 and the port shown in Settings. **System** works with apps that follow the Windows proxy setting. **TUN** supports per-process rules and may require administrator privileges. **Direct** turns off proxy routing.

For example, select TUN → Only selected → Processes, add your browser and choose Apply. Use Except selected to reverse the rule. You can also add domains, IP addresses and CIDR ranges.

![Routing · choosing a mode](en-2.png)

</details>

<details>
<summary><b>Cloudflare WARP · create or import</b></summary>

Select an AmneziaWG variant, choose whether to enable IPv6 and click Create profile. Review Cloudflare’s terms before registration. You can also import your own .conf file. Select WARP manually to replace the active subscription connection. Availability depends on your network.

![Cloudflare WARP · create or import](en-4.png)

</details>

<details>
<summary><b>Zapret · optional Windows service</b></summary>

Review the module status and preflight checks. Choose a strategy and apply it only if you need the service. Managing it requires administrator privileges. Remove the service from this page before uninstalling the client if you installed it.

![Zapret · optional Windows service](en-3.png)

</details>

<details>
<summary><b>Settings · recovery and updates</b></summary>

Choose language, theme, accent, animations, close behavior and a hotkey. Enable reconnect or refresh subscriptions and switch servers on failure. Scroll down for the local port, timeout, parallel checks, health interval and MTU.

Automatic updates check GitHub 15 seconds after startup and every six hours thereafter. Click Check for updates for a manual check. After download, exit via the tray and reopen the client. An update does not interrupt an active connection on its own.

![Settings · recovery and updates](en-5.png)

</details>

**Privacy** · Never share subscription URLs, WARP configurations or the Data folder. Windows DPAPI protects the profile for your current Windows account. Other software running as that user may read it. Update signatures are separate from Windows code signing. The beta executables are not Authenticode-signed.

## Source

[Desktop](App.cs) · [Interface](UI) · [Pages](Views) · [Updates](Updates.cs) · [HoneyWarp](NativeWarp) · [Setup](packaging) · [Tests](tests)

[sing-box](https://github.com/SagerNet/sing-box/tree/b6687472371b340a3eb800beeba34d899c5df659) · [Flowseal](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0) · [WinDivert](https://github.com/basil00/WinDivert) · [Flagpedia](https://flagpedia.net/download) · [Cloudflare terms](https://www.cloudflare.com/application/terms/)
