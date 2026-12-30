## Актуальный план

Пользователь исключил Mini Apps из текущего плана. Предыдущие записи об их диагностике сохранены как история. Продолжать работу над производительностью, Rich Messages и интерфейсом.

## .410 — поиск и интерфейс

Пользователь подтвердил, что поиск теперь выглядит нормально. На Lumia проверены поиск в канале и форуме в .409 и поиск общего медиа профиля в .410. Скриншоты находятся в E:/amugram/Logs/409-channel-search.png, 409-forum-search.png и 410-profile-search.png.

Пакет .410 установлен поверх приложения. Подпись и block map проверены. Store upload собран и проверен в E:/amugram/Builds/Store-410/Amugram_26.12.6229.410_arm_bundle.appxupload. Публикация не выполнялась. Добавлена проверка соответствия издателя сертификату перед Store-сборкой.

В пакет вошли разделение шрифта текста и эмодзи, слайдшоу с кнопками и индикатором страниц, корректировки контактов и просмотра фото, оптимизация кадров историй. Цель 30 FPS на реальных историях пока не измерена. Отображение конкретного слайдшоу и одиночное нажатие в просмотрщике требуют отдельной проверки на устройстве. Mini Apps исключены из текущего плана.

## .361 — приветствие и интерфейс

Стартовое локальное уведомление использует фиксированный русский или английский шаблон по выбранному языку и текущую версию пакета. Сохранены отступы лесенки и распознавание ссылок TDLib. На Lumia 640 установлена .361. Русский вариант визуально проверен, стихотворные строки помещаются, упоминание и URL отображаются ссылками. Английский вариант физически не переключался; оценка ширины на ПК укладывается в ширину пузыря. Также включены изменения .358–.360 для поиска, кнопки звука и заголовка пересылки. Их полная визуальная проверка на Lumia ещё не выполнена.

## .357 — интерфейс, ожидает проверки на Lumia

Скрыты стандартные полосы прокрутки Mini Apps с сохранением прокрутки жестами. Восстановлен базовый фон поля ввода и сбрасывается анимация смещения скрепки после записи кружка. ARM-сборка успешна, Test-MiniAppScrollbars.ps1 прошёл. Установка через WinAppDeployCmd вернула E_FAIL при копировании; на устройстве подтверждена .354. Визуальная проверка трёх исправлений на Lumia ещё не выполнена.

## .264 — проверка Lumia

Gamee дважды завершила процесс до запуска игры. Во второй попытке ETW зафиксировал код выхода 1, последний замер приложения около 360 МБ, события остановки защитой не было. Причина завершения не установлена. Alius VPN показал экран подписки примерно через 60 секунд, затем процесс исчез. @Stickers отобразился и переключил вкладку. Проверка десяти минут выполняется отдельно. Изменения окон и разрешений пока не подтвердили запуск Gamee.

Для следующей сборки добавлен числовой маркер PartitionAlloc OOM и Chromium FATAL. Он не покрывает все виды аварийного завершения. Содержимое страниц и адреса в маркер не записываются.

## .264 — исправления перед проверкой

Добавлено отслеживание дочерних окон Mini Apps и передача событий выбранному окну исходного HTTPS-сайта. Дочернее окно получает отдельный токен документа только при совпадении origin с авторизованным открывателем. Запросы локальной и loopback-сети сериализованы. Истёкшие запросы движка не сохраняют отказ. Статические проверки проверяют контракты, физическая проверка Gamee, Alius и @Stickers остаётся обязательной. Причина роста памяти пока не установлена.

## .242–.244 — проверка стабильности

На Lumia @Stickers в .242 оставался отзывчивым более 10 минут. Во всех 28 из 28 замеров процесс работал, загрузка CPU системы 11–23%. Portal показывает 0 для CPU приложения, этого недостаточно для оценки его нагрузки. В .243 пять последовательных циклов @Stickers прошли, расход после закрытия 314986496, 312938496, 316547072, 316940288 и 320622592 байт. Эти замеры не доказывают отсутствие утечки. Gamee и Alius VPN по-прежнему останавливаются защитой памяти. Исправление кнопки назад в .244 ожидает проверки. Полная цель остаётся открытой.

## .242 — проверка Lumia

Gamee и Alius VPN остановлены защитой памяти. @Stickers отобразился, вкладка эмодзи и ввод в поиск реагировали. Проверка десяти минут продолжается, стабильность пока не подтверждена. .243 ожидает проверки на устройстве, содержит журнал моста и вложенных кадров и исправление видимости панели. Цель открыта.

## .239–.240 — проверка экономного режима

.239 содержит сокращение неиспользуемых возможностей медиадвижка. Gamee на Lumia остановилась защитой памяти при повторном открытии. .240 установлена с сохранением данных. Gamee остановилась при 361631744 и 359907328 байт из 408944640. Alius VPN и @Stickers также остановлены защитой, в последних замерах 359473152 и 358072320 байт соответственно. При последовательных открытиях расход после закрытия остаётся повышенным, журналы циклов сохранены в E:/amugram/Logs/device-240-*. Полная загрузка, игра и взаимодействие не подтверждены. Сообщения и покупки не выполнялись. Цель открыта.

## .238 — экономный режим телефона
На квоте до 512 МБ отключено автоматическое воспроизведение медиа, стикеров и эмодзи в чатах. В списке чатов отключены миниатюры и анимация статуса, ручное открытие сохранено. Кеш декодированных изображений движка уменьшен с 32 до 16 МБ для устройств до 2 ГБ. Добавлена группировка узлов лёгкого снимка памяти. Сборка, подпись, блоки и обновление с сохранением данных прошли. На Lumia Gamee снова показала нехватку памяти примерно при 360 МБ. Игра не запущена. Журналы E:/amugram/Logs/device-238-gamee-*. Цель открыта.

## Передача 26 декабря — Mini Apps
Текущая цель — полноценные Telegram Mini Apps на Lumia 640 ARM32 с Chromium/Venetium. Цель не выполнена. Пользователь просит самостоятельное исправление, экономию лимитов, локальные коммиты и описание изменений в клиенте.
Установлена 26.12.6229.237 обновлением поверх .235 с сохранением данных. Подпись, блоки и preflight PASS, запуск Main.initialize.done/Conn:Ready подтверждён. Runtime E:/amugram/venetium-runtime-236. Сборка .236 прервалась на AppxSymbol из-за места на E:, частичный appx остался; 11 старых пакетов .224–.234 перенесены без удаления в C:/Users/Артём/Documents/Codex/2026-12-26/amugram-e-amugram-projects-unigrammobile-amugram/work/archived-appx. Автонумерация следующей успешной сборки дала .237. Gamee на .237 остановилась защитой при 359579648 из 408944640 байт. Новый снимок выявил только 6291456 байт/20 отображений через Chromium PlatformSharedMemoryMapper, тогда как VirtualQuery показал 121184256 байт MEM_MAPPED и 205053952 байт MEM_PRIVATE. Управляемая куча ~12,7 МБ, V8 ~8 МБ, Oilpan ~2 МБ, GPU tracked ~9 МБ, CC ~12,7 МБ; владелец остального расхода не установлен. Логи E:/amugram/Logs/device-237-gamee-{MiniAppMemory,PortStartup}.txt. Защита останавливает страницу при остатке <=1/8 квоты (~51 МБ) или прогнозе роста; это сообщение не доказывает исчерпание всей памяти Lumia. На .232 Gamee, Alius VPN и @Stickers также остановила защита. Цель открыта.
На .230 Gamee остановилась при 364732416/408944640 байт. На .231 Chromium остановился при 366075904, ручной системный WebView открыл пустой документ с 30 ошибками JS. Совместимый режим убран в .232. Старый .154 runtime в .182 также не восстановил Gamee на текущем устройстве.
Порядок действий — прочитать USER_REQUESTS_REPAIR_QUEUE.md, NEXT_ACTIONS.md, BATCH_LOG.md, DEVICE_PORTAL_DIAGNOSTICS.md. Проверить процессы сборки и установленный пакет через http://127.0.0.1:10080. Скриншоты и касания через E:/amugram/Tools/LumiaControl.ps1. Найти владельца роста MEM_PRIVATE и MEM_MAPPED; Chromium PlatformSharedMemoryMapper объяснил лишь 6 МБ. Не повторять ослабление защитного порога: в .217 Gamee дошла до ~386 МБ, игра не запустилась, замеры интерфейса запаздывали. Не повторять старые сравнения и уменьшение кешей без новой причины. После содержательного исправления проверить Gamee, Alius VPN, @Stickers, повторные открытия, 10 минут, ориентации. Не отправлять сообщения и не совершать покупки. Не считать сборку успехом. Сохранять локальный Git и RU/EN описание изменений. База версии 26.12.6229, следующий номер .238 через AutoVersion.ps1.
Предсуществующие изменения подмодуля upstream/unigram-v13.4 и __pycache__ не включать в коммит. Не удалять пользовательские данные.

# Передача в новый чат

- На `.87` проверена кнопка «вниз»: два нажатия довели историю до последнего сообщения, кнопка скрылась. Фильтр «Все чаты» на `.87` открывается обрезанным снизу; fix placement в исходниках, `Test-SearchChatTypePopupFit.ps1` PASS, требуется `.88` и Lumia retest.
- .87 установлена поверх .86; startup дошёл до Main.initialize.done и Conn:Ready.
- VideosDownloader BotInfo отображается компактным форматированным текстом без photo card, как на Android. Кнопку Start не нажимали. Доказательство: E:\amugram\Logs\device-6229.87-videos-bot.png; home/startup кадры и trace в device-6229.87-home.png и device-6229.87-startup.txt.
- Локальные Test-BotHelpDescriptionCard.ps1 и Test-VersionChangelogUserChecklist.ps1 PASS.
- Следующий номер .88, база 26.12.6229, использовать AutoVersion.
- Story event на устройстве не проверен. DNS rebinding остаётся ограничением. Prepared-message media не поддерживается. WNS, target WebM, длительные батарейные/тепловые замеры и Start tap остаются открытыми.
- .84 StoreUpload вручную прошёл identity/block map как unsigned for Store-side signing, без отправки в Store. Wrapper оставил recovery backup после source restoration conflict; нужен review.
- GitHub Actions workflow не запускался. Нужен изолированный Windows runner с pinned native inputs. x64 заблокирован текущей ARM-only FFmpeg интеграцией проекта. JIT/codeGeneration не включать.

## Текущий checkpoint .6229.89 — 2026-12-24

- .89 ARM32 собрана и установлена поверх .88 с тем же PFN. Wrapper восстановил 9 файлов. Block map PASS: bundle + 26 пакетов, 655 файлов, 5162 блока. CMS bundle/ARM PASS, local legacy signer 5EE5A43634EBAE8CF618EEE0392D25B9853717F1.
- Startup Main.initialize.done / Conn:Ready; home сохранён. WAD update и preflight успешны.
- Убран GetSupergroup wait перед ForumTopicsPage. Test-ForumViewAsTopicsRouting PASS, RU/EN changelog описывает фильтр и форум.
- ThinkPadChat header ~500 мс, темы ~3.5 с. Первый tap General оставался выбранным >3 с, повторный открыл. Исследовать строку темы и кэш. Короткий tap Flood 80 мс: список на 500 мс, ChatPage+history к 1500 мс.
- Evidence: E:\amugram\Logs\device-6229.89-{home,forum-open-500ms,forum-open-1500ms,forum-open-3500ms,topic-open-500ms,topic-open-1500ms,topic-open-3500ms,topic-open-repeat-1500ms,flood-open-500ms,flood-open-1500ms}.png и startup.
- Следующая .90, база 26.12.6229, AutoVersion. WebM target, story event/DNS, WNS, длительные батарейные/тепловые замеры, CI/x64, .84 backup review и полная Mini Apps parity остаются открытыми. Store upload не отправлялся.

## Historical checkpoint `.6229.54` — 2026-12-23

- Installed ARM32 Release `.54`, full name `SwellLobster338.Amugram_26.12.6229.54_arm__5y8gw2zkhyjkg`; next `.55`, base `26.12.6229`. Build log `E:\amugram\Logs\build-arm-miniapp-orientation-lock-6229.54.log`; build exit 0. CMS signature PASS and strict block map PASS (26 APPX / 647 records / 3010 blocks). Updated over `.53`; crashcontrol POST succeeded, GET=true; startup reached `Main.initialize.done` / `Conn:Ready` (`E:\amugram\Logs\device-6229.54-startup.txt`).
- Added Telegram `web_app_toggle_orientation_lock`. The Mini App locks the current display orientation and restores the prior `AutoRotationPreferences` on unlock, navigation, and close. Dedicated source tests and all Mini App contracts pass. Device behavior could not be exercised because the available Alius page remains blank.
- The `.54` RU/EN automatic version note lists the orientation lock and concrete checks; RU notice was opened and visually checked (`E:\amugram\Logs\device-6229.54-release-chat.png`). No message was sent.
- Alius opened from its DM via «Подключить устройство». Navigation and DOMContentLoaded succeeded; root DIV remained `464x0`, 0 children/text, 1 module script; recovery panel appeared. Frame `E:\amugram\Logs\device-6229.54-alius-result.png`; trace `E:\amugram\Logs\device-6229.54-PortStartup.txt`. Full Mini App rendering/parity remains unresolved.
- Device Portal list has no `.54` dump; `PortLastUnhandled.txt` is stale from revision 3 at `2026-12-23T01:52:47Z`, not `.54`. Artifacts: `device-6229.54-dumps.json`, `device-6229.54-PortLastUnhandled.txt`. Absence of a dump is not proof of no crash.
- No SDK/capability changed, no message/call was sent. DeviceOrientation sensor conversion remains unimplemented pending verified native axes/quaternion mapping. Next: continue compatible-runtime/mount diagnostics; keep base `26.12.6229` and next revision `.55`.
- Current official Mini App docs are Bot API 10.1. `requestChat` uses existing active ARM TDLib types/methods: `GetPreparedKeyboardButton`, `KeyboardButtonTypeRequestChat`, `KeyboardButtonSourceWebApp`, and `ShareChatWithBot`. No TDLib migration appears needed; picker constraints and event flow remain to be implemented and verified.

