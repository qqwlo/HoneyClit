![Honey Clit for Windows x64](cover.svg)

[Русский](#русский) · [English](#english) · [1.13 beta](https://github.com/qqwlo/HoneyClit/releases/tag/v1.13-beta) · [Changelog](CHANGELOG.md) · [Build](BUILD.md)

[Windows x64 · Setup](https://github.com/qqwlo/HoneyClit/releases/download/v1.13-beta/Honey-Clit-1.13-beta-Setup-x64.exe)　 [Windows x64 · Portable](https://github.com/qqwlo/HoneyClit/releases/download/v1.13-beta/Honey-Clit-1.13-beta-Portable-x64.zip)

## Русский

Honey Clit управляет прокси и VPN-подключениями в Windows. Можно направить через сервер только браузер, исключить игру из туннеля или включить системный прокси. В трее можно сменить сервер и режим подключения.

![Главная страница Honey Clit 1.13, демонстрационные данные](ru-0.png)

### Первое подключение

Нужны Windows 10 или 11 x64, .NET Framework 4.8 и своя подписка или конфигурация. Запустите Setup или распакуйте весь архив Portable в папку с правом записи.

1. В «Подписках» нажмите «Добавить подписку» и вставьте ссылку провайдера. Для ключа `vpn://` откройте «Amnezia VPN».
2. На странице «Маршрутизация» выберите системный режим для программ, которые используют прокси Windows, или TUN для правил по приложениям. Нажмите «Применить».
3. В «Серверах» выберите узел или включите автовыбор. На главной нажмите кнопку питания.

### Экраны и настройки

На снимках показаны демонстрационные серверы. Разверните раздел, чтобы увидеть его настройки.

<details>
<summary>Серверы и проверка связи</summary>

Найдите страну или сервер. При ручном выборе автовыбор отключается. Чтобы оставить LTE-серверы для ручного подключения, включите «Исключать LTE из автовыбора». Если первый кандидат не проходит проверку HTTPS, клиент проверяет до трёх запасных.

![Список серверов и задержка](ru-1.png)
</details>

<details>
<summary>Подписки и лимит трафика</summary>

Выберите интервал обновления или обновите список вручную. Скрытая подписка хранится в профиле. Её серверы исчезают из списка и автовыбора, если нет другого видимого источника. Лимит отображается, когда его передаёт провайдер.

![Подписки](ru-7.png)
</details>

<details>
<summary>Маршрутизация по приложениям и адресам</summary>

В режиме TUN выберите «Только выбранные» и добавьте EXE из файла или списка процессов. Для обратного правила выберите «Кроме выбранных». Введите по одному домену, IP, CIDR или EXE в строке. Номер ошибки переводит курсор на нужную строку. Нажмите «Применить», чтобы сохранить режим и список вместе. Изменение активных правил перезапускает подключение.

Для TUN могут понадобиться права администратора. В локальном режиме укажите адрес и порт из карточки режима в приложении с поддержкой HTTP или SOCKS5. Прямой режим игнорирует список. При обрыве клиент не блокирует весь прямой трафик.

![Редактор правил TUN](ru-2.png)
</details>

<details>
<summary>Amnezia VPN</summary>

Вставьте клиентский ключ или импортируйте файл .vpn, .json или .conf. Для AmneziaWG и WireGuard нужен один узел с полным маршрутом IPv4. Можно импортировать совместимую конфигурацию WARP. Регистрация новых устройств WARP недоступна.

![Импорт Amnezia VPN](ru-4.png)
</details>

<details>
<summary>Zapret</summary>

Модуль работает с прямыми подключениями. Для управления службой Windows нужны права администратора. Выберите стратегию и нажмите «Применить и перезапустить». Если служба не запускается, проверьте состояние компонентов в правой части окна.

![Состояние службы и выбор стратегии](ru-3.png)
</details>

<details>
<summary>Кастомизация</summary>

Выберите светлую тему, AMOLED или тему Windows. Настройте цвет акцента, анимации, подписи меню и фон карточки сервера. Сброс оформления сохраняет подписки и правила.

![Цвета и вид карточки сервера](ru-6.png)
</details>

<details>
<summary>Настройки и обновление</summary>

Здесь можно выбрать язык, назначить горячую клавишу и включить восстановление связи. При подтверждённом сбое клиент обновляет видимые подписки и проверяет другие серверы. Номер версии внизу меню открывает историю изменений.

Автообновление загружает пакет для установленной или portable-версии, проверяет подпись и применяет изменения при следующем запуске. Для перехода с 1.0 обновитесь вручную. Сохраняйте папку Data portable-версии под той же учётной записью Windows.

![Настройки подключения и обновления](ru-5.png)
</details>

Ссылки на подписки и конфигурации содержат данные доступа. Не прикладывайте их к сообщениям об ошибках. Windows DPAPI привязывает профиль к учётной записи пользователя. Программы под этой же учётной записью могут читать профиль. Подпись пакета обновления проверяет сам клиент. Файлы EXE этой беты не подписаны Authenticode.

## English

Honey Clit manages proxy and VPN connections on Windows. You can route a browser through a server, exclude a game from the tunnel or use the Windows system proxy. The tray menu lets you switch servers and connection modes.

![Honey Clit 1.13 home screen with sample data](en-0.png)

### First connection

Use Windows 10 or 11 x64 with .NET Framework 4.8. Bring your own subscription or configuration. Run Setup or extract the entire Portable archive to a writable folder.

1. Open Subscriptions, click Add subscription and paste your provider’s URL. For a `vpn://` key, open Amnezia VPN.
2. Open Routing. Select System for apps that follow the Windows proxy settings or TUN for per-app rules. Click Apply.
3. Choose a server or enable automatic selection. Click the power button on Home.

### Screens and settings

Expand a section to see the controls with sample data.

<details>
<summary>Servers and latency</summary>

Search by country or server name. Manual selection turns off automatic selection. Exclude LTE servers to keep them available for manual use only. If the first candidate fails the HTTPS check, the client checks up to three fallback servers.

![Servers and latency](en-1.png)
</details>

<details>
<summary>Subscriptions and data usage</summary>

Choose a refresh interval or update manually. Hidden subscriptions stay in your profile. Their servers disappear from the list and automatic selection unless another visible source supplies them. The data limit appears when the provider supplies it.

![Subscriptions](en-7.png)
</details>

<details>
<summary>Routing by application and address</summary>

In TUN mode choose Only selected, then add an EXE from disk or the running process list. Choose Except selected to reverse the rule. Enter one domain, IP, CIDR or EXE per line. Click an error line number to jump to it. Apply saves the mode and rules together. Changing active rules restarts the connection.

TUN may require administrator rights. In Local mode, enter the displayed address and port in an HTTP or SOCKS5 client. Direct mode ignores the list. The client does not block all direct traffic after a disconnection.

![TUN rule editor](en-2.png)
</details>

<details>
<summary>Amnezia VPN</summary>

Paste a client key or import a .vpn, .json or .conf file. AmneziaWG and WireGuard require one peer and a full IPv4 route. Compatible WARP configurations can be imported. New WARP device registration is unavailable.

![Amnezia VPN import](en-4.png)
</details>

<details>
<summary>Zapret</summary>

Zapret handles direct connections. Managing the Windows service requires administrator rights. Choose a strategy and apply it to restart the service. Check the component status on the right if startup fails.

![Service status and strategy](en-3.png)
</details>

<details>
<summary>Customization</summary>

Choose Light, AMOLED or the Windows theme. Set the accent color, animations, sidebar labels and server card background. Resetting appearance keeps subscriptions and routing rules.

![Appearance and card preview](en-6.png)
</details>

<details>
<summary>Settings and updates</summary>

Select the language, set a keyboard shortcut or enable connection recovery. After a confirmed failure, the client refreshes visible subscriptions and tests other servers. Click the version number in the sidebar for the changelog.

Automatic updates download the package for your edition, verify its signature and apply it on the next launch. Upgrade manually from 1.0. Keep the portable Data folder under the same Windows account.

![Connection and update settings](en-5.png)
</details>

Subscription URLs and configurations contain access credentials. Omit them from issue reports. Windows DPAPI ties the profile to your Windows account. Other programs under that account can read it. The client verifies update package signatures. The EXE files in this beta do not have Authenticode signatures.

## Source

[Desktop](App.cs) · [UI](UI) · [Pages](Views) · [Updater](Updates.cs) · [Native transport](NativeWarp) · [Installer](packaging) · [Tests](tests)

[sing-box](https://github.com/SagerNet/sing-box) · [Flowseal](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0) · [WinDivert](https://github.com/basil00/WinDivert) · [Flags](https://flagpedia.net/download)
