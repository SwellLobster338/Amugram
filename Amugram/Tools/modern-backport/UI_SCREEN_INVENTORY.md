# Amugram UI inventory — первичная карта редизайна

## Текущая проверенная сборка — `.6195.19`

- `.6195.19` dark Notifications confirms disabled `Звук / По умолчанию` text is more legible while the control remains inactive (`device-6195.19-dark-notifications.png`). This is the first physical proof of the BadgeButton disabled contrast adjustment. Startup reaches Main/Conn:Ready; signature and strict block map pass.
- `.6195.19` dark Appearance overflow and its new-theme confirmation dialog are readable; Cancel returned to Appearance without creating a theme or changing the selected palette. Captures `device-6195.19-dark-appearance-overflow.png` and `device-6195.19-dark-theme-confirmation-dialog.png`.
- `.6195.19` Settings → Energy Saving opens without the old `.6190.19` crash and remains stable through a 2-second check; visible labels and explanatory text are readable in dark mode. No switch was changed (`device-6195.19-dark-energy-saving.png`).
- During delayed `.19` navigation, a tap intended for Settings opened Mash briefly. The unread count changed from 26 to 24 between startup and later Chats-root captures; no message was sent. The group `Показывать текст` notification toggle was restored to its previous off position. Further checks must avoid chat rows.

- `.6195.13` is installed in-place on Lumia 640 with LocalState preserved; startup reaches Main/Conn:Ready and signature/block-map checks pass.
- Dark theme `.6195.17` follow-up: Chat Settings theme preview, Settings hub, Contacts empty state and Calls empty state are readable at 450×800; captures `device-current-goal-check.png`, `device-6195.17-dark-settings-hub-review.png`, `device-6195.17-dark-contacts-review.png`, `device-6195.17-dark-calls-review.png`. Own-profile screen was inspected; its temporary capture briefly contained the account phone number, then was overwritten with a visually verified Calls capture after deletion was blocked by command policy. No chats opened. Broader popup/media and accessibility-scale review remains open.
- Settings → Advanced → Shortcuts list and edit dialog are physically verified at 450×800. Category/action labels and popup title/prompt/buttons are localized in Russian; key badges fit. Popup was dismissed with Back without changing shortcut settings (`device-6195.12-shortcuts.png`, `device-6195.12-shortcuts-lower.png`, `device-6195.13-shortcut-edit-popup.png`).
- Data & Storage shows usage values and localized loading state immediately, then auto-download/streaming sections at six seconds (`device-6195.12-data-storage-early.png`, `device-6195.12-data-storage-6s.png`). No settings changed.
- Account header one-emoji/identity alignment and Settings toggle separator removal are physically verified in `.6195.16`. `.6195.17` verifies light readable text in the dark Settings card on Lumia 640. The desktop XAML GUI Studio supports all Views files. Broad two-theme contrast review, larger system text, English locale, physical Masks tile layout and additional safe popup routes remain open. Runtime client performance remains active; startup-speed optimization stays out of scope.

- ARM32 Release `.6195.12` installed in-place on Lumia 640; LocalState was preserved. Startup reaches Main/Conn:Ready without new failure markers. Signature and strict block map PASS.
- Settings → Advanced → Shortcuts is physically verified at 450×800: Russian category and action labels render throughout the list, including the Folders section; key badges fit and scroll. Captures: `device-6195.12-shortcuts.png`, `device-6195.12-shortcuts-lower.png`.
- Data & Storage immediately shows the network/cache usage card plus localized loading status, then fills in auto-download/streaming settings by six seconds (`device-6195.12-data-storage-early.png`, `device-6195.12-data-storage-6s.png`). No settings changed.
- Masks tile now reflows full-width without archived sticker sets; source/focused test PASS. Physical Stickers tile layout review is still pending.
- Larger system text, English locale and additional safe popup routes remain open; runtime client performance remains active. Startup-speed optimization stays out of scope.

- ARM32 Release `.6195.10` installed in-place on Lumia 640; saved chats/archive remain present, startup reaches Main/Conn:Ready without new failure. Signature and strict block map PASS.
- Data & Storage now paints the usage card and a localized progress status in the early frame (~0.6 s); full preference content and lower scroll area render without blank gaps by the ~6 s capture (`device-6195.10-data-storage-early.png`, `device-6195.10-data-storage-6s.png`, `device-6195.10-data-storage-lower.png`). No settings changed.
- Appearance overflow menu opens and remains within the viewport (`device-6195.10-appearance-overflow-open.png`). ChatView private-message column fix is built but not physically opened because unread conversations were kept untouched.
- At 450×800, Profile → Files and Media with zero items use matching visible accent circles and the mobile canvas with no white panel. Captures: `device-6195.8-profile-files.png`, `device-6195.8-profile-media.png`.
- `.6195.8` read-only Settings lower hub, Advanced Settings and Call Settings fit the phone viewport; long input/output device names wrap. No settings changed (`device-6195.8-settings-lower.png`, `device-6195.8-advanced-settings.png`, `device-6195.8-call-settings.png`).
- Settings → Appearance → Stickers shows the Masks tile centered across the full second row when no archived sticker sets exist (`device-6195.2-stickers-settings.png`).
- InstantPage request errors and thrown failures now end loading and show a localized browser recovery action; source test and ARM compilation pass. Safe device route is not yet verified because the visible Telegram archive row has unread messages. Do not mark the recovery fully closed until a public non-sensitive fixture is available.
- Appearance theme preview now computes foreground contrast from each card's actual background. At 450×800 built-in dark, night and system labels render white; light card labels remain dark (`device-6193.2-appearance-contrast.png`). Source regression and loading lifecycle tests pass.
- Read-only Devices route показал вписывающийся список активных сессий и аккуратно выровненный TTL radio list; сохранено выбранное `1 год` (`device-6193.2-devices-ttl.png`). Предыдущая GUI batch `.6192.1` подписала Archive route локализованным `Архив чатов`; Back возвращает в Chats. Открытые проверки: ChatView, populated profile tabs, Settings/popups, enlarged system font, English locale and physical Archived Sticker retry.
- Дополнительный read-only проход `.6193.2`: Settings hub, Appearance first visit and Stickers/emoji route fits at 450×800; controls readable, no settings changed. Blank `InstantPage` preview with persistent header dots and `Ошибка в превью?` footer remained empty after 5 s; Back returned to Settings. Source inspection found the error-response branch never reset `IsLoading`. Source-only fix adds localized recovery text and browser action; requires next ARM build plus safe route verification. Captures: `device-current-gui-route-review.png`, `device-6193.2-chatview-route-5s.png`, `device-6193.2-settings-top-review.png`, `device-6193.2-appearance-first-visit.png`, `device-6193.2-stickers-settings-review.png`.
- `.6195.10` includes progressive Data & Storage rendering, Appearance menu hit-target sizing, incoming ChatView action-column fix, profile Stories/Files/Media empty-state accents, matching Shared Media panel backgrounds, earlier InstantPage recovery and centered full-row Masks tile. Further safe GUI inventory remains: other popups, enlarged system text, English locale; runtime performance is still open.
- Дальше пройти оставшиеся страницы по evidence, не повторять закрытые маршруты без новой причины; runtime performance клиента продолжать, startup-speed оптимизацию не возвращать.
## Последняя runtime проверка — `.6190.22` Energy Saving

- На `.22` страница открывается и прокручивается при 450×800 без вылета. Настройки low-battery, stickers/emoji, keyboard/chat autoplay, video/GIF и animation controls отображаются; bottom animation label/footer переведены на русский. Кадры: `E:\amugram\Logs\device-6190.22-energy-top.png`, `device-6190.22-energy-bottom.png`; build/trace/test результат записан в верхнем checkpoint `NEXT_ACTIONS.md`. Не переключались никакие параметры аккаунта.
- История исправления: `.19` падала с `UnhandledException 0x80004005`; `.20` target XAML compiler отверг `StackPanel.IsEnabled` и не ставилась; `.21` открыла страницу, но при живой проверке обнаружились английские подписи; `.22` проверена после локализации.

## Последняя целевая проверка — Storage Usage `.6190.22`, 20 декабря 2026

- `.18` replacement for the permanent device-capacity loader with localized `Недоступен` remains integrated and its focused test passes; the card’s observed device screenshots are from `.18`, not `.22`. Cache category bars appeared by about eight seconds; no cleanup action was pressed.
- `.22` physically closes the Energy Saving crash and verifies its Russian animation labels; continue other detail routes and the broader GUI inventory. The initial `.19` crash is historical evidence only.

## Последняя целевая проверка — Settings, auth/QR и профиль `.6190.16`, 20 декабря 2026

- На `.6190.16` при 450×800 дополнительно осмотрены Privacy, Notifications and Sounds, Settings hub, Advanced Settings, Call Settings/device picker, own Profile Stories и Data & Storage. На штатной русской локали явного свежего layout-дефекта не найдено; названия аудиоустройств переносятся, страницы прокручиваются, состояние настроек не менялось. Data & Storage populated уже в первом кадре ~1 s. Кадры описаны в верхней записи `NEXT_ACTIONS.md`.
- Add Account / QR проверены read-only: `Россия +7`, плюс слева, самолётик внутри круга, centered QR heading/code и инструкции. Auth не завершали; Back/relaunch восстановил сохранённые Chats. Системное `Соединение…` исчезло к ~8 секундам, форма уже была доступна.
- Notifications screen имеет device captures top/middle/bottom. Осталась проверка увеличенного системного текста и English locale; другие Settings routes и общий mobile GUI backlog остаются открытыми.

## Последняя целевая проверка — Profile Media / Archive Stories `.6190.15`, 20 декабря 2026

- Profile → Archive Stories и Media на `.6190.15` используют визуально согласованное centered empty state (круглая тематическая пиктограмма + локализованный текст). Media с подтверждённым нулевым total не показывает действие массовой загрузки. Кадры: `E:\amugram\Logs\device-6190.15-profile-archive.png`, `device-6190.15-profile-media.png`.
- Stories archive state ждёт завершённого, безошибочного empty pagination; новые и удалённые tiles корректно пересчитывают видимость. Source contract покрыт `Test-ProfileStoriesEmptyState.ps1`; код и профильные карточки присутствуют в установленном `.6190.15`.
- Read-only review on `.15`: Settings → Data & Storage rendered by the first ~1 s capture and remained populated after 6 s; the older blank observation did not reproduce. Settings → Wi-Fi usage and Privacy surfaces fit 450×800, Contacts empty state and Add Contact form are readable, and the form was left without submission. Captures are listed in `NEXT_ACTIONS.md`.
- First Settings → Chat Settings/Appearance entry showed only its header/wallpaper at ~2 s and full content at ~6 s; revisit rendered fully at ~2 s. Treat this as a first-visit UI delay to reproduce/profile, not a confirmed source bottleneck.

## Последняя целевая проверка — Profile Media `.6190.14`, 20 декабря 2026