## Исторический checkpoint `.6229.41` — 2026-12-23

- Installed ARM32 Release `.41`, full name `SwellLobster338.Amugram_26.12.6229.41_arm__5y8gw2zkhyjkg`; manifest/counter `26.12.6229|41`; next `.42`, base remains `26.12.6229`. Build log `E:\amugram\Logs\build-arm-miniapp-bar-color-bridge-6229.41.log`; build exit 0, CMS signature PASS, strict block map PASS (26 APPX / 647 records / 3010 blocks). Installed in place over `.39`. Crashcontrol true; startup reached `Main.initialize.done` / `Conn:Ready` (`E:\amugram\Logs\device-6229.41-startup.txt`).
- `.41` handles `web_app_set_background_color`, `web_app_set_header_color`, and `web_app_set_bottom_bar_color`: strict `#RRGGBB` and theme keys, malformed input ignored, layout/settings/button backgrounds reset on navigation. `Test-MiniAppBackgroundColorBridge.ps1` 11 contracts PASS; also PASS: `Test-VersionChangelogUserChecklist.ps1`, `Test-MiniAppBridge.ps1`, `Test-MiniAppEntryTheme.ps1`, `Test-MiniAppEmptyDocumentRecoveryContract.ps1`, `Test-MiniAppModuleCapabilityProbe.ps1`, `Test-MiniAppInlineModuleExecutionProbe.ps1`.
- Alius sends all three color event types but still reaches the recovery screen. Trace `E:\amugram\Logs\device-6229.41-PortStartup.txt`: root DIV `464x0`, 4 scripts / 1 module, probe `no/not_run`, `visual_empty_confirmed`; frame `E:\amugram\Logs\device-6229.41-alius-result.png`. No `.41` dump; process PID 3192 is alive. Top/bottom bars cannot be visually verified while Mini App content fails to render. RU note frame: `E:\amugram\Logs\device-6229.41-release-chat.png`.
- `.40` MakeAppx bundling failed with `0x80070070` after E: filled. `.41` build succeeded after preserving and moving 504 generated old `.appxsym` archives (29.55 GiB) to `C:\Users\Артём\AppData\Local\AmugramBuildArchive\Symbols`.
- Mini Apps remain unresolved; module/engine support is the top blocker. Continue within the existing SDK. Venetium SDK/toolchain and phone changes remain approval-gated; do not claim Mini Apps parity.
## Исторический checkpoint `.6229.27` — 2026-12-23

- Установленная ARM32 сборка `.6229.27`, package full name `SwellLobster338.Amugram_26.12.6229.27_arm__5y8gw2zkhyjkg`. Manifest/counter `26.12.6229|27`; следующий `.28`, base не менять. Сборка прошла; CMS signatures и block map PASS для 26 APPX / 647 файлов / 3009 блоков; WAD update поверх `.26` сохранил LocalState. Crash dumps GET true. Startup `Main.initialize.done` / `Conn:Ready`.
- `.27` code recovery: после 9 s и второго такого же DOM/layout замера через 2 s, при совпадении видимого пустого root высотой ≤1 px и отсутствии контента показывается panel. Generation/origin/current HTTPS-origin guards стоят до и после каждого read. Focused watchdog, release note, bridge и version-policy tests PASS.
- Lumia Alius test: navigation success, bridge + DOMContentLoaded, root DIV `464x0`, 0 детей/текста; `visual_empty_sample=1` затем `visual_empty_confirmed`; retry panel появилась. Screenshot `E:\amugram\Logs\device-6229.27-alius-result.png`; trace `E:\amugram\Logs\device-6229.27-PortStartup.txt`.
- Tapped Retry: новая navigation success, корень снова пуст, та же панель вернулась после повторного watchdog. Screenshot `E:\amugram\Logs\device-6229.27-alius-retry.png`. Recovery UX подтверждён; Alius не рендерится, полная Mini Apps parity и причина всё ещё неизвестны. No messages sent.
- Current release RU/EN message was visible in service chat; frame `E:\amugram\Logs\device-6229.27-release-chat-bottom.png`. It correctly described `.27` behavior and that device check was pending at package build time; runtime outcome is now recorded here and in BATCH_LOG.
- Next investigate EdgeHTML WebView entry-script/mount failures; module support remains a candidate only. Never log page content/URLs. Don't install SDK/toolchains or change app capabilities without explicit user approval. Existing unrelated dirty user files remain untouched.
## Исторические checkpoints `.20`–`.24`

- `.24` историческая и заменена `.25`. Build log `E:\amugram\Logs\build-arm-miniapp-empty-document-retry-6229.24.log`; startup traces `E:\amugram\Logs\device-6229.24-startup.txt`, `E:\amugram\Logs\device-6229.24-PortStartup.txt`; frames `E:\amugram\Logs\device-6229.24-alius-first.png`, `E:\amugram\Logs\device-6229.24-alius-retry.png`, `E:\amugram\Logs\device-6229.24-alius-empty-recovery.png`. Alius remained white and watchdog retry UI did not appear.
- `.23` историческая и заменена `.24`. Build log `E:\amugram\Logs\build-arm-miniapp-safe-area-lifecycle-6229.23.log`; startup traces `E:\amugram\Logs\device-6229.23-startup.txt`, `E:\amugram\Logs\device-6229.23-PortStartup.txt`; retry frame `E:\amugram\Logs\device-6229.23-alius-retry.png`. It added safe-area/lifecycle bridge work, but Alius remained white; empty document recovery was not yet present.
- `.22` историческая и заменена `.23`. Build log `E:\amugram\Logs\build-arm-miniapp-keyboard-qr-dom-6229.22.log`; startup traces `E:\amugram\Logs\device-6229.22-startup.txt`, `E:\amugram\Logs\device-6229.22-PortStartup.txt`; frames `E:\amugram\Logs\device-6229.22-alius-connect-result.png`, `E:\amugram\Logs\device-6229.22-current.png`. Alius remained white after ContentLoading and safe-area requests; no NavigationCompleted/DOMContentLoaded/DOM/long-script evidence.
- `.21` историческая и заменена `.22`. Build log: `E:\amugram\Logs\build-arm-miniapp-long-script-diagnostic-6229.21.log`; startup traces: `E:\amugram\Logs\device-6229.21-startup.txt`, `E:\amugram\Logs\device-6229.21-PortStartup.txt`; frames `E:\amugram\Logs\device-6229.21-alius-connect-result.png`, `E:\amugram\Logs\device-6229.21-alius-retry.png`. Первый Alius переход дал NotFound, повтор дошёл до ContentLoading и navigation success, но экран был белым. 20-second ETW zero-event результат был inconclusive: `E:\amugram\Logs\device-6229.21-alius-etw-retry.json`.
- `.20` историческая ContentLoading диагностическая сборка, заменена `.21`. Build log `E:\amugram\Logs\build-arm-miniapp-content-loading-6229.20.log`; traces `E:\amugram\Logs\device-6229.20-startup.txt`, `E:\amugram\Logs\device-6229.20-PortStartup.txt`; frame `E:\amugram\Logs\device-6229.20-alius-connect-result.png`.
- `.19` и `.18` также исторические; белая страница сохранялась, а Mini App runtime/storage не подтверждены. Подробные артефакты и результаты находятся в соответствующих записях `BATCH_LOG.md`.
Цель сохранена в файле C:\Users\Артём\.codex\attachments\79db2d1b-d6a5-419f-854a-213c3f6fd02d\goal-objective.md.
Пользователь возобновил цель командой «действуй по плану». Цель активна; продолжать по очереди, начиная с Mini Apps.

Рабочая папка E:\amugram\Projects\UnigramMobile. Единственная очередь — Amugram/Tools/modern-backport/USER_REQUESTS_REPAIR_QUEUE.md; журналы NEXT_ACTIONS.md и BATCH_LOG.md в той же папке. Перечитывать перед пачкой.

Историческая запись о `.170` и профиле `.163` относится к старой серии сборок и не является текущим checkpoint. Текущая установленная ARM32 сборка — `.6229.25`, см. начало файла. Реальные звонки и тестовые сообщения не выполнять.

Приоритет пользователя — полноценные Mini Apps по Telegram Android и современному Unigram Desktop. В работе входы через бота и ссылки, авторизация TDLib, WebView и обмен событиями. Перед продолжением проверить текущий diff: агенты остановлены при переносе и могли оставить незавершённые правки. Известные направления — тема TDLib и WebView, защищённое хранилище, QR, платежи, геолокация, шаринг, режимы открытия. Проверять совместимость EdgeHTML на Windows 10 Mobile 15063. Не считать поддержку полной по статическим тестам.

Обновление TDLib HEAD собиралось отдельно в E:\amugram\tmp\td72-efc8-arm; проверить состояние процессов и лог E:\amugram\Logs\td72-efc8-arm-build.log перед повторным запуском. Не устанавливать новую версию с миграцией базы без безопасного плана восстановления.

Весь GUI должен быть цельным в стиле Amugram. Оптимизацию и нагрев Lumia измерять в конце. После пачки обновлять очередь и оба журнала, русское и английское сообщение версии. Публикацию в Store не запускать без согласования.

## Device Portal workflow
Перед диагностикой смотри DEVICE_PORTAL_DIAGNOSTICS.md. Lumia Portal здесь доступен по http://127.0.0.1:10080 через WpMirror. Инструкция содержит команды для определения установленного package full name, проверки/включения user-mode crash dumps, получения списка и скачивания dump, загрузки PortLastUnhandled/PortStartup из LocalState и запуска startup trace. После падения немедленно сохрани dump list и бинарный dump до повторного запуска. Проверяй crashcontrol GET и отмечай 4xx/501 как неподдержанный endpoint, не как пустые данные. Для снимков экрана и касаний используй LumiaControl.ps1 (WpMirror). Установка appxbundle через WinAppDeployCmd update сохраняет LocalState.

## Historical build numbering state — `.6229.31` (2026-12-23)

- At that historical checkpoint, installed ARM32 package was `26.12.6229.31`; next revision was `.32`, manifest base `26.12.6229`. This is superseded by the `.36` checkpoint at the top.
- The observed sequence `.6227.171` → `.6228.3` → `.6229.1` happened because the manifest base (third version component) changed between batches. Do not change the base for ordinary feature batches. Keep manifest, package counter, package artifact and logs in sync.
- Mini App rendering remains unresolved on `.31` and is the current priority.
## Venetium host feasibility — 2026-12-23
Upstream source review says an ARM32 Chromium 150 UWP engine is viable in principle for build 15063+, with Lumia 650 (1 GB) reported tested. It uses a custom C++/WinRT shell plus a C ABI, not UWP WebView; integrating it requires a new host and Telegram bridge translation. GPL-3.0 matches this repository's license. JIT needs restricted `codeGeneration` and interop unlock; current Amugram manifest lacks it. Build needs ~45 GB and additional tools. C: has ~212 GiB free, E: ~7 GiB; VS 17.14 ARM tools are present, Python 3.12, SDK 22621 ARM libraries, Bash, Strawberry Perl and Rustup were not found; `python` is only the Microsoft Store alias. No full engine build or device capability change was attempted. Next action is isolated setup and a no-JIT software-frame prototype before Amugram integration.

## Venetium C ABI review — 2026-12-23
- Checked upstream `venetium_w10m_capi.h` at main commit `e29ad35`. It provides engine lifecycle, profile/cache paths, memory-pressure reporting, frame copy / SwapChainPanel presentation, resize/DPI, touch/mouse/key/text/IME, tab navigation, and dialog/permission/file/clipboard callbacks.
- The current C ABI does not expose a JavaScript evaluation/injection API or Telegram `Telegram.WebApp`/`TelegramWebviewProxy` events, and it does not provide TDLib `initData`. A Telegram bridge must be implemented inside the Chromium engine or added as a secured engine API, then bound to TDLib launch authorization. `--vw-ui=shell` is a generic browser shell mode, not proof it can be embedded as a seamless Amugram Mini App surface.
- This shifts the prototype gate: first build and run a single-page software-frame host; then prove origin-scoped JS bridge injection and `initData` lifecycle; only then spend time on full feature parity. The actual engine build awaits explicit approval to install the missing toolchain, including Microsoft's SDK 22621.
## Historical continuation state — Release `.6229.31`
- Read-only Venetium review: latest v150.7871.222.79 lists a prebuilt 117 MB ARM32 APPX, not downloaded or installed; use requires interop unlock and a trusted certificate. Its public C API lacks JavaScript injection, general page messaging and Telegram initData; custom Chromium/C ABI bridge work and SDK/toolchain work remain gated. Next revision .32 continues Mini App module engine/runtime feasibility.

