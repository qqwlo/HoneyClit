Honey Clit   /   1.22 (beta)   /   Windows x64
Windows 10 или 11, .NET Framework 4.8. Добавьте подписку, ссылку на сервер или клиентскую конфигурацию AmneziaWG или WireGuard.

Tor
Для Tor подписка не нужна. Откройте вкладку Tor, прочитайте предупреждение и нажмите на луковицу.
Дождитесь проверки подключения и запустите поддерживаемый браузер из этой вкладки.
Для WebTunnel сначала добавьте мост. Можно вставить строки вручную или запросить их у Tor Project.
При обрыве связи фильтр Windows блокирует прямой выход для EXE запущенного браузера.
Для остальных программ настройте SOCKS5 с удалённым DNS и запретом прямого подключения в самой программе.
Выход из Honey Clit закрывает временные сеансы браузеров. Для защиты от отслеживания используйте Tor Browser.

Tor works without a subscription. Open Tor, read the warning, select the onion and wait for verification.
Launch a supported browser from that tab. WebTunnel requires a bridge. Paste it or request one from Tor Project.
The Windows filter blocks direct connections from that browser executable if Tor disconnects.
Other apps require SOCKS5 with remote DNS and direct fallback disabled in their own settings.
Exiting Honey Clit closes temporary browser sessions. For tracking protection, use Tor Browser.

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