- На установленном `.6190.14` zero-item Media tab использует тот же themed centered empty-state язык, что Files: круглая пиктограмма и локализованная подсказка; bulk-download скрыт при подтверждённом нуле. Кадр `E:\amugram\Logs\device-6190.14-profile-media.png`; startup `device-6190.14-PortStartup.txt`.
- В первой сборке `.6190.13` таб не получил total count из-за лишнего `ViewModel.Chat` сравнения; это выявлено на Lumia, исправлено в `.14`, теперь navigation-chat ID фильтрует старые ответы.
- Вкладка Profile → Archive Stories осмотрена отдельно; completed empty ранее выглядел только центрированным текстом и исправлен в `.15`.

## Последняя целевая проверка — Profile `.6190.12`, 20 декабря 2026

- На `.6190.12` profile identity оставлена без изменений; телефон и «Истории профиля» теперь имеют общие скруглённые поверхности. Вкладки Files и Links проверены в read-only режиме. Кадры: `E:\amugram\Logs\device-6190.12-my-profile.png`, `device-6190.12-profile-files.png`, `device-6190.12-profile-links.png`.
- Profile → Media при `0` элементов показывает пустую белую область и «Загрузить все медиа», в отличие от законченного empty state во вкладке Files. Этот экран требует исправления по достоверному состоянию коллекции. Кадр `E:\amugram\Logs\device-6190.12-profile-media.png`.

## Последняя целевая проверка — Settings, Sessions TTL и Proxies `.6190.11`, 20 декабря 2026

- Settings hub и Devices TTL осмотрены на Lumia 640 при 450×800 после установки `.6190.11`. В hub заголовок отделён от общего search/header; radio-варианты срока окружены тонкими разделителями, выбранный вариант остаётся видимым. Кадры: `E:\amugram\Logs\device-6190.11-settings.png` и `device-6190.11-devices-ttl.png`.
- Settings → Data & Storage → Proxy Settings открыты без изменения настроек. Список не обрезается, активное подключение видно; кадр `device-6190.11-proxies.png`. В Data & Storage был краткий период фонового паттерна перед отображением содержимого; учитывать как наблюдение, не доказанную регрессию.
- Settings profile открыт только для просмотра: `device-6190.11-my-profile.png`. Детальная проверка табов, пустых состояний и узких/длинных текстов остаётся следующим GUI проходом; private chats не открывались.

## Последняя целевая проверка — root empty states, 20 декабря 2026

- Установленный `.6190.10` ARM32 прошёл визуальную проверку пустых Contacts,
  Calls и Missed на Lumia 640 при 450×800. Contacts/Calls используют одинаковую
  акцентную круглую поверхность, centered people/phone glyph и переносимую
  локальную подпись. Missed показывает отдельный текст. После проверки открыт
  сохранённый Chats. Кадры и trace перечислены в верхней записи `NEXT_ACTIONS.md`.
- Запись ниже про `.369` остаётся историческим срезом от 15 декабря. Данная
  целевая проверка не обновляет статусы других страниц и не закрывает общий
  мобильный редизайн.

## Текущее состояние пакета — 15 декабря 2026

- Latest package `.369` ARM32 Release installed on Lumia 640 RM-1075; Chats and the
  restored account session open. Settings → Advanced → Call Settings was opened and
  the output-device popup now wraps long endpoint names within the 450×800 viewport.
  No audio device/volume changes or calls. `SettingsLanguagePage` loaded-state gate
  is built; its initial list and no-match `яяяя` state were verified, then the query
  cleared. The saved Russian language was verified after relaunch.
- Direct `.369` Settings → My Profile shows `Test user`, the account photo, and no
  “Open chat” row or Saved Messages identity. Screenshot:
  `C:\Users\Артём\Pictures\WpMirror\control_20261215_145043_448.png`.
- Global Search query `Тест` on `.369` shows local/global result rows without clipping
  at 450×800. Screenshot: `C:\Users\Артём\Pictures\WpMirror\control_20261215_145529_181.png`.
  The soft keyboard Search key opened the first visible `Test` result and Back
  returned to Chats without sending; screenshot
  `C:\Users\Артём\Pictures\WpMirror\control_20261215_150014_052.png`. Up/Down
  selection, result ordering and search completeness still need targeted checks.
- `.369` Contacts tab opens a usable empty state with Find Nearby/Create Contact
  actions. Add Contact form exposes required/optional names and country/phone on one
  scrollable phone-width surface; Back returned without submission. Captures:
  `C:\Users\Артём\Pictures\WpMirror\control_20261215_150139_981.png` and
  `C:\Users\Артём\Pictures\WpMirror\control_20261215_150204_698.png`.
  `Test-MainPageContactsMobileRedesign.ps1`, contact templates and UserCreate source
  tests pass; no contact or nearby request was issued.
- `.369` Calls tab at 450×800 switches between Calls and Missed and renders each
  empty state correctly. Restored Calls filter; no call placed. Call-history,
  filter-touch-target and VoIP lifecycle/mobile tests pass.
- `.369` Telegram service chat composer opened with and without the OS keyboard;
  48-DIP attachment/emoji/mic controls fit at 450×800. Emoji drawer opens from the
  composer, and Back closes it without adding text or sending. `Test-ChatComposerMobileRedesign.ps1`,
  EmojiDrawer/Picker/Overlay and MessageBubble tests pass; no attachment picker or
  user media was opened.
- Startup `.369`: first frame ~1.84 s; first content ~13.09 s; no new startup
  exception. Persistent `PortLastUnhandled` is still the pre-fix `.364` error.
- `.368` first verified the language search empty-state on-device. Its initial-load
  race guard is in `.369` and passed source checks; the loaded list and no-match
  query were rechecked on `.369`.
- `.368` Call Settings opened on Lumia without changing devices or levels. The
  output-device ComboBox dropdown clipped the long headset name; `.369` now wraps it
  within 450×800 and the visual pass succeeded. Before screenshot:
  `C:\Users\Артём\Pictures\WpMirror\control_20261215_143140_733.png`.

- Latest package `.367` ARM32 Release installed on Lumia 640 RM-1075. The self
  profile displays the account name and photo instead of Saved Messages identity,
  and hides Open Chat. The session popup opens without missing-resource failure.
  Native Pivot body swipes switch legacy Shared Media tabs `Media → Files → Links`,
  while the vertical profile scroll still collapses the header. Stories/Archive
  modern overlays still do not switch on body swipe; their header strip works.
  Web Sessions mobile rows and ProfileInitialization harness also pass focused tests.
  Startup `.367` reached first content in ~13.95 s without a new startup exception.

- Latest package `.365` ARM32 Release installed on Lumia 640 RM-1075. Settings →
  “My profile” now shows the account name and actual account photo, with no
  “Open chat” row. The profile uses a serializable bare chat ID, child tabs receive
  the expected ID, and cold-cache media counters no longer dereference null.
  Build 0 errors / 250 warnings; focused ProfilePage/Settings/SharedMedia tests and
  on-device profile inspection passed. Startup trace has no new errors; persistent
  `PortLastUnhandled` is the pre-fix `.364` `InvalidCastException`.
  Screenshot: `C:\Users\Артём\Pictures\WpMirror\control_20261215_133013_394.png`.
  Shared-media body-swipe remains an open interaction issue.

- Latest package `.358` ARM32 Release installed on Lumia 640 RM-1075. Settings →
  Saved Messages profile opens with restored session. On-device: profile header,
  empty Stories/Archive states, Music and Polls; horizontal tab strip scroll and
  Polls tap/select pass. The source change that calls `Header.ScrollIntoView` on
  programmatic selection compiles and its focused source tests pass, but two
  content-area swipes did not advance tabs; body-swipe/selection auto-reveal is
  therefore still unverified and is a concrete next fix. Startup trace: 13.24 s
  to first content, 0.53 s faster than `.357`, with no new unhandled exception.
  `PortLastUnhandled.txt` still stores the `.356` search crash; `.357` search
  filter itself passed its device regression.
- Latest package `.357` ARM32 Release installed on Lumia 640 RM-1075. Global
  search filter menu passed its first complete on-device flow after fixing the
  15063-incompatible `FlyoutShowOptions` call: All/Private chat filters,
  selection persistence and return to Chats; no crash. `PortStartup.txt` has no
  new unhandled exception, while persistent `PortLastUnhandled.txt` still shows
  the `.356` failure at 08:36Z. Settings hub, Notifications and Data & Storage
  were reopened without modifying account settings. `.357` trace: first frame
  1.59 s, first content 13.76 s, TDLib Ready at 11.05 s. The selected profile
  tab auto-scroll fix is source-only and pending `.358` ARM32/device verification.
- Latest package `.356` ARM32 Release is installed; Chats/session restoration pass.
  The profile Media tab opens. New SharedMediaPage shell has passed source/build/
  install, but the full-media page was deliberately not opened because the only
  immediately available route exposes private user media. 2FA recovery-email
  change now has production mock coverage, but its credential- and account-write-
  dependent flow has not been run on-device.
- Previous package `.355` ARM32 Release on Lumia 640 RM-1075. Chats,
  Contacts and Calls open; Contacts action header and Calls All/Missed control
  are source+device verified. Calls filter toggled to Missed without placing a
  call; app returned to Chats. Startup trace says 14.14 s to first content,
  TDLib Ready/Conn:Ready and no new unhandled exception. New screenshots and
  trace: `E:\amugram\Logs\device-355-*.png` and `device-355-PortStartup.txt`.
- Previous package checkpoint `.354`: ARM32 Release installed and launched on Lumia
  640 RM-1075. Settings hub, Appearance, profile, profile tab-strip horizontal
  scrolling, Chats and Calls empty state were visually inspected at 450×800.
  Appearance shows all five theme choices including System; profile tabs can be
  swiped horizontally through Polls. `.354` trace reports TDLib Ready/Conn:Ready,
  no new unhandled exception, ~106 MB after hydration and 13.52 s until first
  content. See `NEXT_ACTIONS.md` for push credential and measurement details.
- Contacts/Search source changes made during `.354` build were integrated in
  `.355`; Contacts and Calls are verified on-device. Search type filter has
  focused source/build evidence but its result screen has not yet been reached
  and visually checked on the phone.
- After `.355`, source fixed a dead 2-step-verification “Change recovery email”
  action using the verified password and existing code screen; production-method
  mocks verify cancel/invalid paths do not call TDLib. Shared Media page also has
  a new localized themed viewport shell. Both are pending the next package.

- Предыдущий checkpoint до `.354` — `.353` ARM32 Release (0 ошибок, 250 предупреждений),
  установлен поверх `.352` на реальную Lumia 640 RM-1075. Device inventory,
  launch и кадр 450×800 подтверждены. Последний свежий trace находится в
  `E:\amugram\Logs\device-353-PortStartup.txt`; проверены чаты, Settings hub,
  Profile header, светлая тема с возвратом в исходную системную тёмную тему и
  звонковый empty state. Реальный звонок не выполнялся.