- `.31` ARM32 package built and installed over `.30` with LocalState retained. All 8 compatibility sources were restored byte-for-byte; CMS signature and strict block map passed (26 APPX, 647 records / 3010 blocks). Crash dump collection POST=200 and GET=true. Startup reached `Main.initialize.done` and `Conn:Ready`.
- Alius showed the retry panel, briefly showed white after retry, then returned to the panel. PortStartup contains `content_loading`, `js_errors.install=ok`, and one `web_app_set_header_color`. File size is 65,573 bytes against `StartupDiagnostics.MaxBytes=65,536`, so the bounded trace reached its limit at or around Mini App activity. Missing later NavigationCompleted, DOMContentLoaded, document-state or module-probe records do not prove those events were absent. The `.31` probe result is unverified. No messages were sent.
- The release note was checked visibly, although its post-build checklist said Lumia verification was pending at build time. Next work is Mini App module engine/runtime feasibility.
## Current checkpoint — 2026-12-23, Mini App bridges source only; next `.52`

- Installed package is still `.6229.41`; `.50` and `.51` produced no bundle. Source has guarded Mini App haptics, filtered source-chat `switch_inline_query`, and a rate-limited UWP accelerometer bridge. All 18 Mini App contracts pass. `.50` C# errors were corrected. `.51` then failed because MSBuild's copy-output target still traversed Calls; a read-only graph probe that removes only Calls from ProjectReference succeeds, preserving the explicit prebuilt DLL/WinMD and both other native refs. Logs: `E:\amugram\Logs\build-arm-miniapp-bridges-6229.50.log`, `.51.log`, and `resolve-project-refs-prebuilt-calls-excluded.log`.
- Current manifest/counter `.51`, next `.52`, base `26.12.6229`. Installed phone SDK and capabilities are unchanged.
- Next: run `.52` Release ARM32 through the verified narrow reference removal, validate package signature/block map, then install only if valid, preserve LocalState, and inspect startup trace. Alius blank rendering remains unresolved.
## Текущая сборка сокращённого движка

После .238 отключены AV1, HEVC, Dolby Vision, HLS и передача медиа внешним устройствам в `venetium-miniapp/args.gn.template`. GPU capture оставлен включённым после ошибки линковки. Повторная сборка Ninja запущена с журналом `E:/amugram/Logs/engine-minimal-retry.log`. До её успешного завершения новый runtime не установлен. В клиент добавлены замеры `open_memory` и `close_memory`. Проверка утечек требует пяти циклов на устройстве. Локальный JIT доступен через `-LocalJitProbe`, прежняя проверка .207/.208 дала WebAssembly, но Gamee не запустилась. Цель открыта.
## Mini Apps, 2026-12-27

Пакет .248 установлен обновлением с сохранением данных. Gamee оставался открытым более 600 секунд, интерфейс Dark Lords отображался, но игра оставалась на «Загрузка». После закрытия Gamee запуск Alius VPN остановлен защитой при 401 МБ, затем @Stickers также остановлен. Полная цель не достигнута.

Следующий пакет содержит диагностику результатов вызовов Telegram API, наличия авторизационного fragment и типов ошибок ресурсов вложенных кадров. Сборку запускать отдельно через Build-MiniAppStandalone.ps1, задавая новый RuntimeDirectory и RunDirectory. Проверять запуск игры, переключение приложений, пять циклов и работу в течение 10 минут на Lumia.

## .249–.253 — диагностика памяти
В .249 пять циклов @Stickers прошли. В .252 Alius показал содержимое, но защита остановила страницу при 407232512 из 408944640 байт. Источник роста не установлен. Изменение кэша D3D11 не затронуло активный путь ANGLE. В следующем пакете включён предусмотренный снимок распределения Chromium. Measure-LumiaMiniAppProcess.ps1 собирает CPU, commit и working set через Portal без изменения данных. Цель остаётся открытой.

## .253–.254 — уменьшение графических поверхностей
На .253 Alius отобразился, затем процесс исчез без записи защиты или пользовательского дампа. Снимок Chromium при 295 МБ показал malloc 10,8 МБ, V8 около 3 МБ по отдельному замеру, GPU около 10–13 МБ позднее. Общий расход дошёл до 364 МБ. Причина завершения неизвестна. Для следующей проверки масштаб поверхностей при квоте до 512 МБ снижен до 0,8, диагностика снимка выключена. Проверить ввод, ориентацию и стабильность на устройстве. Сборка отдельно. Цель открыта.

## .254 — Gamee и сетевой сброс
На Lumia Gamee оставался открыт 10 минут, около 322 МБ к концу, интерфейс показывал «Загрузка». В трассе есть сброс соединения -101 при загрузке скрипта вложенного кадра. Это возможная причина, связь с запуском игры не доказана. Следующий пакет повторяет один раз GET без тела при сбросе до получения заголовков. POST и загрузки не повторяются. Проверить фактический запуск игры, Alius и остальные критерии. Цель открыта.

## .255–.256 — Gamee с прокси
На .255 Gamee после настройки прокси загрузил интерфейс и вызовы Telegram API, затем защита остановила страницу при 400990208/408944640 байт. Запуск игры не подтверждён. Следующий пакет ограничивает рабочий кеш декодированных изображений до 8 МиБ на Windows с физической памятью до 1,5 ГиБ. Это не ограничение размера изображений. Проверить скорость повторного декодирования и стабильность на Lumia. Цель открыта.

## .256–.257 — отображённые области
На .256 Gamee вызвал getStorageValues успешно, затем защита остановила страницу при 401043456/408944640 байт. Ограничение кеша изображений проблему не устранило. Добавлена однократная диагностика крупнейших MEM_MAPPED с хешами имён, если Windows предоставляет запрос имени. Пути и содержимое не сохраняются. Цель открыта.

## .257–.258 — снимки Chromium
На .257 запрос имени отображённых областей недоступен. Gamee исчез до завершения теста, причина завершения не установлена. Убрана недоступная диагностика. Следующий пакет снимает распределение Chromium при 300 и 335 МиБ, если расход не достиг 360 МиБ, без одновременных запросов. Цель открыта.

## .258–.259 — локальная проверка JIT
На .258 Gamee завершился до второго снимка, при 368791552 байтах в последней записи. Причина завершения не установлена. Для следующего отдельного пакета включён существующий LocalJitProbe. Он временно добавляет codeGeneration и включает JIT при локальной сборке. Обычная конфигурация остаётся без JIT. Проверить WebAssembly, запуск игры и расход памяти на Lumia. Цель открыта.

## .259 — проверка Gamee через прокси

Повторный запуск на Lumia с JIT завершил клиент. В последней записи 362246144 из 408944640 байт. Пользовательского дампа для .259 в Device Portal нет. getStorageValues ответил успешно, запуск игры не подтверждён. Прокси не устранил завершение клиента. Причина завершения не установлена. Сбор дампов после проверки отключён. Обычная сборка остаётся без JIT.

## .260 — проверка Gamee на Lumia

Пакет без JIT установлен поверх .259. При повторном запуске Gamee отрисовала игровое поле, вызовы getStorageValues получили ответ. Нажатие «Игры» не дало подтверждённого перехода. Клиент затем исчез. Последняя запись 342061056 байт, перед ней 380219392 байт. Защита не записала остановку, пользовательский дамп при включённом сборе не появился. Причина завершения не установлена. Десять минут и запуск игры не подтверждены. Сбор дампов выключен.

В .260 отключены подробные снимки Chromium, снижена частота обходов адресного пространства при малом расходе. Проверки квоты сохранены. Замер CPU начат после исчезновения процесса, пригодных образцов нет. Цель открыта.

## .260 — длительная проверка и следующий пакет

На Lumia выполнены пять открытий и закрытий @Stickers. Вкладка переключается нажатием и после десяти минут. За 617 секунд один PID оставался доступен, TotalCommit изменился с 322822144 до 328519680 байт, пик 356286464. Отсутствие утечек при более длительной работе не доказано. Device Portal вернул CPUUsage=0 на всех замерах, достоверность CPU не подтверждена. Alius отобразила страницу, затем защита остановила её при приближении к лимиту. Gamee отрисовала поле, запуск игры не подтверждён. Горизонтальная ориентация не проверена.

Для следующего пакета масштаб рендеринга на малой квоте снижен с 0,8 до 0,6. Площадь поверхностей при равном размере окна уменьшается примерно на 44%, резкость может снизиться. Добавлен замер CPU процесса через GetProcessTimes, 100% означает одно занятое ядро. Исправлен выход за границы массива в отключённой по умолчанию диагностике Chromium. Проверить ввод, читаемость, память и запуск Gamee на устройстве. Цель открыта.

## .261 — Gamee и возможности JavaScript

На Lumia Gamee показала часть интерфейса. После нажатия «Игры» клиент исчез, последняя запись содержит начало восстановления памяти. Причина завершения не установлена. Пиковый TotalCommit в выборке 372645888 байт. CPU процесса в журнале составлял 123–169% одного ядра. Снижение масштаба до 0,6 не подтвердило запуск игры, изображение стало менее резким.

Журнал показывает proxy=1 wasm=0. В штатном режиме JIT отключён. V8 не поддерживает интерпретатор WebAssembly DrumBrake на ARM32, поэтому проверка с codeGeneration и JIT нужна для определения доступности WebAssembly на устройстве. Это не доказывает, что Gamee требует WebAssembly. Для локальной проверки подготовить пакет с LocalJitProbe. Цель открыта.

## .262–.263 — JIT и диагностика выхода

Локальный JIT включил WebAssembly на ARM32, что подтверждено webapp_context_proxy1_wasm1. В .263 для JIT использованы базовые уровни V8 и Liftoff, масштаб возвращён к 0,8. Gamee отрисовала поле и обработала касание с haptic-событием. Через 59 секунд защита остановила страницу при 397611008/408944640 байт после роста памяти. Запуск игры не подтверждён. Alius показала содержимое и остановлена через 75 секунд при 407519232 байтах. WebAssembly сам по себе проблему не устранил.

Сбор живого дампа отклонён политикой среды. Добавлен фильтр необработанных исключений с записью только кода и смещения в движке. В проверенных запусках запись не получена. ETW-наблюдатель получает только ID событий и числовой статус выбранного процесса, содержимое памяти не сохраняет. В повторном запуске процесс остался жив после остановки страницы защитой. Причина более ранних исчезновений процесса не установлена. Цель открыта.

## .265–.267 — результаты на Lumia

В .265 Gamee остановлена защитой при 399884288 из 408944640 байт. В .266 и .267 наблюдалось исчезновение процесса без записи остановки защитой. В .267 маркеры Chromium FATAL, PartitionAlloc OOM, V8 OOM и CRT invalid parameter остались пустыми. Причина выхода не установлена. Статус процесса сам по себе не доказывает нехватку памяти.

В .264 @Stickers работал 610 секунд в одном процессе, расход составлял примерно 279–283 МБ. Alius показал страницу подписки, затем процесс завершился. Запуск игры Gamee и полный набор проверок ориентации и переключения пока не подтверждены. Цель открыта.

## .268 — повторная проверка Gamee

Пакет установлен поверх предыдущего. Gamee завершила клиент примерно через 11 секунд после начала загрузки. Последняя запись квоты перед выходом 335851520 из 408944640 байт. ETW сообщил код выхода 1, но маркеры защиты, необработанного исключения и C++ terminate отсутствуют. Причина выхода не установлена. Запрос getStorageValues получил ответ. Полноценный запуск игры не подтверждён.

В .268 лимит кеша декодеров Blink уменьшен до 8 МиБ для компактного режима Mini Apps. Добавлена ограниченная диагностика ошибок изображений без URL. Эффект на пиковую память и стабильность пока не доказан.

## .269 — дампы и повторная проверка

Gamee снова закрыла клиент. Добавленный перехват исключений, выходящих из потоков Chromium, не оставил записи. Device Portal подтвердил включение сбора аварийных дампов, но нового дампа .269 в списке нет. После проверки сбор отключён. Запрос live dump вернул HTTP 404. Сохранённый на устройстве аварийный дамп .226 скачан в E:/amugram/Logs/crash-dumps/Amugram-226-3472.dmp. Его связь с текущим сбоем Gamee не установлена. Отладчик показал исключение 0x80004005 в SharedLibrary, полноценный стек без подходящих символов не получен. Цель открыта.

## .270–.271 — проверка Gamee

Обе версии установлены обновлением. Gamee не запустила игру, клиент вернулся на стартовый экран. В .270 добавлена обработка исключений на границах отображения XAML и доставки событий. Причина завершения этим не установлена. В .271 обновления невидимых строк чатов объединяются до восстановления списка. При проверке .271 getStorageValues ответил успешно, последняя запись расхода перед исчезновением процесса не указывает на срабатывание защиты. Проверки полного сценария остаются открытыми.

## .272–.273 — критическое давление графической памяти

На .272 два запуска Gamee завершились исчезновением процесса. В первом последний замер WDP показал 368721920 байт, во втором последняя запись клиента содержала 330399744 байта. Защита не записала аварийную остановку. Сбор дампов был включён для второго запуска, нового дампа нет, после проверки сбор отключён. Вызов getStorageValues прошёл успешно. Причина завершения не установлена.

В .273 освобождение графических ресурсов при критическом давлении передано единственному механизму VwMemory, чтобы не ставить два одинаковых освобождения в очередь. Исправление требует проверки на устройстве. Игра Gamee, повторные циклы, переключение, ориентации и десятиминутная работа остаются непроверенными.

