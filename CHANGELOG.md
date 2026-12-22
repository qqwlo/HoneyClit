# 1.01 (beta)

## Русский

- Появились автообновления через GitHub и ручная проверка в настройках. Отдельные пакеты для установленного клиента и Portable сохраняют выбранную версию и данные профиля.
- Клиент проверяет подпись до сохранения обновления и повторно перед заменой файлов. При ошибке замены пытается вернуть предыдущие файлы.
- Если GitHub ограничивает запросы к API, бета-клиент проверяет ленту релизов этого же репозитория.
- Номер версии отображается внизу боковой панели и в настройках. В узком окне подпись занимает две строки.
- Опубликованы исходники клиента, интерфейса и установщика. В руководстве — тёмные скриншоты на двух языках.

С версии 1.0 (тег v0.3.1-beta.1) нужен один ручной переход. Завершите работу через трей, установите Setup поверх прежней версии или перенесите свою папку Data в новую распакованную Portable.

## English

- Automatic GitHub updates and manual checks in Settings. Separate installed and portable packages retain your edition and profile.
- The client checks the signature before staging an update and again before replacing files. It attempts to restore previous files if replacement fails.
- The beta client falls back to the repository release feed when GitHub rate-limits the API.
- The sidebar and Settings now show the version. The compact sidebar wraps it onto two lines.
- Desktop, UI and installer sources are available alongside a bilingual guide with dark screenshots.

Upgrading from 1.0 (tag v0.3.1-beta.1) requires one manual install. Exit from the tray, then run Setup over your installation or transfer your own Data folder to the newly extracted Portable edition.
