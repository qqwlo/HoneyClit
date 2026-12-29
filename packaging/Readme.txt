Honey Clit   /   1.23 (beta)   /   Windows x64
Windows 10 или 11, .NET Framework 4.8. Добавьте подписку, ссылку на сервер или клиентскую конфигурацию AmneziaWG или WireGuard.

Tor
По умолчанию Tor работает без подписки. Выберите режим на вкладке Tor.
Браузер. Нажмите «Выбрать», укажите браузер и нажмите «Запустить». После проверки Tor откроется отдельное окно.
Прокси Windows. Нажмите на луковицу. Программы, которые игнорируют системный прокси, могут подключаться напрямую.
Весь ПК · TUN. Нужны права администратора и свободный туннель. Нажмите на луковицу. TCP и DNS идут через Tor, остальной UDP блокируется.
Для WebTunnel запросите мосты у Tor Project или вставьте их вручную. При необходимости укажите Россию для подбора мостов.
Включите «Подключаться к Tor через VPN», чтобы использовать выбранный сервер до отключения Tor.
При обрыве Tor запущенный здесь браузер остаётся без доступа к сети. Чтобы снять системные настройки, нажмите «Восстановить сеть».
Выход из Honey Clit закрывает временные окна браузеров. Для защиты от отслеживания используйте Tor Browser.

Tor works without a subscription by default. Choose a mode on the Tor tab.
Browser. Choose a browser and select Launch. A separate window opens after Tor verification.
Windows proxy. Select the onion. Programs that ignore Windows proxy settings can connect directly.
Entire PC · TUN. Run as administrator with no other tunnel active. Select the onion. Tor handles TCP and DNS. Other UDP traffic is blocked.
For WebTunnel, request bridges from Tor Project or paste them manually. Select Russia as the region if appropriate.
Enable Connect to Tor through VPN to use the selected VPN server until you disconnect Tor.
If Tor disconnects, browsers launched here lose network access. Select Restore network to release system settings.
Exiting Honey Clit closes temporary browser windows. Use Tor Browser for tracking protection.

Обновления
Клиент проверяет GitHub через 15 секунд после запуска и каждые 6 часов.
Подписанное обновление применяется при следующем запуске после выхода через трей.
В настройках можно отключить автоматическую проверку или проверить обновления вручную.
Для первой установки используйте Setup или Portable. Файл Client предназначен для обновления.

Setup
Установка для текущего пользователя. Запуск через меню «Пуск».
Перед обновлением выйдите из приложения через трей. Запустите новый Setup.
Настройки хранятся в %LOCALAPPDATA%\HoneyClit и сохраняются при удалении.
Для удаления используйте «Установленные приложения» в Windows.

Portable
Распакуйте архив целиком в новую личную папку с правом записи.
Запустите Honey Clit.exe. Профиль хранится в Data рядом с программой.
Архив не регистрирует автозагрузку. Для обновления закройте приложение,
распакуйте новую версию в новую папку и перенесите в неё только свою Data.
Не передавайте Data другим людям. На другом ПК создайте профиль заново.

Обе версии
Одновременно запускается один экземпляр. Для смены версии выйдите через трей.
Подписки и ключи в профиле защищены Windows DPAPI для текущего пользователя.
Приложения, работающие под вашей учётной записью, могут прочитать эти данные.
Не устанавливайте программу в общую папку. Не публикуйте папку после запуска.
Системный прокси меняет параметры Windows. TUN и установка службы Zapret
могут потребовать прав администратора. Перед удалением отключите соединение
и удалите установленную через приложение службу Zapret в её разделе.
Portable также может менять параметры сети при использовании этих режимов.

Компоненты и лицензии
Tor Expert Bundle 16.0.4 (tor.exe, lyrebird.exe, pt_config.json)
https://dist.torproject.org/torbrowser/16.0.4/
Лицензии / Licenses: Tor\16.0.4\licenses в папке профиля / in the profile directory.
https://gitlab.torproject.org/tpo/core/tor
https://gitlab.torproject.org/tpo/anti-censorship/pluggable-transports/lyrebird
sing-box 1.14.10 — LICENSE, GPL-3.0.txt
https://github.com/SagerNet/sing-box/tree/b6687472371b340a3eb800beeba34d899c5df659
HoneyWarp — LICENSE-Warp.txt, GPL-3.0.txt. Исходники в NativeWarp-Source.zip рядом с релизом.
Flowseal 2.0.0 — LICENSE-Flowseal.txt
https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0
WinDivert — https://github.com/basil00/WinDivert
Флаги — https://flagpedia.net/download
Условия WARP — https://www.cloudflare.com/application/terms/