Проверка установленной .273 показала поле Gamee и успешный обмен с Telegram API. При попытке перейти к играм процесс исчез. Последние замеры WDP 366039040 и 331538432 байта. Повторный запуск также завершился до открытия игры. Удаление дублирующего освобождения графики не устранило сбой. Цель остаётся открытой.

## .274–.275 — программный вывод и пороги очистки

На .274 с программным выводом Gamee отрисовала поле и клиент исчез до перехода к играм. Программный вывод не устранил сбой. Вернули обычный вывод. В .275 умеренное давление начинается при 75% квоты, критическое при 87,5%, принудительная сборка при 93,75%. Цель изменений — уменьшить повторное вытеснение декодированных изображений во время загрузки. Проверка .275 на устройстве ещё необходима.

На .275 Gamee показала интерфейс, затем процесс исчез до перехода к игре. Причина завершения не установлена, MiniAppFatal и MiniAppUnhandled пусты. Alius VPN загрузила экран тарифов и переключила вкладку «Установить». Через 56 секунд защита остановила страницу при 401141760/408944640 байт. Покупки не выполнялись.

@Stickers показал содержимое, переключил вкладку «Эмодзи» и оставался открытым более 10 минут. Пять последовательных открытий и закрытий прошли с одним PID. Commit процесса по циклам 280064000, 279044096, 285773824, 287281152, 287490048 байт. В последних двух циклах рост около 0,2 МБ. Скриншоты и замеры в E:/amugram/Logs/device-275-cycles. Переключение между приложениями через чат проверено, устойчивость Gamee и Alius не подтверждена. Горизонтальная ориентация физически не проверена. Цель открыта.

## .276 — нагрузка диагностики

Запись каждого события Mini Apps ранее дважды открывала и закрывала файл под общей блокировкой. В .276 четыре ограниченных журнала используют постоянные дескрипторы с прежними пределами размера. Проверки контракта и хешей наложения проходят. Исправлен устаревший контракт порога давления и обновлён хеш vw_browser.cc. Проверка на Lumia ещё необходима.

## .277
Устранена повторная блокировка mutex при инициализации журналов .276. Требуется проверка на Lumia.

Пакет .277 установлен. В двух запусках Gamee клиент исчез до запуска игры при последних записях около 355–365 МБ. Защита и обработчик исключений не записали остановку. Штатный сбор дампов был включён для повторной проверки, новых дампов нет, сбор отключён. Причина завершения не установлена. Нативный движок и чтение журналов подтверждены. Цель открыта.

## Следующий пакет — диагностика завершения
После загрузки Chromium повторно устанавливается обработчик необработанных исключений, если другой компонент его заменил. Добавлена отдельная отметка завершения CRT. Эти изменения служат диагностике и не доказывают устранение сбоя Gamee.

Пакет .278 установлен и проверен на Lumia. Gamee показала загрузочный экран, затем клиент исчез. Последняя запись 344309760/408944640 байт. Отметок CRT и необработанного исключения нет, нового дампа нет. Сбор дампов отключён. Причина завершения не установлена, запуск игры не подтверждён.

## Следующий пакет — обход адресного пространства
На .278 фоновые диагностические обходы выполняли около 4000 VirtualQuery каждые две секунды при давлении. Интервал увеличен до 10 секунд при давлении и 20 секунд обычно. Проверка квоты каждые 100 мс и немедленный критический снимок сохранены. Влияние на стабильность требует проверки.

## .279–.280
На .279 Gamee снова закрыла клиент через 17 секунд. Последняя запись 364437504/408944640, затем pressure_sent_critical. В следующем пакете критический уровень перенесён с 87,5% на 93,75%, добавлена отметка возврата из вызова. Причинная связь со сбоем пока не доказана. Полные обходы .279 сократились, но сбой остался.

## .280 — прогноз очистки
Gamee закрыла клиент через 13 секунд. Последняя запись 374890496/408944640, перед ней защита отправила срочную очистку по прогнозу роста. В следующем пакете срочная очистка разрешена только при фактической квоте 93,75%. Прогноз и аварийный предел сохранены. Причина завершения не доказана.

На .281 Gamee снова закрыла клиент примерно через 12 секунд, до критической очистки и без отметки защиты. Последний замер 353476608 байт. Понижение ранней очистки проблему не решило. Проверяется внутренний регулятор движка.

## .282 — внутренний регулятор Chromium
В исходнике vw_memory.cc обнаружен независимый фиксированный минимум критического запаса 64 МиБ. Для встроенного режима Mini Apps при квоте до 512 МиБ применён пропорциональный порог 1/16 квоты, аварийный внутренний порог 1/32. Остальные режимы не менялись. Изменённый объект и DLL собраны инкрементально. Патч venetium-miniapp-quota-pressure.patch проверен обратным применением. SHA256 движка 7314E0C862DAA993966747F3F5A9E3EC6830DC4016C86A812BCB4BFD8AA63D8D. Причинная связь со сбоем требует проверки на устройстве.

На .282 внутренние пороги изменены, Gamee всё ещё завершила клиент примерно через 16 секунд. Последняя запись 364834816 байт. Ограничение порогов не восстановило игру.

## .283 — raster и тайлы
Для встроенного режима на устройствах с ОЗУ до 1536 МиБ бюджет тайлов Chromium снижен с 64 до 24 МиБ, число raster-потоков ограничено одним. WebGL и обычный композитор сохранены. Изменённый объект vw_main и DLL собраны инкрементально. Требуется проверка на Lumia.

На .283 Gamee и Alius снова завершили клиент. В Gamee критический снимок показал 386273280 байт, heap trim 391892992 → 391987200. @Stickers отображается, вкладки работают, пять циклов сохранили PID 7000 с commit 270,21–278,26 МиБ. Затем 21 замер за 10 минут дал 274,62–277,03 МиБ и тот же PID. Логи E:/amugram/Logs/device-283-stickers-10min.json содержат CSV. Полноценная работа Gamee и Alius не подтверждена.

## .284–.285 — применение бюджета графики
На .284 Gamee снова завершила клиент примерно через 13 секунд, последняя запись 364003328/408944640 байт. Удаление полных обходов из срочного пути сбой не устранило. Найдено переопределение бюджета тайлов в MiniHost: 32 МиБ перекрывали значение 24 МиБ движка. В .285 удалён дублирующий параметр, бюджет выбирает движок. Проверка на устройстве предстоит.

## .286–.287 — диагностика отображений
На .286 Gamee снова закрыла клиент. Последний замер 337088512/408944640 байт. Снимки отображений не появились в журнале, хотя пакет содержал нужную DLL. В .287 сбор снимков перенесён с очереди UI на поток замера памяти. Полное профилирование памяти остаётся выключенным. SHA256 движка .286: 243CC54DA32DE45E37A673A7728B8EEE091AB8215472E263F91800F66D6CA11C.

## .287 — отбор замеров при быстром росте
Gamee снова закрыла клиент, последний замер 343986176/408944640 байт. Второй обход памяти не успел начаться до завершения процесса, поскольку интервал составлял 10–20 секунд. В следующем пакете два дополнительных обхода привязаны к пересечению 275 и 330 МиБ на устройствах с квотой до 512 МиБ. Обходы выполняются на рабочем потоке. Снимки не содержат адресов или данных страниц.

## .288–.289 — источник shared-memory отображений
На .288 получен снимок Gamee при 331 МиБ квоты. 46 крупных отображений занимали 44228608 байт, все были отнесены к одному RVA 34345789. Символы указали на PlatformSharedMemoryRegion::MapAt, общий для всех вызовов. В .289 сборщик записывает ограниченный кадр стека выше MapAt. Следует сопоставлять RVA с PDB именно этой сборки. Клиент Gamee на .288 завершился.

## .289–.290 — буферы GPU
На .289 Gamee завершила клиент. При 330 МиБ учтено 44228608 байт крупных отображений. Символы указали на CommandBufferProxyImpl::CreateTransferBuffer, CommandBufferStubDispatch и менеджеры discardable memory. Отображения могут дублировать одни и те же физические страницы. В .290 компактный режим уменьшает кольцо команд до 64 КиБ, блоки mapped и discardable memory до 256 КиБ. Максимальный размер отдельной передачи сохранён. Проверка на телефоне предстоит.

## .290–.291 — растеризация страниц
На .290 Gamee снова закрыла клиент. На этапе 330 МиБ учтено 34152448 байт крупных отображений против 44228608 в .289. Это сумма виртуальных отображений, включая дубли. Последний замер приложения 353427456 байт. В .291 для компактного режима отключена GPU-растеризация страниц и ускорение 2D canvas. WebGL остаётся доступен. Проверка игры и скорости необходима.

## .291 — программная растеризация
Gamee снова закрыла клиент. Последний замер 337842176/408944640 байт. Эксперимент с отключением GPU-растеризации и ускорения 2D canvas отменён. В следующем пакете добавлен ограниченный журнал первых исключений в коде движка. Первое исключение может обрабатываться штатно, поэтому само по себе не доказывает причину завершения. Проверка файлов MiniAppFatal и MiniAppUnhandled на .291 не выявила записей.

## .292–.293 — уровни компиляции V8
На .292 Gamee снова закрыла клиент. MiniAppFirstChance, MiniAppFatal и MiniAppUnhandled остались пустыми. Это не исключает завершения системой или сбоя вне движка. В .293 для компактного режима max-opt=0 оставляет обычный JS в интерпретаторе, Liftoff JIT для WebAssembly сохранён. Требуется проверка скорости и игры.

## .294 — проверка Lumia 640

Масштаб растеризации 0,65 не устранил завершение клиента на Gamee. Игра не запущена. Последний записанный замер 337920000/408944640 байт, последующая запись трассы показывает 360824832 байта. Остановка защитой не зарегистрирована. Причина завершения не установлена.

Alius отрисовал экран подписки. Запрос локальной сети отклонён, затем при переключении вкладки клиент завершился. Покупки и сообщения не выполнялись. @Stickers отрисовал экран и переключил вкладку «Эмодзи». Скриншоты и трассы находятся в E:/amugram/Logs/device-294-*.

Для следующей сборки добавлены ограниченные записи кодов первых исключений вне DLL и маркер завершения CRT. Эти записи сами по себе не доказывают причину вылета. Проверка физической ориентации и полноценного запуска Gamee остаётся открытой.

## .295 — код завершения Gamee

На .294 @Stickers работал 10 минут, 21 замер commit 262,13–263,51 МиБ, PID 2680. После этого вкладка переключилась. На .295 Gamee снова завершила клиент до запуска игры. ETW Kernel-Process зарегистрировал ExitCode=1, маркеры первых исключений, fatal и завершения CRT отсутствуют. Причина остаётся неизвестной. PortLastUnhandled относится к старой .159. Проверка XAML и системных событий нехватки ресурсов добавлена в наблюдатель.

## .296 — ранняя очистка при росте памяти

Добавлена очистка при росте не менее 8 МиБ/с после достижения 80% квоты. Граничные проверки C++ прошли. На Lumia Gamee показала фон, затем клиент завершился до запуска игры. В журнале есть pressure_sent_burst, последующая трасса показывает около 349 МБ. Причина завершения не установлена. Ранний запрос очистки не решил проблему.

## .296–.298 — повторные открытия

На .296 Gamee завершила клиент до запуска игры, Alius показал подписку и завершил клиент при переключении вкладки. @Stickers работал 10 минут, 21 замер commit 271,99–275,49 МиБ, вкладка переключилась. Пять циклов прошли в одном процессе. Дополнительные десять циклов показали рост commit после закрытия с 270,82 до 296,79 МиБ. Через минуту простоя осталось 298,2 МиБ.

В .297 сняты обработчики XAML и отсоединено дерево страницы. Десять циклов на Lumia прошли без вылета, но commit после закрытия вырос с 259,13 до 285,73 МиБ. Изменение не устранило рост. В .298 после закрытия последней вкладки дополнительно очищается кеш ресурсов Blink на потоке renderer. Проверка на устройстве предстоит. Логи циклов находятся в E:/amugram/Logs/device-296-* и device-297-*.

На .298 десять циклов @Stickers прошли в одном процессе, но commit после закрытия вырос с 258,15 до 284,76 МиБ. Очистка кеша Blink заметно не изменила рост. Gamee снова завершила клиент до запуска игры. Причина завершения и источник роста commit остаются неизвестными. Проверки Gamee и Alius остаются открытыми.

## .298 — дополнительная проверка Lumia

@Stickers отобразился и переключил вкладки. За 10 минут получен 21 замер в одном процессе, commit 264,08–268,74 МиБ. Снимок в конце подтверждает отображение страницы. Десять циклов открытия и закрытия ранее показали рост commit, поэтому отсутствие утечки не подтверждено.

Alius загрузил интерфейс и переключился на вкладку установки. До завершения десятиминутного теста клиент исчез. Последняя запись внутреннего журнала показывает 362635264 из 408944640 байт, V8 около 3 МБ. Записи о необработанном исключении пусты. Причина завершения не установлена. Доступ к локальной сети при проверке был отклонён. Журналы находятся в E:/amugram/Logs/device-298-alius-crash и device-298-stickers-10min.csv. Запуск игры Gamee и смена физической ориентации не подтверждены.

## .299–.301 — выполнение событий и давление памяти

В .299 увеличен интервал очистки при всплеске. Gamee закрыла клиент до запуска игры. В .300 принудительная очистка при кратком всплеске удалена, критическая очистка сохранена. Gamee снова закрыла клиент. Последняя внутренняя запись .300 показывает рост до 347717632 байт. Причина завершения не установлена.