- ProfilePage portrait header и Settings hub вошли в `.353` и открывались на
  телефоне. Изменения profile tabs/body и SettingsAppearance после `.353`
  остаются source-only до следующего общего ARM32 build/device прохода.
- Пользователь разрешил полный мобильный редизайн и замену старой GUI после
  сохранённого бэкапа. Последующие source-only обновления затрагивают навигацию,
  звонки, контакты, профиль историй, пагинацию общих групп и архива стикеров;
  compile/device evidence для них pending по текущему указанию отложить тесты.
- Profile report route теперь подключён к видимому действию с последовательностью
  TDLib `ReportChatResult`; изменяющая жалоба отправляется только после явного
  выбора пользователем. Весь текущий project backlog не считать проверенным
  на Lumia только на основании этих package/smoke checks.
- Широкий мобильный редизайн и замена старой GUI прямо разрешены пользователем;
  отдельный handoff Dot больше не является блокером. Переносить видимые runtime
  страницы и адаптировать их под Lumia 640, сохраняя функциональность и
  совместимость. До `.353` действуют отдельные build/device/visual статусы;
  все новые source changes после `.353` требуют общего build/device прохода.
- В кадре `.352` списка чатов дата/время и правые badges визуально помещаются
  в видимые строки; проверить прокрутку и длинные названия в отдельном проходе.
  При воспроизводимом обрезании менять только реальные list components.

Срез исходников и имеющихся evidence: 14 декабря 2026. Это карта экранов и
очередь для touch/visual аудита под Windows 10 Mobile 15063 / ARM32; это **не**
полный visual audit и не заявление о полном совпадении с Telegram. После `.335`
исходники нескольких поверхностей изменены для мобильного UX; их точный source-only
статус записан ниже и не означает compile/Lumia verification.

## Как читать статусы

- **S0 — только исходники:** класс/маршрут обнаружен в XAML/C#, внешний вид и
  взаимодействие для этого экрана на устройстве не подтверждены.
- **F — функция есть:** реализация имеет документированный host/static test и/или
  входит в собранный пакет. Это само по себе не подтверждает экранный flow на
  Lumia.
- **P — взаимодействие на телефоне:** документация фиксирует конкретное действие
  на RM-1075; область проверки указана рядом.
- **V — визуально просмотрен screenshot:** я просмотрел именно указанный снимок.
  Это подтверждает только изображённое состояние, не весь экран/flow.
- **D — дизайн реализован в исходниках:** mobile composition/tokens изменены и
  статически проверены; до общего build и Lumia screenshot остаются source-only.
- **R — редизайн ожидает аудита и реализации.** Все мобильные записи остаются R,
  кроме строк D; даже для проверенного старого UI полноценный проход редизайна не
  проводился.

Если у записи нет специальной пометки **F/P/V/D**, её статус **S0 + R**.
Наличие рабочей страницы, class или XAML не равняется успешному сценарию.

## Runtime-use cross-check — 14 декабря 2026

`Controls/Cells/UserCell.xaml` / `.xaml.cs` найден только как собственные
определения; текущие runtime templates не ссылаются на `UserCell`. Главная
контактная вкладка и поиск используют inline templates `UsersListView` и
`ContactsSearchListView` в `Views/MainPage.xaml`. Поэтому отдельная правка
`UserCell` не меняет видимый контактный список и не получает D/visual credit.
Фактические inline templates поставлены в работу отдельно. `ChatCell`, напротив,
создаётся в `ChatsPage` и используется основным списком/папками; его XAML
является действующим runtime-контролом. Эти выводы относятся к проверенным
source references и ещё не к установленной `.335` картинке.

## Historical snapshot: source-only mobile design pass after .335

Следующие изменения статически проверены по XML/resources/routes/API 15063 и
сохраняют отдельно отмеченные bindings/virtualization contracts. Поскольку после
`.335` централизованной сборки не было, везде **compiled = pending**. WpMirror
пока не выдаёт кадр; visual/device evidence также **pending**.

