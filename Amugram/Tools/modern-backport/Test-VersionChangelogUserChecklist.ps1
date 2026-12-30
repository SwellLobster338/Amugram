param()
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..\Amugram')
$source = [IO.File]::ReadAllText((Join-Path $root 'Services\SettingsService.cs'))
foreach ($text in @(
    'public static string CurrentChangelog', 'var version = GetAppVersion();',
    'version.Major}.{version.Minor}.{version.Build}.{version.Revision}',
    'Изменения в этой сборке:', 'Changes in this build:',
    'Версия {versionText}', 'Version {versionText}',
    'Для Mini Apps добавлен ограниченный замер крупных отображённых областей памяти',
    'Added a bounded snapshot of large mapped Mini App memory regions',
    'Исправлена передача однократного замера памяти Mini Apps',
    'Fixed delivery of the one-time Mini App memory snapshot',
    'восстановлен стандартный размер сетевых буферов Mini Apps',
    'Restored the standard Mini App network buffer size',
    'Mini Apps отображают веб-страницы и поддерживают выбор Windows;', 'Mini Apps render web pages and support Windows selection;',
    'Добавлен резервный способ открытия WebM при ошибке.', 'Added a fallback when opening WebM fails.',
    'Черновики историй передаются на отдельную проверку, публикация требует действия пользователя.', 'Story drafts open for explicit review; publishing still requires user action.',
    'Улучшен предпросмотр форматированного текста.', 'Improved formatted text preview.',
    'Исправлено освобождение таймера при смене прокси.', 'Fixed proxy timer cleanup.',
    'Добавлена волна на кнопку включения звука в каналах.', 'Added the Amugram wave to the channel unmute button.',
    'Расширена диагностика регистрации уведомлений WNS.', 'Expanded WNS notification registration diagnostics.',
    'Оптимизировано повторное использование снимка воспроизведения встроенных эмодзи.',
    'Reused the cached inline emoji playback snapshot.',
    'Подготовленный текст можно просмотреть и отправить после подтверждения получателя.',
    'Prepared text can be previewed and shared after recipient confirmation.',
    'Добавлен просмотр подготовленных фото, видео и GIF перед отправкой.',
    'Added previews for prepared photos, videos and GIFs before sending.',
    'Ускорен переход к последним сообщениям по кнопке вниз.',
    'Faster navigation to the latest messages with the down button.',
    'Вступление «Что умеет этот бот» теперь отображается компактным текстом без большой карточки фото.',
    'Bot introductions now use compact text without a large photo card.',
    'Добавлена диагностика маски видеосообщений.',
    'Added video-message mask diagnostics.',
    'Счета Stars в Mini Apps требуют подтверждения. Для обычных счетов без доступного оформления возвращается ошибка.',
    'Mini App Stars invoices require confirmation. Unavailable regular checkout returns a failure response.',
    'Исправлена передача ориентации устройства в Mini Apps',
    'Corrected device orientation delivery to Mini Apps',
    '@SwellLobster338', 'https://swlbst.ru'
)) {
    if (!$source.Contains($text)) { throw "Missing release note content: $text" }
}
'PASS: bilingual dynamic-version release note covers current batch.'