В .301 вызов обработчика Telegram.WebView.receiveEvent переведён на RequestExecuteV8Function Blink. Gamee снова закрыла клиент до запуска игры. Alius показал интерфейс и запрос доступа к локальной сети, затем клиент исчез после отмены. Последняя внутренняя запись Alius — 366452736 байт. Необработанное исключение не записано. Доступ к локальной сети не предоставлялся.

На .301 @Stickers переключил вкладку и оставался открытым 10 минут. 21 замер в одном процессе показал commit 263,27–266,41 МиБ. Пять циклов прошли в одном процессе, но commit после закрытия вырос с 259,68 до 272,68 МиБ. Отсутствие накопления памяти не подтверждено. Журналы и снимки находятся в E:/amugram/Logs/device-301-*. Физическая смена ориентации и запуск игры Gamee остаются непроверенными.

## .302–.304 — жизненный цикл и проверка Lumia

В .302 принудительная сборка мусора managed-кода после закрытия не устранила рост commit. В .303 полное освобождение D3D11 после закрытия также не помогло, эксперимент отменён. Gamee и Alius продолжили завершать клиент.

В .304 убраны ложная приостановка всего движка при закрытии вкладки и срочная сборка мусора при каждом закрытии. Состояние приостановки теперь передаётся при реальных событиях приложения. Изменение проверено на Lumia 640.

Gamee дважды завершила клиент до запуска игры. ETW зарегистрировал ExitCode=1; последние журналы не содержат записи аварии или срабатывания защиты. Перед завершением последний записанный расход составил 351416320 из 408944640 байт. Причина завершения не установлена. Alius показал интерфейс, затем клиент завершился при переключении вкладки. Доступ к локальной сети отклонён, покупки и сообщения не выполнялись.

@Stickers выдержал 10 циклов в одном процессе и 10 минут непрерывной работы. В течение 10 минут commit составил 291,67–292,95 МиБ. После закрытия в циклах commit вырос с 263,75 до 289,69 МиБ, отсутствие накопления памяти не подтверждено. Запуск игры Gamee и физическая смена ориентации остаются открытыми. Журналы находятся в E:/amugram/Logs/device-304-*.

## .305 — пики квоты Gamee

На .305 Gamee снова завершила клиент до запуска игры. Последний замер квоты 353931264/408944640 байт. За 140 мс между двумя замерами расход вырос с 351797248 до 353931264 байт; перед этим был скачок с 323289088 до 351797248 байт. Журналы fatal, first-chance и unhandled пусты. Причина завершения не установлена. Данные в E:/amugram/Logs/device-305-gamee-traces.

## .306 — адресное пространство ARM32

На Lumia 640 Gamee снова завершила клиент до запуска игры. В последнем полном обходе свободно 1171030016 байт адресного пространства, крупнейший непрерывный участок 706342912 байт. Критическая фрагментация этим замером не подтверждается. Последний пик квоты 349507584/408944640 байт. Alius показал запрос локальной сети; после отмены клиент завершился. Доступ не предоставлялся. Причина завершения не установлена. Журналы находятся в E:/amugram/Logs/device-306-*.

Интервал фоновых обходов адресного пространства при повышенной нагрузке увеличен до 15 секунд. Проверки .304 на @Stickers не заменяют проверку Gamee и Alius. Физическая смена ориентации остаётся непроверенной.

## .307 — начальные события моста

Если обработчик Telegram ещё не установлен, начальные состояния viewport, theme и safe area сохраняются и повторяются с ограничением времени. Ответы на запросы и действия не повторяются. При смене документа очередь очищается.

На Lumia Gamee снова завершила клиент до запуска игры. Последний записанный пик квоты 366321664/408944640 байт. Alius показал интерфейс после отмены запроса локальной сети, затем клиент завершился при переключении вкладки.

@Stickers выдержал пять циклов в одном процессе и десять минут непрерывной работы. Commit за 10 минут составил 285,20–286,91 МиБ. После закрытия в циклах commit вырос с 271,62 до 280,79 МиБ. Отсутствие накопления памяти не подтверждено. Запуск Gamee и физическая смена ориентации остаются открытыми. Журналы находятся в E:/amugram/Logs/device-307-*.

## .308–.310 — Gamee и время жизни моста

На .308 и .309 Gamee не дошла до игры. В .309 запрос getStorageValues завершился успешно, после чего процесс исчез. Последняя запись квоты — 339894272 из 408944640 байт. Записей обработчика исключений и аварийного маркера нет. Причина завершения не установлена. Запросить системную трассировку через имеющийся ETW-скрипт не удалось из-за блокировки запуска инструмента.

На .309 Alius показал содержимое после отмены запроса локальной сети. При переключении вкладки клиент завершился. @Stickers прошёл пять циклов в одном процессе. Commit после закрытия вырос с 274,96 до 279,92 МиБ, отсутствие накопления памяти пока не подтверждено. Замер непрерывной работы выполняется отдельно. Физическая смена ориентации не проверена.

В .310 обработчики моста используют объект с обнуляемым указателем при отзыве документа. Сохранённые страницей функции больше не обращаются к уничтоженному наблюдателю. Это исправляет риск времени жизни объекта. Связь с вылетом Gamee требует проверки на устройстве.

## .310–.311 — проверка моста и ранняя очистка

На .310 Gamee снова завершила клиент до запуска игры. Последний замер квоты 342913024 байт, аварийные маркеры пусты. Исправление времени жизни обработчиков не устранило наблюдаемый вылет.

На .309 @Stickers оставался открытым десять минут. 21 замер commit дал 281,52–283,61 МиБ, PID не менялся. Экран в конце проверки показывал интерфейс.

В .311 для квоты до 512 МиБ очистка кэшей запрашивается примерно с 67%, критическая очистка с 80%, срочная сборка мусора с 90%. Это эксперимент для быстрого роста расхода. Влияние на плавность и запуск Gamee требует проверки на устройстве.

На .311 Gamee показала фон загрузки и завершила клиент до запуска игры. Последняя запись квоты 364134400 из 408944640 байт, критическая очистка была запрошена. Аварийный маркер отсутствует. Alius показал интерфейс и вкладку установки, затем клиент завершился при возврате на главную вкладку. @Stickers прошёл пять циклов в одном процессе. Замер десяти минут выполняется отдельно. Переключение между разными Mini Apps и физическая ориентация остаются непроверенными.

## .312–.313 — системный WebView и нагрузка диагностики

На .312 системный WebView открыл Gamee, но корневой элемент остался скрыт, зарегистрированы ошибки JavaScript. Игра не запустилась. Эксперимент отменён в .313, Venetium снова основной обработчик Gamee.

В .313 обход адресного пространства и передача его сводки движку отложены на 30 секунд и не выполняются при высокой нагрузке на малую квоту. Частые короткие замеры квоты и запросы очистки сохранены. Автоматическое закрытие legacy WebView по признаку скрытого корневого элемента удалено. Эффект на Gamee требует физической проверки.

На .311 @Stickers выдержал десять минут в одном процессе, commit 277,39–280,45 МиБ. Alius отображал вкладку установки, но возврат на главную завершил клиент. Журналы находятся в E:/amugram/Logs/device-311-* и device-312-*.

На .313 Gamee повторно завершила клиент до запуска игры. Alius отобразил интерфейс и вкладку установки, затем клиент завершился при возврате. Последняя квота Gamee 366866432/408944640, Alius 359723008/408944640. Штатный сбор аварийных дампов включён через Device Portal для .313, но нового дампа после Gamee нет. Причина завершения не установлена. Журналы E:/amugram/Logs/device-313-dump-gamee-traces и device-313-alius-traces.


## .314
На малых квотах запрос сборки мусора перенесён с 90% на 80%. На Lumia Gamee снова завершила клиент до игры. Запрос отправлен до последнего скачка, последняя запись 355397632/408944640. Причина завершения не установлена. Журналы device-314-gamee-traces.

## .315–.316
На .315 диагностический снимок показал крупные отображения из GPU transfer buffers и discardable shared memory. Символы сопоставлены с совпадающей ARM DLL и PDB. Снимки включались только в диагностической сборке .315 и выключены в .316. В .316 уменьшены кольца команд GPU и блоки небольших загрузок до 256 КиБ. Два файла Chromium пересобраны инкрементально.
На .316 Gamee завершила клиент до игры, последняя запись квоты 349454336/408944640. Alius показал вкладки установки и главную после возврата, затем успешно закрылся. @Stickers прошёл пять циклов с PID 3100 и 10 минут непрерывной работы. Commit в течение 10 минут 307,07–308,13 МиБ, CPU в замерах 0%. После пяти закрытий commit вырос с 295,81 до 305,80 МиБ, отсутствие накопления не подтверждено. Журналы E:/amugram/Logs/device-316-*. Ориентация и запуск игры не проверены.


## .317
Добавлена классификация первых исключений вне DLL движка. Журнал хранит тип области, индекс известного модуля и относительное смещение, без абсолютных адресов. Первое исключение может обрабатываться штатно. Исправлена загрузка файлов штатного сборщика дампов через Invoke-WebRequest.
На .317 Gamee снова закрылась до игры. После включения сбора WDP новый дамп отсутствовал, журналы исключений пусты. Последняя квота 364351488/408944640, getStorageValues успешно завершён. Причина завершения не установлена. Журналы device-317-gamee-traces.


## .318
На Lumia снижение масштаба рендера с 0,65 до 0,5 не предотвратило завершение клиента при открытии Gamee. Последняя квота 366325760/408944640, getStorageValues завершён успешно. Дамп и запись исключения отсутствуют. Причина не установлена. Журналы device-318-gamee-traces. Масштаб следует вернуть ради качества изображения.

## .319–.322
На .319 @Stickers прошёл пять циклов с PID 7888 и более 10 минут непрерывной работы. Commit после закрытий вырос с 266,28 до 277,71 МиБ, затем за 21 замер составил 279,32–280,07 МиБ, CPU в замерах 0%. Отсутствие накопления за циклы не подтверждено. Gamee и Alius завершили клиент.
В .321 восстановлен масштаб экрана для чёткого текста и графики. Gamee завершила клиент до игры при последнем записанном пике 358195200/408944640. Явный выход и исключения не записаны.
В .322 проведён диагностический запуск с --disable-webgl. Gamee снова завершила клиент, последний пик 360804352/408944640. Это не доказывает причину завершения. В следующей сборке WebGL восстановлен. Включено наблюдение задач и CPU --vw-diagnostics с записью только числовых метрик. Порт считает CPU за 10 секунд, наблюдатель проверяет задачи каждые 0,5 секунды. Полный сетевой журнал не включён.
Журналы находятся в E:/amugram/Logs/device-319-*, device-321-* и device-322-*. Ориентация и запуск игры не подтверждены.

## .323 — наблюдение завершения
На Lumia Gamee показала фон и завершила клиент до запуска игры. Последний записанный максимум квоты 352145408/408944640 байт. V8 в раннем снимке занимал около 8–12 МиБ, WebGL включён, масштаб экрана штатный. Маркеры исключения и перехваченного выхода отсутствуют. Причина не установлена. Журналы E:/amugram/Logs/device-323-gamee-traces. WER API на данном Device Portal вернул 404. Установленный отдельный Venetium POC использует другую версию движка и не даёт контролируемого сравнения. Проверки интеграции и политики памяти прошли.

## Сбор дампов .323
Device Portal вернул CrashDumpEnabled=false для установленного пакета .323. Сбор включён только для этого пакета через POST /api/debug/dump/usermode/crashcontrol. Повторный запуск Gamee завершил клиент, дамп в списке не появился. После повторного запуска клиента список по-прежнему пуст. Сбор оставлен включённым для следующего сбоя. Это не устанавливает причину завершения.

Microsoft указывает VS2017 для Windows 10 Mobile, установлен только VS2022. См. https://learn.microsoft.com/en-us/visualstudio/releases/2019/compatibility и https://learn.microsoft.com/en-us/windows/uwp/debug-test-perf/device-portal-api-core#dump-collection . Для нативной отладки требуется проверить подключение VS2017 к разблокированному устройству. Дамп при внешнем завершении не гарантирован.

## VS2017 USB debugging attempt
VS2017 15.9 установлен в E:/amugram/VS2017Community. Два выбора «Устройство» в диалоге отладки установленного пакета приводили к зависанию VS при запуске удалённого отладчика. Lumia оставалась доступной через Device Portal и WinAppDeployCmd list. Отладчик не подключился. Журнал E:/amugram/Logs/VS2017-Lumia-ActivityLog.xml не содержит подтверждённой причины зависания. Дамп Gamee не получен. Не менять реестр телефона. Сбор дампов .323 оставлен включённым.

## Проверка предложений Gemini по дампам
Страница HLK Manual Test - IPoverUSB описывает инженерную среду с TShell, engineering IP Over USB и пример Lumia 920. Она не подтверждает наличие VSDebugger на розничной Lumia 640. На ПК ipoverusbenum.exe в каталогах SDK не найден; netstat не показал слушателей 127.0.0.1 на 4016, 4022, 8888, 8878.

Microsoft указывает для GET /api/debug/dump/usermode/live семейства Desktop и IoT. Для Mobile документирован сбор аварийных дампов sideloaded-приложений, ограниченный Insider. Для .323 включение подтверждено, после воспроизведения новых дампов нет. Существующий VEH движка записывает выбранные первые исключения и RVA, но не полный стек. Пустой журнал не доказывает принудительное завершение ядром. Новая сборка не выполнялась.