| Страница / группа | Текущая реализация в исходниках | Статус |
|---|---|---|
| Settings landing / root entry | `SettingsPage` остаётся ленивым mobile hub. Root pane tap проходит `RootPage.OnItemClick` → `MainPage.NavigationView_ItemClick`; этот вход теперь предварительно собирает folder pager при необходимости и подключает Settings view до выбора секции. `Pivot_SelectionChanged` по-прежнему отвечает за swipe/direct selection. Проверяемый путь на Lumia: список чатов → верхняя левая кнопка меню → Settings; на hub нажать Appearance и Back (возврат на hub), затем Back (возврат в Chats). | D + `Test-SettingsEntryRoute.ps1` PASS; source-only, build/Lumia verification pending; account actions не выполнялись. |
| Phone change: `SettingsPhoneIntroPage`, `SettingsPhonePage`, `SettingsPhoneSentCodePage` | Intro, ввод номера, отправка и код; маршруты, keyboard/error/loading hooks сохранены. | D + S0; нельзя выполнять phone/SMS/account flow без безопасного отдельного теста. |
| Two-step password: `SettingsPasswordIntroPage`, `ConfirmPage`, `CreatePage`, `HintPage`, `EmailPage`, `DonePage` | Мобильные формы и success state, touch targets/keyboard/Back, существующие команды и Walkthrough маршруты сохранены. | D + S0; пароль и настройки аккаунта не менялись. |
| Stickers/masks: `SettingsStickersPage`, `SettingsStickersFeaturedPage`, `SettingsStickersArchivedPage`, `SettingsMasksPage`, `SettingsMasksArchivedPage` | Компактные карточки/списки на токенах, сохранены server ordering, drag/reorder, paging, recycled template child order и popup actions. Trending response VM принимает TDLib `TrendingStickerSets`; оба новых focused tests PASS. | D + F(host/static); пакет и аккаунт не проверены. |
| Privacy/settings: `SettingsPrivacyShowPhonePage`, `SettingsPrivacyAllowCallsPage`, `SettingsPrivacyAllowChatInvitesPage`, `SettingsPrivacyShowForwardedPage`, `SettingsPrivacyShowPhotoPage`, `SettingsPrivacyAllowP2PCallsPage`, `SettingsNotificationsExceptionsPage`, `SettingsVoIPPage` | Phone-first privacy cards, retained allow/deny state and exception commands; notification exceptions remain virtualized; VoIP now theme/token based. RU phone resource added. Call Settings ComboBox rows wrap long endpoint names within the phone viewport. | Privacy settings were not changed. VoIP wrapping fix compiled in `.369`, `Test-VoIPSettingsMobileRedesign.ps1` passes, and dropdown was visually checked on Lumia; no call or endpoint change. |
| Bio privacy: `SettingsPrivacyShowBioPage` | New mobile cards for visibility rules and exceptions; both mobile routes reuse `ShowBioRules` and its existing shared save commands. RU/EN copy added. | D + `Test-PrivacyBioMobileRoute.ps1` PASS; source-only, no privacy changes/build/Lumia visual pass. |
| `SettingsPasscodePage`, `SettingsUsernamePage` | Larger touch actions, keyboard-safe input and preserved existing routes/validation. | D + S0; passcode/username were not changed. |
| `SettingsBackgroundsPage` | Existing mobile gallery/color/template layout reviewed against route and reset confirmation; no XAML diff in this checkpoint. | D review + S0; background settings were not changed. |
| `SettingsShortcutsPage` | Mobile route is connected from Advanced settings; RU/EN label and scrollable card list use keyboard badges; existing `EditCommand`/capture popup remains. | D + `Test-SettingsShortcutsRoute.ps1` PASS; build/Lumia verification pending. |
| `SettingsSessionsPage` | Existing mobile token/card composition, grouped `TableListView`, recycled `SessionCell` rows, current-session controls and inactive-session TTL selector retained; added accessible names and disabled horizontal scrolling. | D + `Test-SettingsSessionsMobileLayout.ps1` PASS; source-only, no session mutation/build/Lumia visual pass. |
| `SettingsWebSessionsPage` + `WebSessionCell` | Canvas/header, bulk-action card, connected-site section and virtualized rows use shared mobile tokens; list has an accessible group name, centered 56px row alignment, 44px token-sized avatars, bounded wrapping for long details and theme-aware separators. Individual/bulk termination retains existing confirmation commands. | D + `Test-WebSessionsMobileLayout.ps1` (46 assertions) PASS; source-only, no session mutation, build or Lumia visual pass. |
| `SettingsNetworkPage` | Mobile Data/roaming/Wi-Fi tab bar and theme-tokenized traffic summary/cards; period label is placed before the selected breakdown; vertical-only page scrolling. VM continues to read `GetNetworkStatistics` and only resets after the existing explicit confirmation. This is network-usage statistics, not proxy settings. | D + `Test-NetworkUsageMobileLayout.ps1` and `Test-NetworkStatisticsFileTypes.ps1` PASS; source-only, no reset/network action, build or Lumia visual pass. |
| `SettingsProxiesPage` | Proxy manager uses shared mobile tokens and a recycled `TableListView`; long localized no-proxy labels and server endpoints may wrap to two lines. Accent check marks explicitly show the active connection; list and status remain accessible. Existing enable/select, add/edit/delete with confirmation, status/ping, share/copy, popup clipboard import, and disabled Calls setting remain wired. Pinned reference: `upstream/unigram-desktop-v13.4/Telegram/Views/Settings/SettingsProxyPage.xaml`; mobile references: [Android screen](https://github.com/TelegramMessenger/Telegram-Android/blob/master/TMessagesProj/src/main/java/org/telegram/ui/ProxyListActivity.java) and [proxy screenshot](https://translations.telegram.org/screenshots/12698/settings/?mode=screenshots). | D + `Test-ProxiesMobileLayout.ps1` PASS; source-only; no proxy/network action, build, install or Lumia visual/device verification. |
| `SettingsLanguagePage` | Translation settings card, shared-token search input, and virtualized language list with 56px touch rows; the list/search have accessible names and rows expose common plus native language names. Localized `SettingsNoResults` appears after list load; collection and VM observation detach while unloaded. Existing language-pack apply/search/installed-only delete routes remain. | `Test-SettingsLanguageLayout.ps1` PASS; loaded-state fix compiled in `.369`; no-match query visually passed on `.369`. Russian was restored after the manual language test. |
| `SettingsBlockedChatsPage` | Tokenized intro/header and virtualized recycled rows; a localized, accessible 44×44 Unblock button now appears in each row and calls the existing confirmation command. Profile navigation, context menu and file/avatar delegate remain. Neither this page nor pinned Unigram v13.4 has a page-local search surface. | D + `Test-BlockedChatsMobileLayout.ps1` PASS (XML/resources/bindings, API 15063, routes/delegate and confirmation order); source-only, compiled and Lumia visual/device verification pending. |

## Historical source-only screen batch after .335

Все пункты ниже появились/перепроверены после `.335`. Tests перечислены, чтобы
можно было повторить source checks; **compiled/install/device/visual/performance
statuses остаются pending** до общей партии и Lumia evidence.

| Поверхность | Что изменено в реальном runtime source | Source test / состояние |
|---|---|---|
| `ChatsPage` + `ChatCell` | Основной чатовый список и папки используют этот page/control; включена явная native virtualization/vertical scroll, 64px row и читабельная двухуровневая chat metadata, preserved row states/context actions. | `Test-ChatsPageMobileRedesign.ps1`, `Test-ChatCellMobileRedesign.ps1` PASS; source-only. |
| `ChatView` composer | Реальная composing panel использует отдельную theme-aware поверхность, 56px text row, wrap/keyboard-safe высоту и ≥48px primary controls; attachment/emoji/send/record flow unchanged. | `Test-ChatComposerMobileRedesign.ps1` PASS; `.369` composer and emoji drawer visually checked with and without keyboard on Lumia; no content entered or sent. |
| `MessageBubble` | Production message template сохраняет прямых детей/7 row definitions/five states/lazy-load/media/footer/thread structure; более ясные подписи и перенос сообщения, reply/thread hit rows 44px. | `Test-MessageBubbleMobileRedesign.ps1` + `Test-MessagePresentation.ps1`, `Test-PaidMessages.ps1`, `Test-EphemeralMessageOverlay.ps1` PASS; source-only. |
| `CallCell` | Действительная ячейка звонка: 48px avatar, имя/дата/status hierarchy и theme-aware missed status; code-behind, tooltip и recycle hooks unchanged. | `Test-CallCellMobileRedesign.ps1` PASS; source-only. |
| `ProfilePage` | Phone portrait identity header, responsive long name, primary chat action and grouped profile sections; stories/SharedMedia routes preserved. | `Test-ProfilePageMobileRedesign.ps1` + targeted profile suite PASS; source-only. |
| `SettingsPage` hub | Profile summary and themed setting sections/56px rows, existing handlers/profile/account flows preserved. Entry bug fixed before `SelectedRootTab=3`; route test also checks Appearance and both Back paths. | `Test-SettingsHubMobileRedesign.ps1` (179 assertions) + `Test-SettingsEntryRoute.ps1` PASS; source-only. |
| Settings Appearance / Privacy hub / Data & Storage / Advanced | Mobile section grouping, tokenized surfaces/touch rows, localized labels, settings routes and confirmation gates preserved; appearance dynamic palette and 15063 guards checked. | `Test-AppearanceSettingsMobileRedesign.ps1`, `Test-PrivacyHubMobileRedesign.ps1`, `Test-DataStorageSettingsMobileRedesign.ps1`, `Test-AdvancedSettingsMobileRedesign.ps1` PASS; source-only. |
| `SettingsSessionsPage` | Existing mobile hierarchy corrected so group heading precedes explanatory text; recycled `SessionCell`, TTL, detail and confirmed actions unchanged. | `Test-SessionsSettingsMobileRedesign.ps1` + existing layout test PASS; source-only. |
| Sign-in/registration steps | `SignInPage`, `SignInSentCodePage`, `SignInPasswordPage`, `SignInRecoveryPage`, `SignUpPage` now use phone-width forms and keyboard-safe scrolling; masked secret inputs, resend/error/Back/ToS/reset-confirmation paths preserved. | `Test-SignInPageMobileRedesign.ps1`, `Test-SignInSentCodeMobileRedesign.ps1`, `Test-SignInContinuationMobileRedesign.ps1`, `Test-SignUpPageMobileRedesign.ps1` plus lifecycle mocks PASS; source-only. |
| `SettingsNotificationsPage` | Delivery scope and alert groups ordered first; in-app/events/badge followed by background/reset; accessibility names and non-hit-test separators. No custom-sound picker exists in baseline. | `Test-NotificationsSettingsMobileRedesign.ps1` + previous notification layout test PASS; source-only. |
| Group welcome messages | `SupergroupEditViewModel.WelcomeMessagesExecute` opens the actual `WelcomeMessagesPopup`; message cards and editor fit a narrow phone, paired actions stack when space is limited, and Back/Escape first handles keyboard and nested edit/delete states. Existing media attachment and server-command lifecycle preserved. | `Test-WelcomeMessagesMobileLayout.ps1` + `Test-WelcomeMessages.ps1` PASS; source-only, not compiled/installed or visually checked on Lumia. |
| `FolderPage` | This is ChatFilter create/edit, not live folder content: name/icon plus virtualized include/exclude group lists, wrapping help text and preserved add/remove/reorder/selection routes. | `Test-FolderPageMobileRedesign.ps1` (50 assertions) + attachment behavior PASS; source-only. |
| Shared Media audio/voice rows | Actual audio/voice templates use aligned player and text columns; metadata/progress/download controls and recycled event lifecycle retained. | `Test-SharedMediaAudioRowsMobileRedesign.ps1`, `Test-SharedMediaSearchLifetime.ps1`, `Test-SharedMediaHashtagSearch.ps1` PASS; source-only. |
| Contacts and contact search | Actual inline `UsersListView` and `ContactsSearchListView` templates in `MainPage.xaml` now use 72px rows, 48px avatars and mobile type/color tokens; navigation, ordering and recycling contracts preserved. `UserCell` itself remains unused. | `Test-MainPageContactsTemplatesMobileRedesign.ps1`, `Test-MainPageContactsMobileRedesign.ps1`, `Test-MainPageShellMobileRedesign.ps1` PASS; `.369` empty Contacts state visually checked. Contact list with populated entries/search remains unverified. |

## Объём и исходные ограничения

- Просмотрены `Amugram/Amugram/Views/**/*.xaml` и `.xaml.cs`: **168 XAML**,
  **167 парных code-behind** и одна дополнительная partial `ChatView` часть
  `Views/ChatView.Bubbles.xaml.cs`; из XAML **138 вне `Views/Desktop`**, **30 в
  `Views/Desktop`**. `DesktopStoryResources.xaml` — resource dictionary без
  отдельного code-behind. 138 включают страницы, dialogs, popups и ресурсы, а не
  138 самостоятельных top-level страниц.
- В `Views` найден один отдельный page-host без XAML:
  [`ModernFeaturePage`](../../Amugram/Views/ModernFeaturePage.cs). Он показывает
  programmatic `ModernFeaturePopup` как обычную navigated page. Базовые
  [`HostedPage` и `HostedUserControl`](../../Amugram/Views/MainPage.xaml.cs)
  объявлены там же.
- Просмотрены основные `Controls/**/*.xaml` (**63 файла**), `Views/Popups` и
  `Views/Desktop` на предмет programmatic UI, а также source-only route references.
- Каждый перечисленный XAML-файл, кроме resource dictionary, имеет одноимённый
  `.xaml.cs`; отдельная partial `ChatView.Bubbles.xaml.cs` также входит в
  исходники ChatView. Class показан явно;
  фактическое имя для `Views/Popups/RoundVideoPopup.xaml` —
  `RoundVideoPopop`.
- Доказательство Lumia в основном относится к smoke-переходам и поиску. На
  `.332–.334` проверялись запуск/версия/список/прокрутка; новые Story, Poll,
  Community, Premium и настройки не имеют feature-specific phone pass в журнале.
  Поэтому их метка не поднимается выше F или S0.
- Неисполненные переходы из Desktop-кода помечены отдельно ниже: некоторый
  `Views/Desktop/**` код непосредственно вызывается mobile-навигацией и не должен
  ошибочно считаться «не используемым на телефоне».

## Общий ориентир и источники

Проектный GUI-map говорит сверять состав действий и поток с Android Telegram и
Unigram, но сохранять сенсорную адаптацию W10M 15063. Его последний записанный
срез — `.294`; он прямо предупреждает, что исправление навигации и отдельные
backports не означают полной переработки экранов. См. [GUI-REFERENCE-MAP.md](GUI-REFERENCE-MAP.md).

Основная локальная база Unigram в журнале — **v13.4**, commit
`bb6c017ffd87ba97fbd76b21312d01959e3a325f`; просмотренный snapshot находится в
`upstream/unigram-desktop-v13.4/Telegram/Views/`. Из него для карты сопоставлены
`MainPage.xaml`, `ChatPage.xaml`/`ChatView.xaml`, `ProfilePage.xaml`,
`SettingsPage.xaml`, `Views/Stories/Popups/PostStoryPopup.xaml`,
`Views/Popups/CreatePollPopup.xaml`, `Views/Popups/CreateChecklistPopup.xaml`,
`Views/Business/BusinessPage.xaml` и `Views/Communities/**`. Срез соответствует
[release v13.4](https://github.com/TelegramMessenger/Unigram/releases/tag/v13.4)
и его [Views tree](https://github.com/TelegramMessenger/Unigram/tree/v13.4/Telegram/Views).
В заметках v13.4 выделены News, Communities, chat type search, profile/chat
transitions, rich chat previews, floating music player, Story share/repost и
ленивая загрузка emoji/sticker panels. Это список upstream ориентиров, а не
утверждение, что все они реализованы в Amugram.

Для Android просмотрены [официальный источник Telegram Android](https://github.com/TelegramMessenger/Telegram-Android),
[официальная Android-страница Telegram](https://telegram.org/android) и
[официальная страница приложений](https://telegram.org/apps). Для iOS —
[официальный Telegram-iOS source](https://github.com/TelegramMessenger/Telegram-iOS)
и [страница Telegram в App Store](https://apps.apple.com/us/app/telegram-messenger/id686449807).
[FAQ Telegram](https://telegram.org/faq) использован для сверки имён и
пользовательских потоков: folders на chat list, Saved Messages, topics, Stories,
media/attachments, polls и privacy settings. Это review карт экранов/функций на
уровне официальных источников; полноценный визуальный проход запущенных Android
и iOS приложений в этом inventory не выполнялся.

В workspace также есть `upstream/reference.json`: он ссылается на
`UnigramDev/Unigram` develop, release `v12.10.7`, а каталог
`upstream/unigram-desktop-v13.4` имеет собственный pinned commit v13.4. Не
смешивать эти две reference bases. `upstream/android` содержит выбранные Java
файлы, а не полный checkout Android UI; локального Telegram-iOS UI snapshot нет.

## Карта пользовательских потоков

| Поток / entry point | Локальные страницы и точки UI | Доказательство сейчас |
|---|---|---|
| Первый запуск и вход | `IntroPage`; `SignInPage` → code/password/recovery/sign-up; passcode/login-link surfaces — полный список ниже | **S0 + R**. Source есть; device-проход входа/ошибок по перечисленным страницам здесь не найден. |
| Главная и список чатов | `MainPage` host + `ChatsPage`; folders `FoldersPage`/`FolderPage`; `MainPage.xaml.cs` также содержит embedded Story viewer logic | **P/V + R** для списка/прокрутки. `.334` screenshot показывает chat list, версию в Telegram row и строки при прокрутке; это не screenshot каждой shell-навигации. |
| Открытый чат | `ChatPage` создаёт `ChatView`; дополнительные отдельные routes: pinned, scheduled, event log и thread | **P/V + R** только для основных chat/search действий, указанных ниже; thread/pinned/scheduled/event-log flows отдельно не подтверждены. |
| Поиск | Global search начинается из `MainPage`; in-chat search — из `ChatView` через `ChatSearchBar`; также есть SearchMessages filter autocomplete | **P + R**: `.323` выбраны Photo/Video и Voice/VideoNote, ChatPhoto показан/выбран в канале; `.330` нажималась отдельная search-кнопка; `.331` поле потеряло focus и keyboard закрылась. Серверный результат не оценивали. |
| Профиль и вкладки peer | `ProfilePage`, общий `ChatSharedMediaView`, tabs `SupergroupMembersView` и `UserCommonChatsView`, programmatic profile tabs | **S0 + R** для полного профиля и табов. В `.333` accent picker был скрыт у non-Premium аккаунта; конкретный профильный flow не проходили. |
| Сообщество и управление группой | из профиля и supergroup/channel editor в `CommunityPage`, редактирование supergroup, участники/права/бан-листы | **F/S0 + R**: код/сборка Communities существуют, но `.321–.332` не имеют описанного успешного Community UI/server operation на телефоне. Несколько операций отсутствуют в TDLib 1.8.67. |
| Stories | profile/archive grids and album popups; fullscreen viewer встроен в `MainPage.xaml.cs`; создание через `CreateStoryPopup` | **F/S0 + R**: `.333–.334` есть tests/build, но story mutations/share/reactions не проверялись на disposable story на Lumia. |
| Polls | composer attachment → `CreatePollPopup`; received question/answer rows в `PollContent`/`PollOptionControl`; results popup | **F/S0 + R**: host tests покрыли несколько функций `.332–.334`, но нет подтверждённого phone pass для редактора/опроса с подходящей медиа. |
| Настройки и сервисы | `SettingsPage` hub → settings pages, system dialogs, password/phone/privacy child routes | **S0 + R**, если не отмечена узкая route в следующей таблице. Большая часть settings pages не проходилась по реальным tap-paths на Lumia в цитируемых пакетных записях. |

## Мобильные XAML pages и routes (все прочие записи S0 + R)

### App shell, chat list и host

| Class / exact source | Stage |
|---|---|
| `MainPage` — [`Views/MainPage.xaml`](../../Amugram/Views/MainPage.xaml) + `MainPage.xaml.cs` | **P/V + R** — `.334` chat list launch/scroll; screenshots ниже. Shell panels/menus/Story host отдельно не целиком проверены. |
| `ChatsPage` — [`Views/ChatsPage.xaml`](../../Amugram/Views/ChatsPage.xaml) + `ChatsPage.xaml.cs` | **P/V + R** — участвует как master chat list в показанном shell-контексте; отдельный самостоятельный route не тестировался. |
| `FoldersPage` — [`Views/Folders/FoldersPage.xaml`](../../Amugram/Views/Folders/FoldersPage.xaml) + code-behind; `FolderPage` — [`Views/Folders/FolderPage.xaml`](../../Amugram/Views/Folders/FolderPage.xaml) + code-behind | **S0 + R**. Папки/переходы по папкам в перечисленных `.321–.334` smoke-pass не входили. |
| `RootPage` — [`Views/Host/RootPage.xaml`](../../Amugram/Views/Host/RootPage.xaml) + code-behind; `StandalonePage` — [`Views/Host/StandalonePage.xaml`](../../Amugram/Views/Host/StandalonePage.xaml) + code-behind; `BlankPage` — [`Views/BlankPage.xaml`](../../Amugram/Views/BlankPage.xaml) + code-behind | **S0 + R**. Это navigation hosts/placeholder; отдельно не screenshot-аудировались. |
| `DiagnosticsPage` — [`Views/DiagnosticsPage.xaml`](../../Amugram/Views/DiagnosticsPage.xaml) + code-behind; `IdenticonPage` — [`Views/IdenticonPage.xaml`](../../Amugram/Views/IdenticonPage.xaml) + code-behind | **S0 + R**. Внутренние/utility pages. |

### Вход и первые шаги

| Class / exact source | Stage |
|---|---|
| `IntroPage` — [`Views/IntroPage.xaml`](../../Amugram/Views/IntroPage.xaml) + code-behind; `InvitePage` — [`Views/InvitePage.xaml`](../../Amugram/Views/InvitePage.xaml) + code-behind | **S0 + R**. Содержимое исходников есть, но device visual/interaction pass в текущих пакетных доказательствах не найден. |
| `SignInPage`, `SignInSentCodePage`, `SignInPasswordPage`, `SignInRecoveryPage`, `SignUpPage` — [`Views/SignIn/SignInPage.xaml`](../../Amugram/Views/SignIn/SignInPage.xaml), [`SignInSentCodePage.xaml`](../../Amugram/Views/SignIn/SignInSentCodePage.xaml), [`SignInPasswordPage.xaml`](../../Amugram/Views/SignIn/SignInPasswordPage.xaml), [`SignInRecoveryPage.xaml`](../../Amugram/Views/SignIn/SignInRecoveryPage.xaml), [`SignUpPage.xaml`](../../Amugram/Views/SignIn/SignUpPage.xaml) и соответствующие code-behind | **S0 + R**. Не считать login error/confirmation states device-verified. |
| `PasscodePage` — [`Views/PasscodePage.xaml`](../../Amugram/Views/PasscodePage.xaml) + code-behind; `LogOutPage` — [`Views/LogOutPage.xaml`](../../Amugram/Views/LogOutPage.xaml) + code-behind | **S0 + R**. |

### Чат, поиск, профили, группы и сообщества

| Class / exact source | Stage |
|---|---|
| `ChatPage` — [`Views/ChatPage.xaml`](../../Amugram/Views/ChatPage.xaml) + code-behind; `ChatView` — [`Views/ChatView.xaml`](../../Amugram/Views/ChatView.xaml) + code-behind | **P/V + R** для open chat/in-chat search. `.330–.331` подтверждены typing/search-button/focus actions; один снимок [`device-search-in-chat.png`](../../Amugram/Tools/modern-backport/device-search-in-chat.png) просмотрен как search toolbar над сообщениями. Poll/media/profile-specific paths этим не подтверждаются. |
| `ChatThreadPage`, `ChatScheduledPage`, `ChatEventLogPage`, `ChatPinnedPage` — [`Views/ChatThreadPage.xaml`](../../Amugram/Views/ChatThreadPage.xaml), [`ChatScheduledPage.xaml`](../../Amugram/Views/ChatScheduledPage.xaml), [`ChatEventLogPage.xaml`](../../Amugram/Views/ChatEventLogPage.xaml), [`ChatPinnedPage.xaml`](../../Amugram/Views/ChatPinnedPage.xaml) + code-behind | **S0 + R**. Отдельные thread/scheduled/event/pinned screens не входят в smoke evidence. |
| `ChatSharedMediaPage`, embedded `ChatSharedMediaView` — [`Views/Chats/ChatSharedMediaPage.xaml`](../../Amugram/Views/Chats/ChatSharedMediaPage.xaml), [`Views/Chats/ChatSharedMediaView.xaml`](../../Amugram/Views/Chats/ChatSharedMediaView.xaml) + code-behind | **F + R** для `.332` supported delegates и `.333` hashtag search; focused tests/build есть. **Phone interaction/screenshot не подтверждены**. Профиль встраивает общий SharedMediaView; перечисленные actions могут зависеть от наличия chat context. |
| `ChatInviteLinkPage`, `ChatStatisticsPage` — [`Views/Chats/ChatInviteLinkPage.xaml`](../../Amugram/Views/Chats/ChatInviteLinkPage.xaml), [`Views/Chats/ChatStatisticsPage.xaml`](../../Amugram/Views/Chats/ChatStatisticsPage.xaml) + code-behind; `ForumTopicsPage` — [`Views/ForumTopicsPage.xaml`](../../Amugram/Views/ForumTopicsPage.xaml) + code-behind | **S0 + R**. Статистика synthetic file types имеет host test, но это не phone page pass; invite/topics screens не осматривались на Lumia в пакетных записях. |
| `ChatsNearbyPage` — [`Views/ChatsNearbyPage.xaml`](../../Amugram/Views/ChatsNearbyPage.xaml) + code-behind; `UserCreatePage` — [`Views/Users/UserCreatePage.xaml`](../../Amugram/Views/Users/UserCreatePage.xaml) + code-behind; `UserCommonChatsView` — [`Views/Users/UserCommonChatsView.xaml`](../../Amugram/Views/Users/UserCommonChatsView.xaml) + code-behind | **S0 + R**. |
| `ProfilePage` — [`Views/ProfilePage.xaml`](../../Amugram/Views/ProfilePage.xaml) + code-behind/`ProfilePage.Modern.cs` | **S0 + R**. Источники включают profile tabs, Stories, Shared Media и современную feature routing; профильный экран целиком не screenshot-аудировался на телефоне. `.333` accent palette была скрыта из-за non-Premium состояния. |
| `CommunityPage` — [`Views/Communities/CommunityPage.xaml`](../../Amugram/Views/Communities/CommunityPage.xaml) + code-behind | **F/S0 + R**. Community lifecycle имеет host test, сборку и общий app smoke, но не device Community path. Ограничения TDLib 1.8.67 перечислены ниже. |
| Basic group creation: `BasicGroupCreateStep1Page` — [`Views/BasicGroups/BasicGroupCreateStep1Page.xaml`](../../Amugram/Views/BasicGroups/BasicGroupCreateStep1Page.xaml) + code-behind. Channel creation: `ChannelCreateStep1Page`, `ChannelCreateStep2Page` — [`Views/Channels/ChannelCreateStep1Page.xaml`](../../Amugram/Views/Channels/ChannelCreateStep1Page.xaml), [`ChannelCreateStep2Page.xaml`](../../Amugram/Views/Channels/ChannelCreateStep2Page.xaml) + code-behind | **S0 + R**. `ChannelCreateStep1Page`: phone-first source redesign using shared tokens; `Test-ChannelCreateStep1Layout.ps1` and RU/EN/resource/handler checks PASS. Not compiled/Lumia verified; channel creation is not checked on account. Basic group and step 2 remain source-unreviewed; no account operations. |
| Supergroup/channel admin: `SupergroupEditPage`, `SupergroupEditTypePage`, `SupergroupEditStickerSetPage`, `SupergroupEditLinkedChatPage`, `SupergroupPermissionsPage` — [`Views/Supergroups/SupergroupEditPage.xaml`](../../Amugram/Views/Supergroups/SupergroupEditPage.xaml), [`SupergroupEditTypePage.xaml`](../../Amugram/Views/Supergroups/SupergroupEditTypePage.xaml), [`SupergroupEditStickerSetPage.xaml`](../../Amugram/Views/Supergroups/SupergroupEditStickerSetPage.xaml), [`SupergroupEditLinkedChatPage.xaml`](../../Amugram/Views/Supergroups/SupergroupEditLinkedChatPage.xaml), [`SupergroupPermissionsPage.xaml`](../../Amugram/Views/Supergroups/SupergroupPermissionsPage.xaml) + code-behind | **S0 + R**. Community link/editor is present in source; action rights and visual paths unverified on phone. |
| Members/moderation: `SupergroupMembersPage`, `SupergroupMembersView`, `SupergroupAdministratorsPage`, `SupergroupBannedPage`, `SupergroupAddAdministratorPage`, `SupergroupAddRestrictedPage`, `SupergroupEditAdministratorPage`, `SupergroupEditRestrictedPage` — matching XAML under [`Views/Supergroups/`](../../Amugram/Views/Supergroups/) + code-behind | **S0 + R**. No group-specific device pass in `.321–.334`. |
| `SupergroupEditRestrictedUntilPopup`, `SupergroupEventLogFiltersPopup` — [`Views/Popups/SupergroupEditRestrictedUntilPopup.xaml`](../../Amugram/Views/Popups/SupergroupEditRestrictedUntilPopup.xaml), [`SupergroupEventLogFiltersPopup.xaml`](../../Amugram/Views/Popups/SupergroupEventLogFiltersPopup.xaml) + code-behind | **S0 + R**. |

### Медиа, Stories, games, location и calls

| Class / exact source | Stage |
|---|---|
| `BackgroundPage` — [`Views/BackgroundPage.xaml`](../../Amugram/Views/BackgroundPage.xaml) + code-behind; `LiveLocationPage` — [`Views/LiveLocationPage.xaml`](../../Amugram/Views/LiveLocationPage.xaml) + code-behind; `InstantPage` — [`Views/InstantPage.xaml`](../../Amugram/Views/InstantPage.xaml) + code-behind | **S0 + R**. Live location publishing/open states were not part of this device evidence. |
| `GamePage` — [`Views/GamePage.xaml`](../../Amugram/Views/GamePage.xaml) + code-behind; `VoIPPage` — [`Views/VoIPPage.xaml`](../../Amugram/Views/VoIPPage.xaml) + code-behind | **S0 + R** for UI. Existing calls/native dependencies must remain protected per AGENTS; this inventory does not imply a call regression or a new call audit. |
| `PaymentFormStep1Page`–`PaymentFormStep5Page`, `PaymentReceiptPage` — [`Views/Payments/`](../../Amugram/Views/Payments/) six XAML pages and code-behind | **S0 + R**. No purchase/receipt flow run; user has no authorization to spend for UI tests. |

### Settings

All following pages have XAML and code-behind under `Views/Settings/`; every
entry below uses **S0 + R** as the baseline unless marked **D** in the current
source-only redesign table above or **F/P/V** in the device/test records. D is
not Lumia verification. Each basename maps to the exact pair
`Amugram/Amugram/Views/Settings/<Class>.xaml` and `<Class>.xaml.cs`; the
child-folder groups state their full directory:

- General and account: `SettingsAppearancePage`, `SettingsAdvancedPage`,
  `SettingsLanguagePage`, `SettingsNightModePage`, `SettingsNetworkPage`,
  `SettingsUsernamePage`, `SettingsShortcutsPage`, `SettingsVoIPPage`.
- Data and media: `SettingsDataAndStoragePage`, `SettingsDataAutoPage`,
  `SettingsStoragePage`, `SettingsStorageOptimizationPage`,
  `SettingsBackgroundsPage`.
- Stickers/masks: `SettingsStickersPage`, `SettingsStickersFeaturedPage`,
  `SettingsStickersArchivedPage`, `SettingsMasksPage`,
  `SettingsMasksArchivedPage`.
- Notifications and sessions: `SettingsNotificationsPage`,
  `SettingsNotificationsExceptionsPage`, `SettingsSessionsPage`,
  `SettingsWebSessionsPage`, `SettingsBlockedChatsPage`.
- Privacy/security: `SettingsPrivacyAndSecurityPage` and
  `SettingsPrivacyAllowCallsPage`, `SettingsPrivacyAllowChatInvitesPage`,
  `SettingsPrivacyAllowP2PCallsPage`, `SettingsPrivacyShowForwardedPage`,
  `SettingsPrivacyShowPhonePage`, `SettingsPrivacyShowPhotoPage`,
  `SettingsPrivacyShowStatusPage` under `Views/Settings/Privacy/`.
- Themes/profile: `SettingsThemesPage`, `SettingsThemePage`,
  `SettingsPasscodePage`, `SettingsPasswordPage`.
- Password children under `Views/Settings/Password/`:
  `SettingsPasswordIntroPage`, `SettingsPasswordConfirmPage`,
  `SettingsPasswordCreatePage`, `SettingsPasswordHintPage`,
  `SettingsPasswordEmailPage`, `SettingsPasswordDonePage`.
- Phone children under `Views/Settings/Phone/`: `SettingsPhoneIntroPage`,
  `SettingsPhonePage`, `SettingsPhoneSentCodePage`.
- Root hub: `SettingsPage` — [`Views/SettingsPage.xaml`](../../Amugram/Views/SettingsPage.xaml)
  + code-behind; corresponding XAML children are in
  [`Views/Settings/`](../../Amugram/Views/Settings/).

`SettingsPage.xaml.cs` has direct routes for Business settings and
Profile Emoji Status; `.332` host test covers the status apply/clear lifecycle,
but no Lumia action was performed. Its nested `ProfileAccentColorDialog` is in
`Views/SettingsPage.xaml.cs`; profile accent colors are a `.333` programmatic
profile picker, not this nested settings dialog. Several child privacy/settings pages navigate
into `Views/Desktop` subclasses; see the mixed mobile/Desktop list below before
redesigning or removing those entries.

## Dialogs, Popups и programmatic surfaces

### XAML popup/dialog screens

Every entry is **S0 + R** unless marked otherwise. XAML and class names:

| Family | Classes / exact XAML paths |
|---|---|
| Media/attachment | `AttachedStickersPopup` — `Views/Popups/AttachedStickersPopup.xaml`; `SendFilesPopup` — `SendFilesPopup.xaml`; `SendLocationPopup` — `SendLocationPopup.xaml`; `RoundVideoPopop` — `RoundVideoPopup.xaml`; `ZoomableMediaPopup` — `ZoomableMediaPopup.xaml`; `EditMediaPopup` — `EditMediaPopup.xaml`. |
| Polls, messages and scheduling | `CreatePollPopup` — `CreatePollPopup.xaml`; `PollResultsPopup` — `PollResultsPopup.xaml`; `ScheduleMessagePopup` — `ScheduleMessagePopup.xaml`; `DeleteMessagesPopup` — `DeleteMessagesPopup.xaml`; `DeleteChatPopup` — `DeleteChatPopup.xaml`; `ChatTtlPopup` — `ChatTtlPopup.xaml`. For `.332–.334`, poll functions have focused host tests/build (**F + R**), but no phone poll UI. |
| Links, share and join | `CreateLinkPopup` — `CreateLinkPopup.xaml`; `SharePopup` — `SharePopup.xaml`; `JoinChatPopup` — `JoinChatPopup.xaml`; `LoginUrlInfoPopup` — `LoginUrlInfoPopup.xaml`. |
| User/settings | `EditUserNamePopup` — `EditUserNamePopup.xaml`; `EditYourAboutPopup` — `EditYourAboutPopup.xaml`; `SettingsEmojiSetPopup` — `SettingsEmojiSetPopup.xaml`; `SettingsPasscodeConfirmPopup` — `SettingsPasscodeConfirmPopup.xaml`; `SettingsPasscodeInputPopup` — `SettingsPasscodeInputPopup.xaml`; `ProxyPopup` — `ProxyPopup.xaml`. |
| Pickers/appearance | `CalendarPopup` — `CalendarPopup.xaml`; `SelectColorPopup` — `SelectColorPopup.xaml`; `SelectRadioPopup` — `SelectRadioPopup.xaml`; `ThemePreviewPopup` — `ThemePreviewPopup.xaml`; `EditShortcutPopup` — `EditShortcutPopup.xaml`; `StickerSetPopup` — `StickerSetPopup.xaml`. |
| Call and group administration | `CallRatingPopup` — `CallRatingPopup.xaml`; `SupergroupEditRestrictedUntilPopup` — `SupergroupEditRestrictedUntilPopup.xaml`; `SupergroupEventLogFiltersPopup` — `SupergroupEventLogFiltersPopup.xaml`. |

Exact folder for every basename in the table: `Amugram/Amugram/Views/Popups/`;
each XAML has a same-basename `.xaml.cs`. `SettingsStorageOptimizationPage` is
also a `ContentPopup`, although stored under `Views/Settings/`.

### Programmatic popup/page classes under `Views`

These are not all XAML pages. The route and visual tree are created in C#; stage
is **S0 + R** except explicit tests/build notes:

| Class(s) | Exact file | Source-derived purpose / current evidence |
|---|---|---|
| `ModernFeaturePage` / base `ModernFeaturePopup` | [`Views/ModernFeaturePage.cs`](../../Amugram/Views/ModernFeaturePage.cs), [`Views/Popups/ModernFeaturePopup.cs`](../../Amugram/Views/Popups/ModernFeaturePopup.cs) | Shared mobile page host for programmatic feature surfaces; not a separate feature screen. The content uses a scrolling panel and touch-size actions; source observation only, visual presentation not audited. |
| `BusinessSettingsPopup`, `BusinessLinksPopup`, `BusinessBotPopup` | [`Views/Popups/BusinessSettingsPopup.cs`](../../Amugram/Views/Popups/BusinessSettingsPopup.cs) | Business settings. It wraps several `Views/Desktop/DesktopBusiness*` controls; touch layout pending audit. |
| `BusinessRecipientsPopup`, `BusinessStickerPopup` | [`Views/Popups/BusinessRecipientsPopup.cs`](../../Amugram/Views/Popups/BusinessRecipientsPopup.cs), [`BusinessStickerPopup.cs`](../../Amugram/Views/Popups/BusinessStickerPopup.cs) | Business recipient and sticker selection surfaces. |
| `ChannelDirectMessagesPopup` | [`Views/Popups/ChannelDirectMessagesPopup.cs`](../../Amugram/Views/Popups/ChannelDirectMessagesPopup.cs) | Channel direct-message list/settings. `.335` avatar work is source/test review only at this inventory point. |
| `ChatTranslationPopup` | [`Views/Popups/ChatTranslationPopup.cs`](../../Amugram/Views/Popups/ChatTranslationPopup.cs) | Modern translation popup; translation-related screen render/device validation from earlier phases is not inferred for this specific popup. |
| `ChecklistPopup`, `ChecklistAddPopup` | [`Views/Popups/ChecklistPopup.cs`](../../Amugram/Views/Popups/ChecklistPopup.cs), [`ChecklistAddPopup.cs`](../../Amugram/Views/Popups/ChecklistAddPopup.cs) | Checklist editor/add row. `GUI-REFERENCE-MAP.md` notes layout adaptation, but drag/keyboard remain unverified there; keep **S0 + R** for a fresh visual pass. |
| `CreateStoryPopup` | [`Views/Popups/CreateStoryPopup.cs`](../../Amugram/Views/Popups/CreateStoryPopup.cs) | Mobile story creation surface; it calls Desktop-namespaced post/crop/draw tools. `.334` did not test creating a story; visual audit pending. |
| `StoryPreviewWindow` | [`Views/Popups/StoryPreviewWindow.cs`](../../Amugram/Views/Popups/StoryPreviewWindow.cs) | Programmatic preview flow. |
| `StoryProfilePopup`, `StoryAlbumsPopup`, `StoryAlbumStoriesPopup`, `StoryAlbumAddStoriesPopup` | [`Views/Popups/StoryProfilePopup.cs`](../../Amugram/Views/Popups/StoryProfilePopup.cs) | Profile story/album screens. `.333` tests/build cover album management (**F + R**); no phone operations because no disposable story set. |
| `StoryManagementPopup` | [`Views/Popups/StoryManagementPopup.cs`](../../Amugram/Views/Popups/StoryManagementPopup.cs) | Story management actions. `.333` feature tests/build (**F + R**), no phone mutation. |
| `ProfileStoriesGrid`, `ProfileMediaGrid`, `ProfileMediaTile` | [`Views/Popups/ProfileStoriesGrid.cs`](../../Amugram/Views/Popups/ProfileStoriesGrid.cs), [`ProfileMediaGrid.cs`](../../Amugram/Views/Popups/ProfileMediaGrid.cs) | Virtualized media grids for stories and profile media. `.333` story tests/build; no screenshot/phone scroll pass for these grids. |
| `ProfileGiftsGrid`, `ReceivedGiftPopup`, `SendGiftPopup` | [`Views/Popups/ProfileGiftsGrid.cs`](../../Amugram/Views/Popups/ProfileGiftsGrid.cs), [`ReceivedGiftPopup.cs`](../../Amugram/Views/Popups/ReceivedGiftPopup.cs), [`SendGiftPopup.cs`](../../Amugram/Views/Popups/SendGiftPopup.cs) | Gift/profile surfaces. Any market/purchase interactions are excluded from Lumia test due no spending authorization. |
| `GiftMarketPopup`, `GiftResalePopup`, `GiftAuctionPopup`, `GiftCraftPopup` | [`Views/Popups/GiftMarketPopup.cs`](../../Amugram/Views/Popups/GiftMarketPopup.cs) | Market/resale/auction/craft. **S0 + R**; payment or account mutations must not be used as a visual test. |
| `ProfileEmojiStatusPopup` | [`Views/Popups/ProfileEmojiStatusPopup.cs`](../../Amugram/Views/Popups/ProfileEmojiStatusPopup.cs) | Settings/Profile emoji picker. `.332` `Test-ProfileEmojiStatus` and package build (**F + R**); no phone action was performed. |
| `ProfileAudioList` | [`Views/ProfilePage.Modern.cs`](../../Amugram/Views/ProfilePage.Modern.cs) | Profile audio list and ordering. The upcoming `.335` change has host test/review but is not part of the `.334` device evidence. |
| `WelcomeMessagesPopup` | [`Views/Popups/WelcomeMessagesPopup.cs`](../../Amugram/Views/Popups/WelcomeMessagesPopup.cs) | Supergroup editor surface. `.332` `Test-WelcomeMessages`/build (**F + R**); no device editor or message action. |
| `ModernListsPopup`, `QuickReplyEditorPopup` | [`Views/Popups/ModernListsPopup.cs`](../../Amugram/Views/Popups/ModernListsPopup.cs), [`QuickReplyEditorPopup.cs`](../../Amugram/Views/Popups/QuickReplyEditorPopup.cs) | Quick replies/modern lists. Quick Reply media editor belongs to `.335`, not confirmed by `.334` device run. |
| Mobile playback | [`Controls/PlaybackHeader.xaml`](../../Amugram/Controls/PlaybackHeader.xaml) | Restored the original Unigram Mobile playback header and its attached audio flyout from `origin/RS2works` (`367fcb990c1e46d8c438e36e38ff4c0df807595c`). The Amugram-only full-screen `PlaybackPopup` was removed; current `PlaybackService` remains the backend. Source checks pass; Release/Lumia verification of the restored navigation is pending. |
| `TranslateMessagePopup`, `TranslationTextView` | [`Views/Popups/TranslateMessagePopup.cs`](../../Amugram/Views/Popups/TranslateMessagePopup.cs) | Message translation content/result. The older `GUI-REFERENCE-MAP.md` lists text/formatting and device gaps; this is not evidence that every modern translation popup was visually checked. |
| `TopicHistoryPopup` | [`Views/Popups/TopicHistoryPopup.cs`](../../Amugram/Views/Popups/TopicHistoryPopup.cs) | Topic history popup; source-derived only. |
| `SpeechRecognitionPopup`, `StarsPaymentPopup`, `LoginPasskeysPage` | [`Views/Popups/SpeechRecognitionPopup.cs`](../../Amugram/Views/Popups/SpeechRecognitionPopup.cs), [`StarsPaymentPopup.cs`](../../Amugram/Views/Popups/StarsPaymentPopup.cs), [`LoginPasskeysPage.cs`](../../Amugram/Views/Popups/LoginPasskeysPage.cs) | Programmatic feature/dialog surfaces; no device screenshot/interaction in current pass. |

### Story action viewer inside MainPage

`MainPage.xaml.cs` constructs fullscreen profile/archive Story viewer controls in
code. `.334` tests `Test-StoryViewerActions` and the package build verify source
behavior (**F + R**): share/repost through chat/topic picker, reaction choice and
rights/stale guards. `BATCH_LOG.md` explicitly says no Story action/reaction was
run on the real account because there was no disposable story. A build or the
chat-list screenshot does not verify the fullscreen viewer.

## Главные Controls, message bubbles, Drawers

Все пути ниже относятся к `Amugram/Amugram/Controls/`. Класс обычно совпадает с
basename XAML. Базовый stage — **S0 + R**, если отдельно не указано:

| Поток | Классы и точные XAML paths | Evidence |
|---|---|---|
| Attach/composer/search | `AttachPickerFlyout` — `AttachPickerFlyout.xaml`; `ChatSearchBar`, `ChatTextFormatting` — `Chats/ChatSearchBar.xaml`, `Chats/ChatTextFormatting.xaml`; `InlineBotResultsView` — `InlineBotResultsView.xaml` | `ChatSearchBar`: **P/V + R** только для `.323–.331` filter/search/focus path; остальные **S0 + R**. |
| Drawers / inline input | `AnimationDrawer`, `EmojiDrawer`, `StickerDrawer` — `Drawers/*.xaml`; `StickerPanel` — `StickerPanel.xaml`; `UndoView` — `UndoView.xaml`; `InputDialog` — `InputDialog.xaml`; `MessagePopup` — `MessagePopup.xaml` | `StickerDrawer`: `.332` static test/build for debounce/stale/dedup (**F + R**), not phone-tested. `UndoView`: `.332` host test for existing undo entry (**F + R**), no phone flow. Другие — **S0 + R**. |
| Lists and profile cells | `Cells/ChatCell.xaml`, `CallCell.xaml`, `UserCell.xaml`, `SessionCell.xaml`, `WebSessionCell.xaml`, `SharedAudioCell.xaml`, `SharedFileCell.xaml`, `SharedLinkCell.xaml`, `SharedVoiceCell.xaml` | `ChatCell`: `.332` tests and `.332–.334` visible scroll/redraw smoke (**F/P/V + R**). Other cell types source-derived only in this evidence set. |
| Shared media and playback | `Cells/SharedAudioCell.xaml`, `SharedFileCell.xaml`, `SharedLinkCell.xaml`, `SharedVoiceCell.xaml`; `Gallery/GalleryView.xaml`, `Gallery/GalleryContentView.xaml`; `PlaybackHeader.xaml`; `ChatStatisticsOverview.xaml` | Shared-media operations `.332` tests/build but not media action phone pass (**F + R**). Mobile audio UI is the original compact header with attached flyout; restored navigation still needs a Release/Lumia pass. |
| Message frame | `Messages/MessageBubble.xaml`, `MessageFooter.xaml`, `MessagePinned.xaml`, `MessageReference.xaml`, `InvoiceFooter.xaml` | **S0 + R**. Individual message family completeness not established by chat-list smoke. |
| Message content | `Messages/Content/AlbumContent.xaml`, `AnimatedStickerContent.xaml`, `AnimationContent.xaml`, `AudioContent.xaml`, `CallContent.xaml`, `ContactContent.xaml`, `DiceContent.xaml`, `DocumentContent.xaml`, `DocumentPhotoContent.xaml`, `GameContent.xaml`, `InvoiceContent.xaml`, `InvoicePhotoContent.xaml`, `LocationContent.xaml`, `PhotoContent.xaml`, `PollContent.xaml`, `StickerContent.xaml`, `VenueContent.xaml`, `VideoContent.xaml`, `VideoNoteContent.xaml`, `VideoStickerContent.xaml`, `VoiceNoteContent.xaml`, `WebPageContent.xaml`, `WebPageSmallPhotoContent.xaml` | `PollContent`/`PollOptionControl`: `.334` presentation host tests and build (**F + R**); **no Lumia poll screenshot/test**. Other content types **S0 + R**. Message `StoryContent` is programmatic at `Controls/Messages/Content/StoryContent.cs`; `.334` viewer action tests do not equal device story render validation. |
| Poll-specific | `PollOptionControl.xaml` — `PollOptionControl`; `Messages/Content/PollContent.xaml` — `PollContent` | `.334` test/build **F + R** for available answer-row media presentation. Android/iOS poll question/description media are a distinct upstream surface and were still `.335` work at inventory time. |
| Other controls | `Passport/PassportDocumentCell.xaml`, `ProxyStatusControl.xaml`, `StartupSwitch.xaml`, `VideoTimelineControl.xaml` | **S0 + R**. Do not equate media/story code presence with Lumia interaction validation. |

`Controls` also contains programmatic surfaces with no XAML: `ContentPopup.cs`,
`OverlayPage.cs`, `PageHeader.cs`, `WalkthroughControl.cs`, plus story/message
content classes such as `Controls/Messages/Content/StoryContent.cs`. Desktop
controls are enumerated in the Desktop section.

Desktop-named control files under `Controls/` have mixed routes too:

| Class / exact files | Mobile route and stage |
|---|---|
| `DesktopDrawToolbar`, `DesktopTextToolbar`, `DesktopShapeToolbar`, `DesktopPaintTabs` — matching `Controls/Desktop*.xaml` + `.xaml.cs`; `DesktopPaintEntityLayer` — `Controls/DesktopPaintEntityLayer.cs`; `DesktopPaintResources.xaml` | Reused by `Views/Popups/CreateStoryPopup.cs` (and story media grids load the resources). **S0 + R**; story creator was not opened on Lumia. |
| `DesktopCropToolbar` — `Controls/DesktopCropToolbar.xaml` + `.xaml.cs` | No mobile caller found in the source search; used as Desktop story-editor component. **Desktop-only/route audit pending**, exclude from mobile redesign until another route is verified. |

## Desktop-only и mixed-route surfaces

`Views/Desktop/` содержит 30 XAML-файлов; этот каталог сам по себе не доказывает,
что все классы используются только desktop. Непосредственные mobile callers
обнаружены для следующих наборов. Их статус: **source-derived + R**, пока
сенсорный route не проверен:

- Business wrapper в [`Views/Popups/BusinessSettingsPopup.cs`](../../Amugram/Views/Popups/BusinessSettingsPopup.cs)
  открывает `DesktopBusinessView`, `DesktopBusinessLocationView`,
  `DesktopBusinessIntroView`, `DesktopBusinessHoursView`,
  `DesktopBusinessMessagesView`; `BusinessLinksPopup` и `BusinessBotPopup`
  вставляют `DesktopBusinessLinksView`/`DesktopBusinessBotsView`. Список быстрых
  ответов оборачивает `DesktopBusinessRepliesView` через
  [`Views/Popups/ModernListsPopup.cs`](../../Amugram/Views/Popups/ModernListsPopup.cs).
  `DesktopBusinessChatLinkPopup`, `DesktopBusinessHoursRange` helper and
  `DesktopBusinessRepliesCell` reachable through these business views.
- `DesktopDataAutoView` встроен в mobile
  [`Views/Settings/SettingsDataAndStoragePage.xaml`](../../Amugram/Views/Settings/SettingsDataAndStoragePage.xaml).
- Mobile `SettingsPrivacyAndSecurityPage` маршрутизирует в
  `DesktopPasskeysPage`, `DesktopPrivacyGiftsPage`, `DesktopPrivacyNewChatPage`,
  `DesktopPrivacyShowBirthdatePage`,
  `DesktopPrivacyShowProfileAudioPage`, `DesktopPrivacyVoicePage`; тот же
  settings flow вызывает `DesktopArchivePopup` и `DesktopAutoDeleteView`. Bio
  privacy now navigates to mobile `SettingsPrivacyShowBioPage`; the profile-page
  Bio link uses the same mobile route.
  `SettingsPage.xaml.cs` также открывает `DesktopPowerSavingPage`.
- Story creator `Views/Popups/CreateStoryPopup.cs` обращается к
  `DesktopPostStoryPopup` и `DesktopStoryCropPopup`; использует controls
  `DesktopDrawToolbar`, `DesktopTextToolbar`, `DesktopShapeToolbar`,
  `DesktopPaintTabs`, `DesktopPaintEntityLayer` and
  `DesktopPaintResources.xaml`. `ProfileMediaGrid.cs` also loads
  `Views/Desktop/DesktopStoryResources.xaml`.

Полный список XAML в `Views/Desktop/` (class — путь; отсутствие прямого mobile
caller означает «не найден в этой выборке», не доказательство недостижимости):

| Class / file | Mobile reference? |
|---|---|
| `DesktopArchivePopup` — `Views/Desktop/DesktopArchivePopup.xaml`; `DesktopAutoDeleteView` — `DesktopAutoDeleteView.xaml`; `DesktopPasskeysPage` — `DesktopPasskeysPage.xaml`; `DesktopPowerSavingPage` — `DesktopPowerSavingPage.xaml`; `DesktopPrivacyGiftsPage`, `DesktopPrivacyNewChatPage`, `DesktopPrivacyShowBirthdatePage`, `DesktopPrivacyShowProfileAudioPage`, `DesktopPrivacyVoicePage` — matching `Views/Desktop/*.xaml` | Yes — see mobile callers above. |
| `DesktopPrivacyShowBioPage` — `Views/Desktop/DesktopPrivacyShowBioPage.xaml` | No mobile caller remains after both Bio entry points were redirected to `SettingsPrivacyShowBioPage`; retained as a desktop-only variant. |
| `DesktopBusinessBotsView`, `DesktopBusinessChatLinkPopup`, `DesktopBusinessHoursView`, `DesktopBusinessIntroView`, `DesktopBusinessLinksView`, `DesktopBusinessLocationView`, `DesktopBusinessMessagesView`, `DesktopBusinessRepliesCell`, `DesktopBusinessRepliesView`, `DesktopBusinessView`, `DesktopChooseHoursPopup` — matching `Views/Desktop/*.xaml` | Yes or reachable within mobile Business wrapper; touch/visual behavior remains unverified. |
| `DesktopDataAutoView` — `Views/Desktop/DesktopDataAutoView.xaml`; `DesktopPostStoryPopup` — `DesktopPostStoryPopup.xaml`; `DesktopStoryCropPopup` — `DesktopStoryCropPopup.xaml`; `DesktopStoryResources.xaml` | Yes; reused by mobile settings/story flows. Story action still not tested on Lumia. |
| `DesktopBirthdatePopup` — `Views/Desktop/DesktopBirthdatePopup.xaml`; `DesktopChatTtlPopup` — `DesktopChatTtlPopup.xaml`; `DesktopPersonalChatPopup` — `DesktopPersonalChatPopup.xaml`; `DesktopSessionPopup` — `DesktopSessionPopup.xaml`; `DesktopSettingsProfilePage` — `DesktopSettingsProfilePage.xaml`; `DesktopStoryResources.xaml` | No direct non-Desktop route identified by the source search, except where explicitly noted above. Keep as **Desktop-only/route audit pending**, and do not assume these pages belong in a mobile redesign without tracing navigation. |

`Views/Desktop` exact remaining files are grouped here: `DesktopArchivePopup`,
`DesktopAutoDeleteView`, `DesktopBirthdatePopup`, `DesktopBusinessBotsView`,
`DesktopBusinessChatLinkPopup`, `DesktopBusinessHoursView`,
`DesktopBusinessIntroView`, `DesktopBusinessLinksView`,
`DesktopBusinessLocationView`, `DesktopBusinessMessagesView`,
`DesktopBusinessRepliesCell`, `DesktopBusinessRepliesView`,
`DesktopBusinessView`, `DesktopChatTtlPopup`, `DesktopChooseHoursPopup`,
`DesktopDataAutoView`, `DesktopPasskeysPage`, `DesktopPersonalChatPopup`,
`DesktopPostStoryPopup`, `DesktopPowerSavingPage`, `DesktopPrivacyGiftsPage`,
`DesktopPrivacyNewChatPage`, `DesktopPrivacyShowBioPage`,
`DesktopPrivacyShowBirthdatePage`, `DesktopPrivacyShowProfileAudioPage`,
`DesktopPrivacyVoicePage`, `DesktopSessionPopup`, `DesktopSettingsProfilePage`,
`DesktopStoryCropPopup` and resource dictionary `DesktopStoryResources.xaml`.
Every listed XAML is under `Amugram/Amugram/Views/Desktop/` with the same basename;
`DesktopChatTtlPopup.xaml` code-behind contains class `TtlOption`, and
`DesktopChooseHoursPopup.xaml` contains class `DesktopBusinessHoursRange`.

## Lumia screenshots and tests already on disk

These are bounded evidence, not proof of a complete visual review:

- **Screenshot visual verified by this inventory:**
  [`device-334-after-update.png`](../../../../../Logs/device-334-after-update.png)
  shows the app at the chat list and Telegram row carrying the Amugram version;
  [`device-334-list-scroll.png`](../../../../../Logs/device-334-list-scroll.png)
  shows a scrolled chat list; [`device-332-list-scroll.png`](device-332-list-scroll.png)
  shows the story add row and list in that `.332` frame.
- **Search evidence visually viewed:** [`device-search-in-chat.png`](device-search-in-chat.png)
  shows an in-chat search toolbar over a channel; [`device-search-query.png`](device-search-query.png)
  shows a global search query/suggestions; [`device-search-scope.png`](device-search-scope.png)
  shows the global search scope control. They are separate flows. The file named
  `device-search-filters.png` is a global search suggestions frame, not evidence
  of the chat type-filter menu. `device-search-media-filter-popup.png` shows a
  message composer/keyboard in the inspected image, not the type-filter popup.
- Device interaction notes, even where no screenshot is linked here: `.323`
  chose Photo/Video and Voice/VideoNote filters and chose ChatPhoto in a channel;
  `.330` pressed the separate search button after typing; `.331` confirmed focus
  transfer/keyboard closure. Search result correctness was not assessed. See
  [README-323-SEARCH-FILTERS.md](README-323-SEARCH-FILTERS.md),
  [README-330-SEARCH-UX.md](README-330-SEARCH-UX.md) and
  [README-331-SEARCH-UX.md](README-331-SEARCH-UX.md).
- `.334` UI action entries have static tests and an integrated ARM32 package,
  but Story/poll screens were **not** opened on Lumia due to lack of safe
  disposable test data. `.333` album mutation and Premium accent flows were also
  not run on the account. `.321` Community UI was blocked by the earlier WpMirror
  `error 5`; later independent LumiaControl use enabled search checks, not a
  Community phone pass.

Package evidence index: [`BATCH_LOG.md`](BATCH_LOG.md),
[`ROADMAP.md`](ROADMAP.md), [`NEXT_ACTIONS.md`](NEXT_ACTIONS.md),
[`README-321-COMMUNITIES.md`](README-321-COMMUNITIES.md),
[`README-290-PLAYBACK.md`](README-290-PLAYBACK.md). Host/static tests listed in
those documents establish only the behaviors those focused tests cover.

## Объекты для следующего visual/redesign прохода

1. Начать с device capture и tap-path ревью на **MainPage / ChatsPage / ChatView**;
   отдельно документировать hamburger/folder/global search, in-chat search,
   composer/drawers, profile and back-stack. Текущие screenshots показывают
   только отдельные состояния списка и поиска.
2. Затем пройти **ProfilePage + tabs + Stories + Shared Media**; feature tests
   не заменяют снимки реального touch viewport, keyboard/scroll и viewer actions.
3. Пройти **SettingsPage** и все reachable `Views/Desktop` child routes;
   разделить `desktop-only` и `desktop-named-but-mobile-reused` по фактическим
   navigation callers до изменения layout.
4. Для **poll, Business, Communities, auth, payments, gifts** зафиксировать
   отдельные safe data/permission boundaries; не проводить покупку, Premium
   action, создание/изменение аккаунтных данных или отправку сообщения ради
   красивого screenshot.
5. Проверять каждый последующий редизайн на 450×800 touch viewport, мягкой
   клавиатуре, back, long text, scroll/virtualized rows и accessibility labels;
   эти пункты в текущем inventory — backlog, не результаты проверки.