Источники https://learn.microsoft.com/en-us/windows-hardware/test/hlk/testref/9f6c982b-3b43-495c-b69f-7ef5c2b3fe85 и https://learn.microsoft.com/en-us/windows/uwp/debug-test-perf/device-portal-api-core#dump-collection .

### .324 — диагностика исключений хоста
Диагностическая сборка сохраняет текущий Venetium runtime-323. Перед запуском Mini App хост регистрирует VEH с приоритетом 1 и создаёт LocalState/MiniAppNativeException.txt. Запись содержит код первого шанса, PC/LR/SP, 24 слова прерванного стека и доступные адреса кадров обработчика с привязкой к известным модулям. Кадры обработчика могут включать диспетчер исключений. Запись первого шанса не означает фатальное исключение. Отсутствие записи не доказывает завершение системой, поскольку fast-fail и некоторые виды завершения обходят VEH. Для анализа RVA нужны соответствующие бинарнику PDB. Выгрузка поддерживается Get-DeviceCrashEvidence.ps1 и Get-MiniAppDeviceTrace.ps1.

Проверка .324 на Lumia 640. Пакет установлен через update, идентификатор семейства сохранён. Gamee закрыл клиент. MiniAppNativeException.txt содержит только veh_installed. Последняя запись MiniAppTrace: pressure code=2, usage=338726912, limit=408944640, elapsed_ms=7719. Высокая отметка в журнале памяти 340234240 байт. Записанного исключения нет. Это не доказывает принудительное завершение системой или отсутствие исключения. Fast-fail, порядок регистрации других VEH и сбой записи остаются возможными. Журналы на ПК в E:/amugram/Logs/device-324-gamee-traces.

### .325 — системная память
В фоновом наблюдателе при росте квоты с шагом 4 МиБ записывается GlobalMemoryStatusEx. Поля отражают доступную физическую память системы и виртуальное пространство процесса. Они не показывают размер крупнейшего свободного региона и не устанавливают причину завершения. Существующий обход регионов отложен на первые 30 секунд и не запускается при высокой квоте. На .324 перечисление Device Portal подтвердило наличие Microsoft-Windows-Kernel-Process и Microsoft-Windows-DxgKrnl, отсутствие Microsoft-Windows-Resource-Manager в списке зарегистрированных провайдеров.

На .325 Gamee снова закрыла клиент через 11 секунд после начала. Последний системный замер: virtual_available=1174347776, physical_available=196911104, physical_total=949882880, usage=349360128, limit=408944640. VEH записал только установку. Системный OOM и исчерпание виртуального пространства в момент замера не подтверждены. Причина завершения неизвестна.

### .326 — проверка влияния очистки
При малой квоте критическая очистка с освобождением графических ресурсов теперь запрашивается с 90% вместо 80%, срочная сборка мусора с 95% вместо 80%. Обычные уведомления и аварийный предел сохранены. Изменение проверяет гипотезу о влиянии ранней очистки на запуск страницы. Требуется проверка на Lumia.

На .326 Gamee завершила клиент до критической очистки и срочного GC. Alius также завершил клиент, последний замер 357654528/408944640, VEH без записи исключения. @Stickers показал вкладки, пять циклов открытия и закрытия прошли, экран оставался открыт спустя 10 минут. Во время длительного сеанса журнал не удалось прочитать через Device Portal до остановки клиента. После остановки журналы выгружены в E:/amugram/Logs/device-326-stickers-tenmin-traces. CPU в этом сеансе не записан, поскольку выборка ошибочно зависела от обхода адресного пространства. В .327 выборка CPU вынесена в периодический таймер. Для Gamee проверяется существующий системный WebView, остальные боты используют Venetium. Добавлена доставка событий через TelegramGameProxy, когда Telegram.WebView отсутствует. Это эксперимент до проверки запуска игры.

На .327 Gamee через системный WebView завершила навигацию без ошибки, но содержимое осталось чёрным. Записано 31 JS-исключение, включая 4 ReferenceError. Игра не запущена. Пробный маршрут удалён в .328, Venetium снова основной. Журнал E:/amugram/Logs/device-327-startup.txt.

### .328–.329 — результаты и исправление гонки
На .328 @Stickers показал содержимое в пяти циклах и оставался открытым более десяти минут. CPU записан в MiniAppLifecycle.txt, около 17–21% одного ядра. Снимки close_memory растут примерно с 291,5 до 304,1 млн байт и снимаются до завершения асинхронного закрытия. Отсутствие утечки не подтверждено. Gamee закрыла клиент. Сбор дампов для .328 включался, после повторного запуска список пуст, затем сбор выключен. Журналы E:/amugram/Logs/device-328-*.
В .329 передача событий использует диспетчер EngineHost, устраняя конкурентное чтение и присваивание WinRT-объекта при повторном открытии. Опрос статуса нативного рендера ограничен 20 Гц. Копирование кадров резервного рендера остаётся покадровым. Связь гонки с падением Gamee пока не доказана. Исправлен устаревший тест жизненного цикла, проверяющий resume на открытии вкладки.

### .329 — проверка Gamee и ETW
Пакет установлен обновлением, проверка блоков пройдена. Gamee снова закрыла клиент до запуска игры. Последний системный замер usage=361922560, limit=408944640, virtual_available=1172197376, physical_available=183971840. VEH не записал исключение. Журналы находятся в E:/amugram/Logs/device-329-gamee-traces. Эти замеры не устанавливают причину завершения.
Документация Device Portal описывает ETW WebSocket и перечисление провайдеров для Windows Mobile. Провайдер Microsoft-Windows-Kernel-Process присутствует в списке устройства, но событие ProcessStop с ExitCode ещё не получено. USB-адрес порта 10080 браузер отклонил с ERR_UNSAFE_PORT; попытка работы с сетевым интерфейсом была прервана обнаружением пользовательского ввода. Код 0xC0000194 в SDK означает STATUS_POSSIBLE_DEADLOCK. Значение ExitCode само по себе не доказывает источник завершения.

### .329 — ETW ProcessStop Gamee
Device Portal Realtime ETW: Amugram.exe PID 6808, Microsoft-Windows-Kernel-Process ID 2 ProcessStop, exitcode=1 (0x00000001), commitpeak=343224320. Код не устанавливает инициатора завершения. Провайдер отключён после записи. Результат E:/amugram/Logs/device-329-gamee-processstop.json.


### .330 — диагностика вызовов завершения
Добавлен ограниченный перехват статических импортов ExitProcess и TerminateProcess в venetium_engine.dll. В MiniAppProcessExit.txt записываются результат установки, код 1 и доступные кадры Module+RVA. Динамические вызовы и внутренние пути CRT не покрываются. ARM UWP link-probe и контрактные тесты пройдены. Проверка на Lumia ожидается. Chromium не пересобирается.


### .330 — результат перехвата на Lumia
Gamee снова закрыла клиент. MiniAppProcessExit.txt содержит iat_install matched=2 patched=2 failed=0 error=0 и не содержит вызовов ExitProcess/TerminateProcess с кодом 1. Перехват статических импортов движка установлен, но не охватывает CRT, динамические вызовы, другие модули и внешнее завершение. Последний замер usage=341192704/408944640, physical_available=219656192. MiniAppFatal и MiniAppUnhandled без новых записей. Журналы E:/amugram/Logs/device-330-gamee-traces. Установлено обновлением с сохранением данных.


### .331 — управляемые пути выхода
Добавлены фиксированные маркеры перед четырьмя вызовами Application.Current.Exit. .330 перехватила оба статических импорта движка, вызовов с кодом 1 не записано. Повторный запуск .330 с AppModel-Runtime в Device Portal не показал событий в интерфейсе. Проверка .331 на Lumia ожидается.


### .332 — проверка обработчика InvalidParameter
В исходниках Windows Chromium найден обработчик InvalidParameter с __debugbreak и _exit(1). Добавлен маркер 6 перед остановкой, патч venetium-invalid-parameter-marker.patch. Сборка движка инкрементальная, DLL и экспорт проверены, runtime-323 сохранён. runtime-332 находится в E:/amugram/venetium-runtime-332. Символы соответствующей DLL в out/w10m-miniapp. Причина Gamee пока не доказана. .331 повторно закрылась, маркеров управляемого выхода нет.


### .334 — ранняя запись перехвата выхода
Хост .334 собран с runtime-323 и установлен обновлением на Lumia 640. Gamee закрыла клиент. Оба статических импорта движка установлены (matched=2, patched=2), записей входа в перехватчик нет. Запись входа теперь сбрасывается до обхода стека. Перехват не охватывает динамические вызовы, внутренний CRT и внешнее завершение. PDB текущего out/w10m-miniapp соответствует .332 и не подходит к runtime-323 (GUID 9FCF532C-1EB2-81BF-4C4C-44205044422E, age 1). RVA и точная строка не получены. Логи E:/amugram/Logs/device-334-gamee-traces.

### .336 — перехват завершения в движке и ANGLE
Хост .336 установлен обновлением на Lumia 640. Gamee закрыла клиент. Перехваты ExitProcess/TerminateProcess успешно установлены в venetium_engine.dll, libEGL.dll и libGLESv2.dll. Записей вызова с любым кодом нет. Это не устанавливает источник завершения. Логи E:/amugram/Logs/device-336-gamee-traces.
Использован готовый runtime-332. GUID и age DLL совпадают с PDB в E:/amugram/symbols/venetium-332. Resolve-MiniAppExitStack.ps1 проверяет соответствие и символизирует RVA из журнала. Проверен на контрольном адресе, реальный стек пока не получен. Для выхода в другом модуле или извне перехват IAT этих DLL недостаточен.

### .337 — диагностика CRT/NT и жизненного цикла UWP
Хост .337 собран инкрементально с готовым runtime-332 и установлен обновлением без удаления данных. В IAT движка и ANGLE добавлены именованные импорты exit, _exit, abort, NtTerminateProcess и RtlExitUserProcess. Вход фиксируется с FlushFileBuffers, затем сохраняются кадры Module+RVA и до 32 слов рядом с локальной переменной stack_anchor. Это приблизительная область стека, не сохранённый регистр SP. Поддерживаемый UWP SDK не предоставил RtlCaptureContext и GetModuleHandleExW. Внутренние вызовы системного CRT, динамический поиск, прямой вход NtTerminateProcess, Amugram.exe и TDLib не охвачены. Код системных DLL не изменялся.

В C# добавлены записи CoreApplication.Suspending, EnteredBackground, CoreWindow.Closed, Application.UnhandledException и TaskScheduler.UnobservedTaskException с синхронным Flush(true) в MiniAppAppLifecycle.txt. Новых событий в полученном журнале нет. Нельзя заключить, что процесс завершился штатно.

На Lumia 640 открылись доска и каталог Gamee. После нажатия «Играть» клиент исчез. В MiniAppCycles.txt зафиксирован outcome reason=11 (GuardHardFloor) при usage=412942336 и limit=408944640, в MiniAppTrace.txt перед остановкой страницы записаны guard и view_stop. Перехваченных выходов в MiniAppProcessExit.txt нет, RVA для сопоставления с PDB не получены. Это подтверждает срабатывание защиты страницы, но не устанавливает причину завершения процесса. Логи E:/amugram/Logs/device-337-gamee-play-traces. Успешная длительная работа игры не подтверждена.

### .338 — проверка расширенного перехвата на Lumia
Пакет установлен обновлением. Добавлен перехват импортов собственного Amugram.Venetium.dll с сохранением оригиналов. На устройстве host_dll matched=1 patched=1 failed=0, движок и ANGLE также установлены успешно. Стартовый маркер App.Constructor и события EnteredBackground, Suspending записались в MiniAppAppLifecycle.txt. После закрытия Gamee через подтверждение и остановки приложения через Device Portal журналы стали доступны для чтения.

Gamee показала доску, каталог, экран запуска Big Dig и экран игры TAP TO START. Сессия закрыта вручную после примерно 283 секунд. В исходе reason=0, при закрытии usage=352108544, после освобождения ресурсов 261746688. Вызовов перехваченных функций выхода нет, RVA для PDB нет. Десять минут и пять циклов этим прогоном не подтверждены. Логи E:/amugram/Logs/device-338-stopped-traces. Прямой вход NtTerminateProcess в ntdll и внутренний CRT не перехватываются, Amugram.exe и TDLib не инструментированы. Код системных DLL не изменялся.

Дополнительная проверка .338 на Lumia 640. Экран Big Dig «TAP TO START» оставался открытым 10 минут. Игра в раунде не запускалась, чтобы не менять данные. WDP вернул один PID во всех 11 замерах, commit 341692416–360120320 байт. CPUUsage во всех снимках равен нулю, достоверность этой метрики не подтверждена. Снимки и замеры E:/amugram/Logs/device-338-gamee-stability.jsonl и device-338-stability-*.png.
Пять последовательных открытий и закрытий доски Gamee прошли без исчезновения клиента. Все пять outcome reason=0. Замеры open_memory в последних пяти циклах выросли с 153300992 до 251973632 байт, close_memory сняты до завершения освобождения ресурсов. Отсутствие накопления памяти пока не подтверждено. Журналы E:/amugram/Logs/device-338-stability-traces. После теста приложение остановлено через Device Portal для чтения журналов.

### .339–.340 — диагностика завершения и проверка Lumia

Добавлен ARM32 leaf-помощник для чтения SP. Диагностическая запись сохраняет до 32 слов стека с проверкой доступности памяти, а также кадры Module+RVA. На Lumia контрольная запись D подтвердила SP и 32 слова. Адреса кадров собственного хоста успешно сопоставлены с его символами.

В .340 дополнительно проверены импорты Telegram.Td.dll и Amugram.dll. На устройстве TDLib: matched=1, patched=1, это импорт abort. У Amugram.dll подходящих импортов нет. Amugram.exe содержит только загрузочный код и не имеет перечисленных импортов завершения. Прямые динамические вызовы, внутренний CRT и вход ntdll этим перехватом не покрыты. Системные DLL не изменялись. События UWP пишутся синхронно в MiniAppAppLifecycle.txt.

После обновления .340 первый запуск Gamee дважды остановился по защите страницы (reason=11, usage до 406876160 при limit=408944640). После нового запуска приложения открылись доска, каталог и экран Big Dig TAP TO START. Закрытие страницы штатное, reason=0, usage=332533760. Раунд не запускался. Перехваченных вызовов завершения и RVA движка нет, поэтому сопоставление с PDB .332 не выполнено. Причина прежнего завершения процесса остаётся неизвестной. Логи E:/amugram/Logs/device-340-gamee-traces и E:/amugram/Logs/device-340-fresh-traces. Скриншоты E:/amugram/Logs/device-340-*.png.

### .341 — наблюдение импортов CRT

В процессе приложения найден образ ucrtbase по фактическому адресу импорта CRT из приложения. Диагностика меняет только записи IAT, исполняемый код системных DLL остаётся нетронутым. На Lumia ucrtbase: matched=2, patched=2, failed=0. Вызовов перехваченных функций не записано. Прямой вход NtTerminateProcess не наблюдается этим способом. Документированного интерфейса UWP для такого наблюдения без подключённого отладчика не найдено.

После обновления первый запуск Gamee остановлен защитой страницы (reason=11, usage=400744448, limit=408944640). После перезапуска клиента доска, каталог и Big Dig TAP TO START отобразились. Закрытие страницы reason=0, usage=342953984. Раунд не запускался. Прежнее завершение процесса с кодом 1 не воспроизведено. RVA движка не получены. Логи E:/amugram/Logs/device-341-gamee-traces и E:/amugram/Logs/device-341-fresh-traces.

DLL в symbols/venetium-332 и runtime-332 совпадают по SHA-256, GUID и age PDB совпадают с DLL. Проверка символизации на искусственном адресе дала имя без строки исходника, поэтому точная привязка строк требует дополнительной проверки инструментом DIA.
Для символизации добавлен DiaRva и сборочный скрипт Build-DiaRva.ps1. Resolve-MiniAppExitStack.ps1 проверяет SHA-256 runtime и использует DIA с проверкой GUID/age. Самопроверка Test-DiaRva.ps1 прошла на искусственном RVA 0x04B3AA7A с результатом exit_or_terminate_process, exit.cpp:128. Это проверка инструмента, данный RVA не получен при падении Gamee. Адреса возврата при обработке журнала корректируются с учётом Thumb.

### .341 — пять циклов Gamee

Пять последовательных открытий доски Gamee и закрытий через подтверждение прошли с PID 4416. Последние пять outcome имеют reason=0. Замеры WDP через 12 секунд после закрытия дали commit 212705280, 232185856, 231456768, 235573248 и 233648128 байт. На открытой доске 278622208–304545792 байт. После второго цикла закрытые значения близки друг к другу, длительная утечка этим коротким тестом не исключена. CPUUsage во всех снимках 0, достоверность метрики не подтверждена. Вызовов перехваченных функций выхода нет. Данные E:/amugram/Logs/device-341-series-commit.csv и device-341-series-traces. Игровые раунды и действия с наградами не выполнялись.
Непрерывная проверка .341 на экране Big Dig TAP TO START длилась 612 секунд. Все 11 замеров WDP показали PID 5672, commit 334336000–352362496 байт, VirtualSize максимум 1164976128 байт. Экран в конце оставался видимым. После ручного закрытия reason=0. CPUUsage во всех замерах 0, достоверность не подтверждена. Раунд не запускался. Перехваченных выходов нет. E:/amugram/Logs/device-341-gamee-stability.jsonl, device-341-stability-game-start.png и device-341-stability-game-end.png.

### .343–.346 — Gamee на Lumia 640

В .343–.346 реальное открытие Gamee по-прежнему останавливалось защитой хоста до запуска раунда. В .345 AppMemoryUsage достиг 409763840 при квоте 408944640 байт. В .346 WDP зафиксировал sampled TotalCommit до 407162880 байт, хост остановился при 406032384. Метрики снимаются независимо и не обязаны совпадать по времени. V8 занимал около 10 МиБ, наблюдался рост private и mapped регионов. Причина конкретных выделений пока не установлена.

Хост освобождает скрытые списки и кэши на телефоне, приостанавливает анимации, пишет типы WebApp-событий без полезной нагрузки и снимки типов выделений. Порог восстановления 24 МиБ, подтверждённая остановка при 4 МиБ, немедленная при 2 МиБ. В .346 отключена подробная телеметрия движка, уменьшены бюджеты кэшей. Полная работа Gamee не подтверждена. Экспериментальный маршрут системного WebView из .347 не устанавливался и удалён из исходников по указанию пользователя. Chromium не пересобирался.

Для следующей сборки .348 скрытый master отключается от визуального дерева с восстановлением при возврате. Диагностическая предзагрузка DLL и IAT-патчи отключены по умолчанию. Хост передаёт Venetium снимок квоты уже при 2/3 использования и на высоких порогах. Экономия и работа Gamee требуют проверки на устройстве.

В .348 и .349 Gamee снова остановлен до раунда. В .348 AppMemoryUsage достиг 419655680, в .349 защита сработала при 405975040 байт и запасе 2969600. WDP sampled TotalCommit в .349 достиг 421400576 байт. В .349 подтверждено событие отключения master; managed heap около 13 МБ. Включена политика Chromium low-end-device-mode. Полноценная работа пока не подтверждена.

### .350–.354 — Gamee на Lumia 640

В .350 и .351 загрузку останавливал хост. В .350 при остановке private commit составлял 378527744 байт, shared commit — 33873920 байт. Свободной физической памяти системы было около 300 МБ. Снимок .351 не выявил одного крупного владельца. Возврат прежних настроек кэша в .352 сам по себе остановку не устранил.

В .353 порог квоты переведён в режим наблюдения. ОС оставила процесс работающим при кратком превышении отчётной квоты. Открылись доска и каталог Gamee, Big Dig запустилась и завершила раунд со счётом 10. Экран результата оставался видимым через десять минут. Пять циклов открытия и закрытия прошли с одним PID. @Stickers открылся, вкладка «Эмодзи» реагировала. Чат Alius открыт, настройка не запускалась, поскольку бот сообщает об автоматической активации пробного периода.

В .354 JIT включён в исходниках хоста, подробный журнал движка отключён. На Lumia снова запущен раунд Big Dig, результат оставался видимым более десяти минут. Пять циклов прошли с reason=0, значения AppMemoryUsage при закрытии составили 383860736, 377667584, 379445248, 384565248 и 381534208 байт. WDP в длительном прогоне показал максимум TotalCommit 477622272 байт, AppMemoryReport сообщил пик PrivateCommitUsage 441479168 байт. Это разные метрики. Данные не доказывают отсутствие всех утечек или гарантированное выживание при любой нагрузке.

В .354 @Stickers загрузился и переключение вкладки было доступно. BridgeTrace подтвердил успешные getStorageValues в Gamee. Проверка физической горизонтальной ориентации и запуск Alius без изменения пользовательских данных остаются неподтверждёнными. Журналы находятся в E:/amugram/Logs/device-354-traces, замеры — в device-354-commit.jsonl и device-354-cycles-commit.jsonl. Chromium не пересобирался, системный WebView не использовался.
Проверка триггера .350 — `reason=11` соответствует `GuardHardFloor`. `ReportMemoryPressure` устанавливал `memoryPressureFailure` и вызывал `Fail`, после чего `NativeStartupFailed` показывал `MiniAppMemoryLimit`. RVA не потребовался, так как остановку инициировал хост. В .354 пороги сохраняют запросы очистки, а остановка заменена наблюдением. В окне запуска раунда 18:11:20–18:12:10 UTC WDP записал 24 замера, максимум TotalCommit 477622272 байт. Квота AppMemoryUsage составляла 408944640 байт, это другая метрика. `PortStartup.txt` подтвердил отключение и восстановление master, журнал также содержит попытки очистки кэшей.
## .365 — compact bot action and resource measurements

- Installed 26.12.6229.365 on Lumia 640 ARM32. The bot action remains in the composer, with a compact badge on narrow screens and an accessible name and tooltip. The wave remains at the bottom.
- .363 device measurements are in E:/amugram/Logs/363-chatlist-idle.csv, 363-gamee-close.csv and 363-gamee-closed.csv. Chat list settled at 0–6% CPU and ~141 MiB commit. Gamee reached ~385 MiB commit, then ~286 MiB after closing. The remaining ~129 MiB above pre-open commit was not attributed to a specific allocator.
- Reduced redundant emoji visibility scans and requested engine pressure/heap trimming after closing tabs. Windows heap trimming does not guarantee Chromium allocator decommit. Per-thread CPU profiling on 15063 remains unresolved.
- Build logs are in E:/amugram/Logs/build-363-msbuild.log and build-365-msbuild.log. .364 was built for the intermediate layout and was not deployed.
## .373 — bot introduction and hit area

- Installed .373 on Lumia 640. VideosDownloader and Gamee showed the centered introduction card; the former displayed its photo. Start Bot has the wave.
- The compact bot button sits closer to the attachment button. Its translation now applies to the whole control, including its hit area. Tapping the visible badge opened Gamee without sending a message.
- The bot animation is currently represented by its thumbnail. The card width is updated on ContentPanel size changes.
- Build log E:/amugram/Logs/build-373-msbuild.log. Device screenshots E:/amugram/Logs/373-bot-card.png and 373-gamee.png.
## .385 — Emoji and Rich Messages

- Added 64 Unicode 15–17 emoji sequences to the picker, including 33 skin-tone bases. New installations default to Noto; existing preferences remain intact. Fluent picker cells fall back to Noto for missing sequences.
- Lumia 640 screenshots: E:/amugram/Logs/385-new-emoji.png and 385-gamee-chat.png. The neutral family glyphs are intentionally framed monochrome pictograms in Noto. Font cmap/GSUB validation passed. Visual inspection covers the displayed subset, not every sequence on the device.
- Rich formula blocks now format supported common LaTeX constructs as readable Unicode and retain the original text for unsupported input. See 385-rich.png. Full mathematical typesetting is not implemented.
- Local .385 jitless probe and Store upload were built separately. Store artifact: E:/amugram/Builds/Store-385/Amugram_26.12.6229.385_arm_bundle.appxupload. Runtime bundle hashes, native exports and Store manifest checks passed.
- Gamee board loaded on the Lumia with the .385 local probe. No purchase, message or game action was initiated in this test. Earlier round and five-cycle results are documented above. Device CPU/commit samples: E:/amugram/Logs/385-gamee-stability.csv.
- Post-close commit ownership and per-thread CPU attribution remain unproven. The available runtime is binary-only; Windows heap trimming cannot guarantee PartitionAlloc decommit. Physical orientation and Alius activation require separate verification.

### .385 device verification

- Gamee board remained open for 11 minutes, PID 4996, 620 samples. WDP CPU average 16.18%, peak 29.78%, commit 344.4–360.3 MiB. This is a board stability test, with no game actions.
- Five consecutive opens and closes retained PID 4996. Closed samples for cycles 2–5 were 330805248, 327155712, 331321344, 339361792 bytes. These measurements do not establish absence of long-term commit growth.
- Official @Stickers mini app opened and displayed the Emoji tab. Screenshot: E:/amugram/Logs/385-stickers-miniapp.png.
- Samples and screenshots are stored in E:/amugram/Logs/385-*. No messages, purchases or game actions were sent during these checks.

### .388 — Restore ordinary text fonts

- Emoji fonts are now applied to emoji fragments in chat titles, messages, profiles, previews, bot descriptions and service messages. Ordinary text inherits the UI font. Reaction counts use the message foreground for contrast.
- Installed .388 on Lumia 640. Gamee description shows 65M+ and the date separator shows 27 December with normal spacing. See E:/amugram/Logs/388-gamee-font.png and 388-chatlist.png. The prior .387 light-theme reaction screenshot is 387-light-reactions.png.
- The editable composer retains its existing font handling; changing individual runs while editing needs separate caret and input testing. The Store upload is built separately.

### .389 — composer typography restored

- Removed the selected emoji family from the whole editable chat composer. Regular text now inherits the normal UI face; emoji inserted from the picker, clipboard, and emoticon replacement receive the selected emoji face on their individual ranges.
- Focused contracts passed: `Test-ComposerSelectedEmojiFont.ps1`, `Test-UserAndChatTitleFontSeparation.ps1`, `Test-MessageFontIsolation.ps1`, `Test-ServiceMessageFontIsolation.ps1`, rich-text and readable-LaTeX tests. The bundled font and fallback validators passed.
- Built and installed local ARM32 .389 on the Lumia 640 with app data preserved. A read-only screenshot shows the ordinary `Сообщение` placeholder in the composer: `E:/amugram/Logs/389-chat-composer.png`. No text was entered or sent. Picker insertion and auto-replacement are covered by source contracts, not by a physical input test. Direct system-keyboard emoji entry remains unverified.
- Built Store upload `E:/amugram/Builds/Store-389/Amugram_26.12.6229.389_arm_bundle.appxupload`. Store identity and block-map verification passed. No package was submitted.
- The memory analyzer now summarizes older diagnostic logs without adding overlapping counters. `.363` data show V8 and allocator counts far below the process private-commit rise, but do not identify the remainder's owner or establish current behavior. A current diagnostic device run remains necessary.

### .390 — Rich Message formula and checklist rendering

- Inline `RichTextMathematicalExpression` now uses the same bounded Unicode-readable LaTeX formatter as math blocks. The sample integral no longer falls through to a plain source-text preview; unsupported syntax still falls back to its original source.
- Rich checklist markers now use a fixed 18×18 layout cell with a 14×14 outlined square and a drawn checkmark, so checked and unchecked rows keep matching dimensions.
- `Test-LatexReadableFormatter.ps1`, `Test-RichText.ps1`, and `Test-RichMessageRetry.ps1` passed. The `.390` ARM32 diagnostics package built and was installed while preserving the existing app state.
- The current Lumia screenshot was on Gamee, so the exact formula/checklist message has not yet been visually rechecked on-device. Full mathematical typesetting is still not implemented.

### .391–.392 — Lumia startup and chat-open timing

- Local ARM32 `.391` was built with the pinned Venetium runtime from `E:/amugram/venetium-runtime-332`. The packaged engine SHA256 matched the pinned DLL (`5AC2A77DB021A9870113805009C24A3A992E18BA388AA0456118ECA30BF1674E`). Package block hashes, identity and signature passed. The update preserved the existing Lumia app data and chat list.
- `.392` added Diagnostics-only timings for chat navigation, first history slice and visible-message rendering. Its package integrity and local signing checks passed. The captured trace is `E:/amugram/Logs/392-PortStartup-chat-open.txt`; cold-start trace is `E:/amugram/Logs/392-PortStartup.txt`.
- On the captured cold start, `Process.entry` to `Root.firstContent.ready` took about 5.55 s. `Main.xaml` took about 453 ms from its begin/end markers, while the first chat-list content became ready about 1.38 s after Main XAML completed. The UI heartbeat reported a 3.4 s gap during first list attachment. TDLib initialized two sessions and both issued `LoadChats(Main, 20)` before the first page. A later `LoadChats(Main, 4)` returned 404 in 1 ms. The current trace does not yet identify which session issued that 404.
- On a read chat, `ChatPage` construction took 531 ms, including about 530 ms for `ChatView`. `ChatPage` XAML took 7 ms. The first history slice returned 19 messages in 213 ms; the first visible-message pass took 4 ms. This points to `ChatView` construction as a worthwhile target, but does not yet isolate its expensive substage.
- A 30 s read-chat WDP sample averaged 4.89% reported CPU with commit at 156.8–157.9 MiB. This is a short sample and does not establish a sustained CPU profile. The sample file is `E:/amugram/Logs/392-read-chat-idle-30s.csv`.
- `.393` work is in progress to skip the initial main-list warmup for inactive accounts, include session IDs in list-load diagnostics, and split `ChatView` constructor timings. These changes still require a physical-device comparison. No Chromium rebuild was performed.

### .394 — first low-end performance batch on Lumia 640

- Installed local ARM32 diagnostics build `.394` with existing app data preserved. The pinned Venetium 332 engine was reused. No Chromium rebuild was performed. Bundle hash is `FA28B95224DFC3C97826B8D2E2485A4D694327E09883382C572CB31390B2594E`. Signature and all 26 APPX block maps passed.
- The first active `LoadChats(Main, 20)` completed in 1.589 s in this run. The adjacent/archive prefetch started after the initial main-list request finished, so the two requests no longer overlapped. This is one device run, not a controlled network A/B.
- First chat-list row time formatting measured 37.74 ms. Later rows measured about 0.22–0.43 ms. The previous `.393` trace measured about 100 ms in the same first-row phase. The run indicates improvement, while startup cache and network state were not controlled.
- `ChatView.InitializeComponent` measured 442 ms compared with 461 ms in `.393`. The recording preview and review subtrees are now deferred until first use. The main cost remains XAML realization.
- Opening the first read-only channel fetched 26 messages in 2.142 s, with 3 ms for the first visible pass. A later chat reused the existing ChatView and its first history slice took 75 ms. The chats differed, so this is not a direct A/B comparison.
- A 30-second WDP idle sample on the open chat averaged 4.17% reported CPU, peaked at 14.22%, and held commit between 126.6 and 127.2 MiB. This is a short sample, not a sustained CPU profile.
- The cold-start trace reached first content 5.30 s after process entry. This did not improve over `.393`'s 5.05 s. A later `LoadChats` request logged `count=16`, which is the missing amount rather than its total target. It may be normal next-page loading, so its 404 is not counted as a duplicate bug. Diagnostics now include a ProtoService instance ID to distinguish pagination from a second service instance.
- Logs and screenshots are in `E:/amugram/Logs/394-*`. No messages or purchases were made. One mistargeted WpMirror tap briefly opened Mash, whose unread badge still showed 113 after returning to the list. Any read-state change is unconfirmed. The timed channel without an unread badge was opened separately.

### .395 — lazy group-call UI and repeat chat opening

- Local ARM32 diagnostics build `.395` was installed on the Lumia 640 with app data preserved. The pinned Venetium 332 engine was reused. No Chromium rebuild was performed. Bundle hash is `746B75685AC1FCC280CBD63AE19C86E596BACDA3D2C22691CB2649D61A44172A`; CMS signature and all 26 APPX block maps passed.
- The large collapsed local group-call overlay is deferred until referenced. The visible call path remains the global call surface. ChatView initialization measured 402 ms, down from 442 ms in `.394` and 461 ms in `.393`. This is a sequence of cold runs, not a controlled benchmark.
- Opening the first read-only chat took 452 ms through ChatView construction. The first history slice returned one message in 23 ms and its first visible pass took 3 ms. Returning to the list and opening the same chat again reused ChatView. Navigation hydration took 16 ms, the first history slice took 63 ms, and the visible pass rounded to 0 ms.
- Cold startup first content was ready 5.72 s after process entry. Main-list `LoadChats` returned in 571 ms. Adjacent/archive prefetch began after that request ended. A later request logged `count=16`, the additional missing amount for pagination, and returned 404 in 1.75 s. Diagnostics include the ProtoService instance ID; this is being interpreted as pagination versus another service instance before any request logic is changed.
- First chat-list row creation measured 68.69 ms of XAML and 4.56 ms of remaining setup. Its time formatting took 12.23 ms. Later time-format samples were under 0.5 ms.
- A 30-second WDP sample on an open chat averaged 4.85% reported CPU, peaked at 11.39%, and held commit between 133.5 and 133.7 MiB. This is a short idle sample and not a per-thread profile.
- Logs and screenshots are in `E:/amugram/Logs/395-*`. No messages or purchases were made. The timed chat had no unread badge. A prior mistargeted tap briefly opened Mash, whose unread badge still showed 113 after returning to the list. Any read-state change is unconfirmed.

### .396 — deferred chat search panel and Lumia check

- Local ARM32 diagnostics build `.396` reused the pinned Venetium 332 engine and was installed over `.395` without resetting app data. CMS signature and all 26 APPX block maps passed. Bundle SHA256: `DC1C9424B740A1710546D8E3F19CE50E68C29C8A0E2F705E6E7DC1D60B20D743`.
- The large `SearchMask` subtree in `ChatView.xaml` now materializes only when chat search is first requested. `Test-ChatViewLazySearchMask.ps1` passed. On-device, the list search opened with the keyboard, closed via Back to hide the keyboard and then the search arrow, and returned to the normal list without a crash: `396-search-open.png`, `396-search-close.png`, `396-search-dismiss.png`.
- Read-only channel chat opened and reopened on the Lumia. First ChatView construction was 458 ms, first visible pass 3 ms, visible-media stage 4 ms. A five-cycle open/close pass completed without crashes; each scripted cycle measured 3.7–3.8 s including fixed 2 s and 1 s waits. Screenshots: `396-chat-open.png`, `396-chat-reopen.png`, `396-cycle-home.png`.
- Cold first content was ready 6.05 s after process entry, so this run does not demonstrate a startup improvement over `.395`'s 5.72 s. A brief WDP sample on the list after warmup averaged 7.48% reported CPU (peak 10.64%), commit stayed at 122.0–122.1 MiB, and working set varied 50–63 MiB. This is not a controlled per-thread benchmark. The CPU reading remains unexplained. Chat open also briefly showed UI heartbeat gaps above 2 s while memory rose as content loaded; heartbeat age is not a direct measure of a single blocked UI operation.
- No messages were sent or purchases made. No unread badge was present on the timed channel.
- Additional `.396` physical check: the in-chat magnifier materialized the deferred `SearchMask`, showed its input/navigation controls, and the close button returned to the chat without a crash. Screenshots: `396-chat-search-open.png` and `396-chat-search-close.png`. The earlier main-list search check is separate.

### .397 — first-content deferral, dispatcher spin fix and animation scan profiling

- Local ARM32 diagnostics `.397` was built incrementally from the pinned Venetium 332 runtime, signature and 26 embedded APPX block maps passed, and the update installed on Lumia 640 with app data preserved.
- Replaced the retrying low-priority dispatcher loop used while waiting for the chat-list `ScrollViewer` template with a `LayoutUpdated`-driven attach retry that detaches on success/unload. `Test-StoriesScrollViewerAttachRetry.ps1` passed. This removes an unbounded queue-spin path on delayed XAML template realization.
- Archive preview refresh is now coalesced behind the root visible-content callback and posted at dispatcher idle. It reads the current cached archive list and does not request TDLib or change chat ordering. `Test-ArchivePreviewStartupDeferral.ps1` passed. Lumia screenshot confirms the archive row eventually appears. First content was ready 5.20 s after process entry, versus 6.05 s in `.396` and 5.72 s in `.395`; these are uncontrolled cold starts, though the 547 ms synchronous archive step from `.396` no longer precedes first content. First archive preview callback after first content took 157 ms.
- The in-chat lazy search opened and closed on-device and the previously read self-chat returned to its normal view. No message was sent.
- Diagnostic-only emoji visibility timing found one active entry during the chat-list sample. Two 20-scan windows took 108 ms total (max 11 ms) and 173 ms total (max 44 ms, two scans >16 ms, none >50 ms). On the Settings page it logged one entry but playback was false; the next sample ended the polling. A brief WDP comparison averaged 6.51% reported CPU on the settled chat list and 3.50% on Settings, with commit around 100 MiB and 106.5 MiB respectively. This is not a controlled A/B and does not establish that the emoji scan caused the CPU difference.
- `Test-ChatViewLazySearchMask.ps1`, `Test-InlineEmojiPlaybackDiagnostics.ps1`, `Test-InlineEmojiPlayback.ps1`, `Test-ArchivePreviewStartupDeferral.ps1`, `Test-StoriesScrollViewerAttachRetry.ps1`, and `git diff --check` passed.
- Logs and screenshots are in `E:/amugram/Logs/397-*`. No purchases or messages were made; no unread chat was opened during the timed check.

### Pending follow-up
- Update the integrated TG WS Proxy to the latest compatible upstream release. Investigate the reported connection stall, verify the upstream version and compatibility with Windows 10 Mobile ARM32, then test connection and fallback on Lumia without changing saved proxy settings.
- Improve the sign-in country picker with a searchable, keyboard-friendly list that stays within the available screen area.
### .399–.403 — device checks and sign-in follow-up

- On Lumia 640, .399 Gamee remained open for approximately 600 seconds with the same PID. 61 WDP samples showed commit between 337.3 and 348.9 MiB. Reported CPU averaged 20.6% during the game. The authorized single round consumed 5 energy and moved the pawn. Five subsequent close/reopen cycles displayed the game board without spending more energy. Evidence is under E:/amugram/Logs/399-Gamee-*.
- .400 corrected proxy card edges and right-aligned rectangular transport labels. The privacy footer opened the Amugram policy on Lumia. The login form, forum search and proxy screen were inspected. The official @Stickers mini app opened and switched to its emoji tab. Screenshots are under E:/amugram/Logs/400-*.
- The .400 Store upload passed identity, native runtime and block-map validation. It was not submitted to Microsoft Store.
- .402 introduced a searchable country dialog. On the device, opening it caused an unhandled XAML exception. .403 replaces the dialog with an in-page country panel, with search by name, ISO code or calling code. The first in-page panel still failed on device because its item template referenced a missing brush. .404 replaced the brush and passed opening, search and selection on Lumia. .405 adds calling-code prefixes and scrolls to the selected country. On Lumia, .405 displayed +7, highlighted Russia and returned from the panel using the back key. Screenshots are under E:/amugram/Logs/404-country* and 405-country*.
- TG WS Proxy update remains planned. Verify the upstream release and ARM32 compatibility before changing the integrated transport. Preserve saved proxy settings during testing.
- Final .405 Store upload passed validation at E:/amugram/Builds/Store-405/Amugram_26.12.6229.405_arm_bundle.appxupload. It has not been submitted. On Lumia, .405 rendered the rich-message sample and expanded its spoiler. Gamee displayed the complete board after loading. No additional game round was spent. Evidence is under E:/amugram/Logs/405-*. The Alius configuration button warns that opening the app activates a trial automatically, so it was left untouched in this pass.
