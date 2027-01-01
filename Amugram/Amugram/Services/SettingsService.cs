using System;
using System.Linq;
using System.Numerics;
using Amugram.Services.Settings;
using Windows.Globalization;
using Windows.Storage;

namespace Amugram.Services
{
    public interface ISettingsService
    {
        int Session { get; }
        ulong VersionLastStart { get; }

        void UpdateVersion();

        ChatSettingsBase Chats { get; }
        NotificationsSettings Notifications { get; }
        StickersSettings Stickers { get; }
        EmojiSettings Emoji { get; }
        AutoDownloadSettings AutoDownload { get; set; }
        AppearanceSettings Appearance { get; }
        FiltersSettings Filters { get; }
        PasscodeLockSettings PasscodeLock { get; }
        PlaybackSettings Playback { get; }

        DiagnosticsSettings Diagnostics { get; }

        long UserId { get; set; }
        long PushReceiverId { get; set; }
        long PushRegisteredUnixTime { get; set; }

        string FilesDirectory { get; set; }

        int VerbosityLevel { get; set; }
        bool UseTestDC { get; set; }

        bool UseThreeLinesLayout { get; set; }
        bool CollapseArchivedChats { get; set; }
        bool IsAdaptiveWideEnabled { get; set; }
        bool ShowRecentFiles { get; set; }
        bool IsTrayVisible { get; set; }
        bool IsLaunchMinimized { get; set; }
        bool IsSendByEnterEnabled { get; set; }
        bool IsTextFormattingVisible { get; set; }
        bool IsReplaceEmojiEnabled { get; set; }
        bool IsLargeEmojiEnabled { get; set; }
        bool IsContactsSyncEnabled { get; set; }
        bool IsContactsSyncRequested { get; set; }
        bool IsContactsSortedByEpoch { get; set; }
        bool IsSecretPreviewsEnabled { get; set; }
        bool IsAutoPlayAnimationsEnabled { get; set; }
        bool IsAutoPlayVideosEnabled { get; set; }
        bool IsSendGrouped { get; set; }
        bool IsAccountsSelectorExpanded { get; set; }
        bool IsAllAccountsNotifications { get; set; }
        bool SaveCameraMediaInGallery { get; set; }

        bool IsLeftTabsEnabled { get; set; }

        Vector2 Pencil { get; set; }

        DistanceUnits DistanceUnits { get; set; }

        bool AutocorrectWords { get; set; }
        bool HighlightWords { get; set; }

        bool IsStreamingEnabled { get; set; }
        double VolumeLevel { get; set; }

        int LastMessageTtl { get; set; }

        string LanguagePackId { get; set; }
        string LanguagePluralId { get; set; }
        string LanguageShownId { get; set; }

        string PushToken { get; set; }

        libtgvoip.DataSavingMode UseLessData { get; set; }

        void SetChatPinnedMessage(long chatId, long messageId);
        long GetChatPinnedMessage(long chatId);

        void Clear();
    }

    public enum DistanceUnits
    {
        Automatic,
        Kilometers,
        Miles
    }

    public class SettingsServiceBase
    {
        protected readonly ApplicationDataContainer _container;

        public SettingsServiceBase(string key)
            : this(ApplicationData.Current.LocalSettings.CreateContainer(key, ApplicationDataCreateDisposition.Always))
        {

        }

        public SettingsServiceBase(ApplicationDataContainer container = null)
        {
            _container = container ?? ApplicationData.Current.LocalSettings;
        }



        public bool AddOrUpdateValue(string key, Object value)
        {
            return AddOrUpdateValue(_container, key, value);
        }

        protected bool AddOrUpdateValue(ApplicationDataContainer container, string key, Object value)
        {
            // WinRT boxes scalar settings on retrieval. Reference comparison would
            // rewrite unchanged numbers and booleans during every session restore.
            var values = container.Values;
            if (values.TryGetValue(key, out var existing))
            {
                if (Equals(existing, value)) return false;
                values[key] = value;
            }
            else
            {
                values.Add(key, value);
            }
            return true;
        }


        public valueType GetValueOrDefault<valueType>(string key, valueType defaultValue)
        {
            return GetValueOrDefault<valueType>(_container, key, defaultValue);
        }

        protected valueType GetValueOrDefault<valueType>(ApplicationDataContainer container, string key, valueType defaultValue)
        {
            valueType value;

            if (container.Values.ContainsKey(key))
            {
                value = (valueType)container.Values[key];
            }
            else
            {
                value = defaultValue;
            }

            return value;
        }

        public virtual void Clear()
        {
            _container.Values.Clear();
        }
    }

    public class SettingsService : SettingsServiceBase, ISettingsService
    {
        private static SettingsService _current;
        public static SettingsService Current
        {
            get
            {
                if (_current == null)
                    _current = new SettingsService();

                return _current;
            }
        }

        private readonly int _session;
        private readonly ApplicationDataContainer _local;
        private readonly ApplicationDataContainer _own;

        private SettingsService()
        {
            _local = ApplicationData.Current.LocalSettings;
        }

        public SettingsService(int session)
            : base(session > 0 ? ApplicationData.Current.LocalSettings.CreateContainer($"{session}", ApplicationDataCreateDisposition.Always) : null)
        {
            _session = session;
            _local = ApplicationData.Current.LocalSettings;
            _own = ApplicationData.Current.LocalSettings.CreateContainer($"{session}", ApplicationDataCreateDisposition.Always);
        }

        public ApplicationDataContainer Container => _container;

        #region App version

        //public const ulong CurrentVersion = (4UL << 48) | (0UL << 32) | (5072UL << 16);
        //public const string CurrentChangelog = "• Chat folders.\r\n• Stream Videos and Audio files.\r\n• Improved stickers, GIFs and emojis.\r\n\r\nRead more: https://telegra.ph/Unigram-40-05-28";
        public static string CurrentChangelog
        {
            get
            {
                var version = GetAppVersion();
                var versionText = $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
                var russian = Current.LanguagePackId?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true;
                if (russian)
                {
                    return "Изменения в этой сборке:\r\n" +
                        $"• Версия {versionText}.\r\n" +
                        "• Восстановлен обычный шрифт имён и сообщений.\r\n" +
                        "• Повышена контрастность счётчиков реакций.\r\n" +
                        "• Улучшено отображение текста и эмодзи.\r\n" +
                        "• Ограничено одновременное воспроизведение анимированных стикеров.\r\n" +
                        "• Улучшены блоки кода и спойлеры в Rich Messages.\r\n" +
                        "• Добавлены наборы Microsoft Fluent и Google Noto для отображения эмодзи.\r\n" +
                        "• Область нажатия кнопки бота совпадает с её положением.\r\n" +
                        "• Кнопка бота сдвинута ближе к скрепке.\r\n" +
                        "• Добавлена волна на кнопку запуска бота.\r\n" +
                        "• Карточка описания бота центрируется и показывает фото.\r\n" +
                        "• Компактная кнопка бота сдвинута левее, поле текста стало шире.\r\n" +
                        "• Кнопка запуска бота компактно отображается в поле ввода.\r\n" +
                        "• Сокращены повторные проверки видимости эмодзи.\r\n" +
                        "• После закрытия Mini App запрашивается освобождение памяти движка.\r\n" +
                        "• Исправлены края волны, поиск в чате и ширина поля ввода.\r\n" +
                        "• Текст песни в приветствии сохранён на английском.\r\n" +
                        "• Стартовое приветствие зависит от выбранного языка.\r\n" +
                        "• Панель поиска в чате получила фон на всю ширину.\r\n" +
                        "• Обновлено оформление заголовка пересланных сообщений.\r\n" +
                        "• Волна отображается на обеих кнопках управления звуком канала.\r\n" +
                        "• Выровнены поиск в темах и края фона поля ввода.\r\n" +
                        "• Скрепка восстанавливается после записи видеокружка.\r\n" +
                        "• Восстановлен фон поля ввода сообщения.\r\n" +
                        "• Полосы прокрутки Mini Apps скрыты. Прокрутка жестами сохранена.\r\n" +
                        "• Mini Apps больше не закрываются принудительно при достижении порога памяти.\r\n" +
                "• Расширена диагностика завершения Mini Apps и событий UWP.\r\n" +
                "• Закрытие Mini Apps больше не приостанавливает весь движок.\r\n" +
                "• Уточнена диагностика пиков расхода памяти Mini Apps.\r\n" +
                "• Снижена частота обходов адресного пространства Mini Apps.\r\n" +
                "• Начальные события Mini Apps доставляются после готовности обработчика JavaScript.\r\n" +
                "• Диагностика Mini Apps не прерывает загрузку дорогим обходом памяти.\r\n" +
                "• Mini Apps снова отображаются в разрешении экрана.\r\n" +
                "• Снижена частота очистки кеша изображений Mini Apps.\r\n" +
                "• WebGL снова доступен после диагностической проверки.\r\n" +
                "• Добавлена диагностика ошибок параметров среды выполнения Mini Apps.\r\n" +
                "• Добавлена диагностика завершения клиента из управляемого кода.\r\n" +
                "• Добавлена диагностика вызовов завершения движка Mini Apps.\r\n" +
                "• Исправлена гонка при передаче событий Mini Apps и сокращён опрос состояния рендера.\r\n" +
                 "• Для Gamee восстановлен основной движок после проверки системного WebView.\r\n" +
                 "• Отложена интенсивная очистка графики Mini Apps при умеренной нагрузке.\r\n" +
                 "• Добавлены замеры системной и виртуальной памяти при запуске Mini Apps.\r\n" +
                 "• Добавлена запись нативного контекста Mini Apps для диагностики вылетов.\r\n" +
                 "• Уточнена диагностика исключений движка Mini Apps.\r\n" +
                "• Уменьшены буферы команд GPU и блоки загрузки графики Mini Apps.\r\n" +
                "• Ускорен запрос сборки мусора Mini Apps при критической нагрузке на малых устройствах.\r\n" +
                "• На устройствах с малым лимитом памяти очистка кэшей Mini Apps начинается раньше.\r\n" +
                "• Исправлено время жизни обработчиков связи Mini Apps с клиентом.\r\n" +
                "• Добавлена локальная копия SDK Telegram для случаев ошибки загрузки SDK.\r\n" +
                "• Передача событий Mini Apps выполняется через механизм запуска JavaScript в Blink.\r\n" +
                "• Убрана принудительная очистка Mini Apps при кратковременных всплесках нагрузки.\r\n" +
                "• При закрытии Mini Apps очищается кеш ресурсов браузера.\r\n" +
                "• Освобождаются обработчики и визуальное дерево закрытых Mini Apps.\r\n" +
                "• Ускорена очистка памяти Mini Apps при резком росте нагрузки.\r\n" +
                "• Уточнена диагностика аварийного завершения Mini Apps.\r\n" +
                "• Добавлена диагностика крупных отображений памяти Mini Apps.\r\n" +
                "• Замеры памяти Mini Apps выполняются независимо от очереди UI движка.\r\n" +
                "• Диагностика памяти срабатывает при росте нагрузки Mini Apps.\r\n" +
                "• Уточнена диагностика источников shared-memory Mini Apps.\r\n" +
                "• Уменьшены буферы команд GPU и блоки кеша Mini Apps.\r\n" +
                "• Возвращена GPU-растеризация Mini Apps и уточнена диагностика исключений.\r\n" +
                "• Снижен объём машинного кода JavaScript при сохранении JIT WebAssembly.\r\n" +
                "• Уменьшен размер поверхностей Mini Apps на устройствах с малой квотой.\r\n" +
                "• Исправлено применение бюджета графических тайлов Mini Apps.\r\n" +
                "• Убраны полные обходы памяти и оптимизация heap при критической квоте.\r\n" +
                "• Снижен бюджет тайлов Chromium на телефонах с малой памятью.\r\n" +
                "• Настроены пороги очистки Chromium для малой квоты Mini Apps.\r\n" +
                "• Снижена нагрузка фоновой проверки памяти Mini Apps.\r\n" +
                "• Добавлена диагностика завершения нативного движка Mini Apps.\r\n" +
                "• Уменьшена нагрузка от записи журналов Mini Apps.\r\n" +
                        "• Снижена частота критической очистки кешей Mini Apps при загрузке.\r\n" +
                        "• Устранено повторное освобождение графических ресурсов при нехватке памяти Mini Apps.\r\n" +
                        "• Mini Apps продолжают работу при кратковременном росте памяти во время восстановления кешей.\r\n" +
                        "• Обновления скрытых строк чатов объединяются до возврата из Mini App.\r\n" +
                        "• Добавлена обработка ошибок отображения и передачи событий Mini Apps через WinRT.\r\n" +
                        "• Добавлена запись кода исключения при выходе из потока движка Mini Apps.\r\n" +
                        "• Снижен лимит кеша декодированных изображений Mini Apps на телефонах с малой квотой.\r\n" +
                        "• Добавлена диагностика ошибок изображений и завершения Mini Apps.\r\n" +
                        "• Добавлена диагностика аварийного завершения движка Mini Apps.\r\n" +
                        "• Mini Apps учитывают дочерние окна и передают события выбранному окну того же сайта.\r\n" +
                        "• Запросы доступа к локальной сети показываются по очереди.\r\n" +
                        "• Раньше запрашивается очистка памяти Mini Apps на телефонах с малой квотой.\r\n" +
                        "• Скрытая лента историй освобождает фото на время работы Mini App.\r\n" +
                        "• Добавлена запись расхода памяти при получении событий WebApp.\r\n" +
                        "• Снижена частота тяжёлых замеров памяти Mini Apps.\r\n" +
                        "• Отключены подробные снимки памяти Chromium при обычном запуске.\r\n" +
                        "• Уменьшен кеш декодированных изображений Mini Apps на маломощных телефонах.\r\n" +
                        "• Добавлена повторная попытка чтения при сбросе соединения Mini Apps.\r\n" +
                        "• Уменьшен размер графических поверхностей Mini Apps на телефонах с малой квотой памяти.\r\n" +
                        "• Для Mini Apps уменьшено число создаваемых графических представлений при отрисовке.\r\n" +
                        "• Исправлена обработка кнопки назад и восстановление Mini Apps после снижения давления памяти.\r\n" +
                        "• Добавлена диагностика ответов Telegram API и ошибок вложенных кадров Mini Apps.\r\n" +
                        "• Защита памяти Mini Apps даёт движку время освободить память перед остановкой.\r\n" +
                        "• Упрощена сборка движка Mini Apps. Добавлены замеры памяти при открытии и закрытии.\r\n" +
                        "• На телефонах с малой памятью отключено автоматическое воспроизведение медиа в чатах и сокращены ресурсы списка чатов.\r\n" +
                        "• Уменьшен кеш изображений Mini Apps и расширен замер памяти.\r\n" +
                        "• Для Mini Apps добавлен ограниченный замер крупных отображённых областей памяти до остановки страницы.\r\n" +
                        "• Исправлена передача однократного замера памяти Mini Apps в диагностический журнал.\r\n" +
                        "• Добавлен однократный замер категорий памяти Mini Apps для поиска причины остановки на Lumia.\r\n" +
                        "• После проверки на Lumia восстановлен стандартный размер сетевых буферов Mini Apps. Gamee, Alius VPN и @Stickers всё ещё останавливаются при нехватке памяти.\r\n" +
                        "• При выходе из Mini App закрываются её дочерние окна. Память чата освобождается раньше.\r\n" +
                        "• На телефонах с малым объёмом памяти список чатов освобождает изображения на время работы Mini Apps.\r\n" +
                        "• Проверьте запуск Gamee, Alius VPN и @Stickers, повторное открытие и возврат в чат.\r\n" +
                        "• Очистка памяти Mini Apps запрашивается в фоне при приближении к лимиту.\r\n" +
                        "• Для Mini Apps уменьшен размер молодого поколения памяти JavaScript.\r\n" +
                        "• Mini Apps используют системные настройки прокси Windows. Фоновые запросы учитывают выданное разрешение сайта.\r\n" +
                        "• В запросе доступа к локальной сети показан сайт. Загрузка Mini App ожидает ответа.\r\n" +
                        "• При нехватке памяти остановка Mini App оставляет клиент открытым. Проверьте Alius VPN и Gamee.\r\n" +
                        "• Уменьшены графические кеши движка Mini Apps на устройствах с малым лимитом памяти.\r\n" +
                        "• Освобождаются поверхности анимаций при выходе из чата. Обновлён текст закрытия Mini Apps.\r\n" +
                        "• Добавлен журнал запуска и памяти Mini Apps.\r\n" +
                        "• Добавлена передача уровня нехватки памяти в движок Mini Apps.\r\n" +
                        "• Выровнены поле и кнопки поиска в чате.\r\n" +
                        "• В видеоплеере выровнены кнопки и убрана полоса за шкалой времени.\r\n" +
                        "• Исправлено отображение видеостикеров в предпросмотрах ссылок.\r\n" +
                        "• Проверьте Alius VPN, Gamee, поиск и управление видео.\r\n" +
                        "• Исправлена загрузка вкладок медиа в профиле.\r\n" +
                        "• Обновлена панель группового звонка и обработка выхода.\r\n" +
                        "• Обновлена политика конфиденциальности.\r\n" +
                        "• Убрано дублирование панели группового звонка.\r\n" +
                        "• Кнопки меню и отправки видео перенесены к управлению воспроизведением. Обновлён контраст плеера.\r\n" +
                        "• Выровнены поле и кнопки поиска в чате.\r\n" +
                        "• Фотообои заполняют область чата при повороте.\r\n" +
                        "• Добавлена защита чтения локального хранилища Mini App.\r\n" +
                        "• Убраны повторные обновления режима прокрутки чата.\r\n" +
                        "• Обновлён вид кнопки открытия Mini App в поле сообщения.\r\n" +
                        "• Убрана блокирующая загрузка кадров в видеоредакторе.\r\n" +
                        "• Исправлено отображение стикеров WEBM и обновление аватарок при смене аккаунта.\r\n" +
                        "• Исправлены слои шапки и обоев в широком окне, возврат скрепки после записи кружка.\r\n" +
                        "• Выровнен поиск в панели эмодзи и профиле. Упрощена строка поиска в чате.\r\n" +
                        "• Улучшены подписи и кнопки в просмотрщиках фото и видео.\r\n" +
                        "• Исправлено появление кнопки звука в каналах и обновлён диалог закрытия Mini App.\r\n" +
                        "• Восстановлена шапка списка чатов с волнами Amugram.\r\n" +
                        "• Исправлено отображение обоев при изменении размера окна.\r\n" +
                        "• Фотообои целиком вписываются в широкое окно при повороте.\r\n" +
                        "• Обновлён поиск внутри чата.\r\n" +
                        "• Переделано окно закрытия Mini Apps.\r\n" +
                        "• Цвет кнопки перезагрузки Mini Apps следует теме.\r\n" +
                        "• Исправлено обновление кадров видео-стикеров.\r\n" +
                        "• Исправлено получение кадров предпросмотра камеры.\r\n" +
                        "• Шапка списка чатов рисуется напрямую, с волнами Amugram.\r\n" +
                        "• Исправлено восстановление анимации видимых стикеров.\r\n" +
                        "• Кнопка перезагрузки Mini Apps учитывает цвет шапки.\r\n" +
                        "• Добавлен повтор запуска камеры при ошибке захвата.\r\n" +
                        "• Исправлены кнопки меню и отступ заголовка в горизонтальном режиме.\r\n" +
                        "• Обновлены полосы прокрутки и окно закрытия Mini Apps.\r\n" +
                        "• Опросы используют общий таймер обратного отсчёта.\r\n" +
                        "• Добавлено подтверждение отправки аудио, файлов и стикеров из Mini Apps.\r\n" +
                        "• Уменьшено число подписок обновления анимированных эмодзи.\r\n" +
                        "• Обновлён интерфейс Amugram в горизонтальном режиме и Continuum.\r\n" +
                        "• Mini Apps занимают всю ширину окна в режиме двух панелей.\r\n" +
                        "• Обновлены аватарки строк после переключения аккаунта.\r\n" +
                        "• Исправлена остановка анимированных стикеров при переиспользовании ячеек.\r\n" +
                        "• Ограничен размер текста системных уведомлений.\r\n" +
                        "• Ошибки показа уведомлений больше не перезаписывают журнал падений.\r\n" +
                        "• Исправлен выбор результата при быстрых нажатиях в поиске.\r\n" +
                        "• Видео-стикеры сохраняют источник при повторном обновлении.\r\n" +
                        "• Переход в поддержку игнорирует устаревшие ответы.\r\n" +
                        "• Добавлена диагностика ресурсов вложенных кадров Mini Apps.\r\n" +
                        "• Исправлено смещение коротких страниц поиска.\r\n" +
                        "• Обновление настроек игнорирует устаревшие ответы.\r\n" +
                        "• Повторно используются параметры преобразования кадров видео.\r\n" +
                        "• Исправлена обработка устаревшего ответа при входе по QR.\r\n" +
                        "• Предыдущий видеофрагмент сохраняется при ошибке переключения камеры.\r\n" +
                        "• Уточнена диагностика загрузки скриптов Mini Apps.\r\n" +
                        "• Для Mini Apps отключён QUIC после сетевых ошибок на Lumia.\r\n" +
                        "• Исправлено восстановление позиции голосового при обновлении ячейки.\r\n" +
                        "• Первая страница поиска загружается меньшей порцией.\r\n" +
                        "• Переход к обсуждению канала проверяет наличие связанного чата.\r\n" +
                        "• Добавлена диагностика источника сброса скриптов Mini Apps.\r\n" +
                        "• Mini Apps отображают веб-страницы и поддерживают выбор Windows; первая загрузка занимает около 30 секунд.\r\n" +
                        "• Добавлен резервный способ открытия WebM при ошибке.\r\n" +
                        "• Черновики историй передаются на отдельную проверку, публикация требует действия пользователя.\r\n" +
                        "• Улучшен предпросмотр форматированного текста.\r\n" +
                        "• Исправлено освобождение таймера при смене прокси.\r\n" +
                        "• Добавлена волна на кнопку включения звука в каналах.\r\n" +
                        "• Расширена диагностика регистрации уведомлений WNS.\r\n" +
                        "• Оптимизировано повторное использование снимка воспроизведения встроенных эмодзи.\r\n" +
                        "• Подготовленный текст можно просмотреть и отправить после подтверждения получателя. Результат доставки передаётся боту.\r\n" +
                        "• Добавлен просмотр подготовленных фото, видео и GIF перед отправкой.\r\n" +
                        "• Ускорен переход к последним сообщениям по кнопке вниз.\r\n" +
                        "• Меню типа чатов в глобальном поиске теперь не обрезается краем экрана.\r\n" +
                        "• Убрано лишнее ожидание перед открытием тем форума.\r\n" +
                        "• Форум сохраняет строки тем при обновлении и раньше восстанавливает прокрутку.\r\n" +
                        "• Сканер QR в Mini Apps продолжает сканирование до закрытия.\r\n" +
                        "• Черновики историй из Mini Apps проверяют адрес и формат загрузки.\r\n" +
                        "• Скрытый Mini App прекращает обработку кадров.\r\n" +
                        "• Кнопка вниз прокручивает загруженную историю сразу.\r\n" +
                        "• Добавлен резервный декодер для неподвижных WebM стикеров.\r\n" +
                        "• Mini Apps могут создавать ярлыки для поддерживаемых ссылок Telegram.\r\n" +
                        "• Mini Apps запрашивают подтверждение изменения эмодзи-статуса.\r\n" +
                        "• Добавлено обновление регистрации WNS в длительных сеансах.\r\n" +
                        "• Исправлена ширина полей смены телефона на узком экране.\r\n" +
                        "• Начальная загрузка истории уступает интерфейсу время на отрисовку.\r\n" +
                        "• Заголовок памяти устройства выровнен по строке свободного места.\r\n" +
                        "• Mini Apps могут открыть настройки геолокации и скрыть клавиатуру.\r\n" +
                        "• Перемотка аудио применяется при отпускании ползунка.\r\n" +
                        "• Список аккаунтов не сбрасывается без изменений сессий.\r\n" +
                        "• Уточнено отображение имени аккаунта и добавлены ярлыки главных Mini Apps из профиля.\r\n" +
                        "• Добавлена кнопка открытия приложения бота, включая Stickers.\r\n" +
                        "• Кнопка Mini App находится рядом с полем ввода; кнопки приложений под сообщениями получили значок.\r\n" +
                        "• Добавлено подтверждение передачи имени и ID при открытии Mini App из меню или сообщения.\r\n" +
                        "• Исправлено отображение видеостикеров при прокрутке. Переключатель уведомлений в профиле выровнен.\r\n" +
                        "• Исправлена обработка ошибок прямых ссылок на Mini Apps.\r\n" +
                        "• Уточнена загрузка значков тем и отмена устаревших переходов к чатам. Добавлена диагностика маски видеокружков.\r\n" +
                        "• Кнопки ботов с основным цветом теперь выделяются цветом темы. Удаляются пустые кеши действий чатов.\r\n" +
                        "• Маска видеокружка применяется после успешной загрузки. Убрано лишнее обновление неизменных позиций чатов.\r\n" +
                        "• Поле ввода выровнено по центру. Разрешения Mini Apps учитывают только действия в текущей странице.\r\n" +
                        "• Вступление «Что умеет этот бот» теперь отображается компактным текстом без большой карточки фото.\r\n" +
                        "• Добавлена диагностика маски видеосообщений.\r\n" +
                        "• Счета Stars в Mini Apps требуют подтверждения. Для обычных счетов без доступного оформления возвращается ошибка.\r\n" +
                        "• Исправлена регистрация WNS в манифесте пакета.\r\n" +
                        "• Исправлен масштаб отображения историй.\r\n" +
                        "• Улучшен переход к темам форума.\r\n" +
                        "• Кнопка открытия Mini App доступна у ботов с приложением.\r\n" +
                        "• Улучшен предпросмотр стикеров.\r\n" +
                        "• Исправлена сетка медиа и очистка старых аватаров.\r\n" +
                        "• Кнопка прокрутки к последним сообщениям реагирует быстрее.\r\n" +
                        "• Уточнено выравнивание дат в медиа и обновление музыкального плеера при смене аккаунта.\r\n" +
                        "• Исправлены выход из полноэкранного режима Mini Apps и очистка анимаций при прокрутке.\r\n" +
                        "• Исправлена передача ориентации устройства в Mini Apps, включая единицы измерения и частоту событий.\r\n" +
                        "• Исправлен цвет шапки Mini Apps и обработка уведомлений для нескольких аккаунтов.\r\n" +
                        "• Уменьшено число перестроений звуковой волны.\r\n" +
                        "• Исправлены цвета кнопок Mini Apps и открытие наборов стикеров без кеша.\r\n" +
                        "• Исправлены статус набора, перемотка и подключение круглого видеоплеера.\r\n" +
                        "• Убраны диагностические уведомления Notification check. Обновлена кнопка Mini App.\r\n" +
                        "• Добавлен резервный показ уведомлений и отображение Mini Apps во время загрузки.\r\n" +
                        "• Исправлена передача состояния Mini Apps и загрузка фотографий.\r\n" +
                        "• Ускорен поиск личных чатов и обновление статусов.\r\n" +
                        "• Убрана лишняя подпись в окне историй.\r\n" +
                        "• Улучшена совместимость игровых событий Mini Apps.\r\n" +
                        "• Исправлены переход к последнему сообщению в теме и превью GIF.\r\n\r\n" +
                        "Проверьте кнопку вниз, видеокружки и Mini Apps.\r\n\r\n" +
                        "Сообщить о проблеме — @SwellLobster338\r\nhttps://swlbst.ru";
                }

                return "Changes in this build:\r\n" +
                    $"• Version {versionText}.\r\n" +
                    "• Restored the standard font for names and messages.\r\n" +
                    "• Improved reaction counter contrast.\r\n" +
                    "• Improved text and emoji rendering.\r\n" +
                    "• Limited concurrent animated sticker playback.\r\n" +
                    "• Improved Rich Messages code blocks and spoilers.\r\n" +
                    "• Added Microsoft Fluent and Google Noto emoji sets.\r\n" +
                    "• Align the bot button hit area with its badge.\r\n" +
                    "• Move the bot action closer to the attachment button.\r\n" +
                    "• Restore the wave on the bot start button.\r\n" +
                    "• Center bot descriptions and show their photos.\r\n" +
                    "• Move the compact bot action left to give the editor more room.\r\n" +
                    "• Use a compact bot action in the message field when space is limited.\r\n" +
                    "• Reduce redundant emoji visibility scans.\r\n" +
                    "• Request engine memory cleanup after closing Mini Apps.\r\n" +
                    "• Fix composer wave edges, chat search and message field spacing.\r\n" +
                    "• Keep the song text in the startup greeting in English.\r\n" +
                    "• Localize the startup greeting.\r\n" +
                    "• Extend the chat search background across the toolbar.\r\n" +
                    "• Update forwarded message headers.\r\n" +
                    "• Show the wave on both channel notification buttons.\r\n" +
                    "• Align forum search text and extend the composer backdrop to its edges.\r\n" +
                    "• Restore the attachment button after recording a video note.\r\n" +
                    "• Restore the message composer background.\r\n" +
                    "• Mini Apps hide browser scrollbars while preserving touch scrolling.\r\n" +
                    "• Mini Apps no longer close automatically at the memory threshold.\r\n" +
                    "• Request memory collection earlier on phones with a small quota.\r\n" +
                    "• Release hidden story visuals while a Mini App is open.\r\n" +
                    "• Release the hidden chat list visual tree while a Mini App is open.\r\n" +
                    "• Use Chromium low-end memory policy for Mini Apps on phones with a small quota.\r\n" +
                    "• Record memory usage alongside WebApp events.\r\n" +
                    "• Expanded Mini App exit and UWP lifecycle diagnostics.\r\n" +
                        "• Added diagnostics for Mini Apps engine termination.\r\n" +
                        "• Mini Apps track child windows and route events to the selected same-origin window.\r\n" +
                        "• Local network permission requests are presented one at a time.\r\n" +
                    "• Simplified the Mini App engine build and added memory measurements on open and close.\r\n" +
                    "• Disabled automatic chat media playback and reduced chat list resources on phones with low memory.\r\n" +
                    "• Reduced the Mini App image cache and expanded memory diagnostics.\r\n" +
                    "• Added a bounded snapshot of large mapped Mini App memory regions before the page stops.\r\n" +
                    "• Fixed delivery of the one-time Mini App memory snapshot to the diagnostic log.\r\n" +
                    "• Added a one-time Mini App memory category snapshot to investigate the Lumia startup failure.\r\n" +
                    "• Restored the standard Mini App network buffer size after Lumia testing. Gamee, Alius VPN and @Stickers still stop when memory runs low.\r\n" +
                    "• Closing a Mini App also closes its child windows. Chat memory is reclaimed earlier.\r\n" +
                    "• Check Gamee, Alius VPN and @Stickers, reopening Mini Apps and returning to chat.\r\n" +
                    "• Mini Apps request memory cleanup in the background near the app limit.\r\n" +
                    "• Mini Apps use a smaller JavaScript young generation.\r\n" +
                    "• Mini Apps use Windows proxy settings. Background requests respect the granted site permission.\r\n" +
                        "• Local network prompts show the site. Mini Apps wait for your response.\r\n" +
                        "• Mini Apps stop safely when memory runs low. Check Alius VPN and Gamee.\r\n" +
                        "• Reduced Mini App engine graphics caches on devices with a small memory quota.\r\n" +
                        "• Released animation surfaces when leaving chats and updated the Mini App close confirmation.\r\n" +
                        "• Add Mini App startup and memory diagnostics.\r\n" +
                        "• Report memory pressure to the Mini App engine.\r\n" +
                        "• Align the chat search field and buttons.\r\n" +
                        "• Align video controls and remove the backing behind the timeline.\r\n" +
                        "• Fix video stickers in link previews.\r\n" +
                        "• Check Alius VPN, Gamee, chat search and video controls.\r\n" +
                        "• Fix shared media tab loading in profiles.\r\n" +
                        "• Update the group call bar and leave action.\r\n" +
                        "• Update the privacy policy link.\r\n" +
                    "• Remove duplicate group call controls.\r\n" +
                        "• Move video menu and sharing controls beside playback commands and improve contrast.\r\n" +
                        "• Align the chat search field and buttons.\r\n" +
                        "• Photo wallpapers fill the chat area after rotation.\r\n" +
                        "• Bound local Mini App storage reads.\r\n" +
                        "• Avoid redundant chat scroll mode updates.\r\n" +
                        "• Update the Mini App button in the message composer.\r\n" +
                        "• Avoid blocking thumbnail loading in the video editor.\r\n" +
                        "• Fix WEBM sticker rendering and avatar refresh after switching accounts.\r\n" +
                        "• Fix header and wallpaper layers in wide windows and restore the attachment button after video recording.\r\n" +
                        "• Align emoji and profile search fields and simplify the chat search bar.\r\n" +
                        "• Improve captions and controls in photo and video viewers.\r\n" +
                        "• Fix the channel sound button appearance and update the Mini App close dialog.\r\n" +
                    "• Restore the Amugram wave header on the chat list.\r\n" +
                        "• Fix chat wallpaper coverage when resizing the window.\r\n" +
                        "• Fit photo wallpapers in wide windows after rotation.\r\n" +
                        "• Refresh the in-chat search layout.\r\n" +
                        "• Redesign the Mini App close prompt.\r\n" +
                        "• Use theme-aware Mini App reload icons.\r\n" +
                        "• Fix video sticker frame presentation.\r\n" +
                        "• Fix camera preview frame capture.\r\n" +
                        "• Render the chat header and its waves directly.\r\n" +
                        "• Restore playback for visible animated stickers.\r\n" +
                        "• Match the Mini App reload icon to the header color.\r\n" +
                        "• Retry camera initialization after a capture error.\r\n" +
                        "• Fix menu buttons and title spacing in landscape.\r\n" +
                        "• Refresh scrollbars and the Mini App close prompt.\r\n" +
                    "• Share one countdown timer between polls.\r\n" +
                    "• Add confirmation for audio, files and stickers shared by Mini Apps.\r\n" +
                    "• Reduce duplicate layout subscriptions for animated emoji.\r\n" +
                    "• Refresh Amugram styling in landscape and Continuum.\r\n" +
                    "• Mini Apps use the full window width in the two-pane layout.\r\n" +
                    "• Refresh chat avatars after account switching.\r\n" +
                    "• Fix animated stickers stopping when cells are reused.\r\n" +
                    "• Limit system notification text size.\r\n" +
                    "• Contained notification failures no longer overwrite crash records.\r\n" +
                    "• Fixed search selection during rapid taps.\r\n" +
                    "• Preserve video sticker sources across repeated updates.\r\n" +
                    "• Ignore stale support navigation responses.\r\n" +
                    "• Added diagnostics for embedded Mini App resources.\r\n" +
                    "• Fixed offsets for short search pages.\r\n" +
                    "• Ignore stale settings refresh responses.\r\n" +
                    "• Reuse video frame conversion parameters.\r\n" +
                    "• Ignore stale QR sign-in responses.\r\n" +
                    "• Preserve the previous video segment if camera switching fails.\r\n" +
                    "• Improved Mini App script loading diagnostics.\r\n" +
                    "• Disabled QUIC for Mini Apps after network errors on Lumia.\r\n" +
                    "• Fixed voice message position restoration when a cell updates.\r\n" +
                    "• Search loads a smaller first page.\r\n" +
                    "• Channel discussion navigation checks the linked chat.\r\n" +
                    "• Added diagnostics for Mini App script connection resets.\r\n" +
                    "• Mini Apps render web pages and support Windows selection; first load takes about 30 seconds.\r\n" +
                    "• Added a fallback when opening WebM fails.\r\n" +
                    "• Story drafts open for explicit review; publishing still requires user action.\r\n" +
                    "• Improved formatted text preview.\r\n" +
                    "• Fixed proxy timer cleanup.\r\n" +
                    "• Added the Amugram wave to the channel unmute button.\r\n" +
                    "• Expanded WNS notification registration diagnostics.\r\n" +
                    "• Reused the cached inline emoji playback snapshot.\r\n" +
                    "• Prepared text can be previewed and shared after recipient confirmation. Delivery receipts are returned to the bot.\r\n" +
                    "• Added previews for prepared photos, videos and GIFs before sending.\r\n" +
                    "• Faster navigation to the latest messages with the down button.\r\n" +
                    "• The global search chat-type menu now stays within the screen.\r\n" +
                    "• Removed an unnecessary wait before opening forum topics.\r\n" +
                    "• Forum topic rows are retained during refresh and scrolling is restored earlier.\r\n" +
                    "• Mini App QR scanning continues until closed.\r\n" +
                    "• Mini App story drafts validate download addresses and formats.\r\n" +
                    "• Hidden Mini Apps stop processing frames.\r\n" +
                    "• The down button scrolls loaded history immediately.\r\n" +
                    "• Added a decoder fallback for frozen WebM stickers.\r\n" +
                    "• Mini Apps can create shortcuts for supported Telegram links.\r\n" +
                    "• Mini Apps ask for confirmation before changing emoji status.\r\n" +
                    "• WNS registration can refresh during long sessions.\r\n" +
                    "• Fixed phone change fields on narrow screens.\r\n" +
                    "• Initial chat history yields time to render the interface.\r\n" +
                    "• Aligned the device storage heading with the free space text.\r\n" +
                    "• Mini Apps can open location settings and hide the keyboard.\r\n" +
                    "• Audio seeking is applied when the slider is released.\r\n" +
                    "• The account list is not reset when sessions are unchanged.\r\n" +
                    "• Simplified account names and enabled shortcuts for profile-launched main Mini Apps.\r\n" +
                    "• Added an Open button for bot apps, including Stickers.\r\n" +
                    "• The Mini App button is next to the message field; app buttons under messages now show an icon.\r\n" +
                    "• Opening a Mini App from a bot menu or message now asks for permission to share your name and ID.\r\n" +
                    "• Fixed video stickers appearing static while scrolling. Aligned the profile notification switch.\r\n" +
                    "• Fixed error handling for direct Mini App links.\r\n" +
                    "• Improved topic icon loading and stale chat navigation handling. Added video-note mask diagnostics.\r\n" +
                    "• Primary bot buttons now use the theme accent. Empty chat action caches are cleared.\r\n" +
                    "• Video-message masks are applied after loading. Unchanged chat positions no longer trigger index updates.\r\n" +
                    "• Centered the message composer. Mini App permissions now require an action on the current page.\r\n" +
                        "• Bot introductions now use compact text without a large photo card.\r\n" +
                    "• Added video-message mask diagnostics.\r\n" +
                    "• Mini App Stars invoices require confirmation. Unavailable regular checkout returns a failure response.\r\n" +
                    "• Corrected WNS registration in the package manifest.\r\n" +
                    "• Fixed story rendering scale.\r\n" +
                    "• Improved navigation to forum topics.\r\n" +
                    "• Bots with a Mini App show an Open button.\r\n" +
                    "• Improved sticker previews.\r\n" +
                    "• Fixed the media grid and cleanup of old avatars.\r\n" +
                    "• The scroll-to-bottom button responds faster.\r\n" +
                    "• Adjusted media date alignment and music player updates when switching accounts.\r\n" +
                    "• Fixed Mini App fullscreen exit and animation cleanup while scrolling.\r\n" +
                    "• Corrected device orientation delivery to Mini Apps, including units and event frequency.\r\n" +
                    "• Fixed Mini App header colors and notification handling across accounts.\r\n" +
                    "• Reduced waveform redraws during audio playback.\r\n" +
                    "• Fixed Mini App button colors and uncached sticker-set links.\r\n" +
                    "• Fixed typing status, seeking and round video player reconnection.\r\n" +
                    "• Removed Notification check diagnostic toasts. Updated the Mini App button.\r\n" +
                    "• Added notification fallback and rendering of Mini Apps while loading.\r\n" +
                    "• Fixed Mini App state delivery and full-size photo loading.\r\n" +
                    "• Improved private chat lookup and status updates.\r\n" +
                    "• Removed a redundant label in story profiles.\r\n" +
                    "• Improved Mini App game event compatibility.\r\n" +
                    "• Fixed jumping to the last forum message and GIF previews.\r\n\r\n" +
                    "Check the down button, video messages and Mini Apps.\r\n\r\n" +
                    "Report issues to @SwellLobster338\r\nhttps://swlbst.ru";
            }
        }
        public int Session => _session;

        private ulong? _versionLastStart;
        public ulong VersionLastStart
        {
            get
            {
                if (_versionLastStart == null)
                    _versionLastStart = GetValueOrDefault("LongVersion", 0UL);

                return _versionLastStart ?? 0;
            }
            private set
            {
                _versionLastStart = value;
                AddOrUpdateValue("LongVersion", value);
            }
        }

        public void UpdateVersion()
        {
            var version = GetAppVersion();
            VersionLastStart = ((ulong)version.Major << 48) | ((ulong)version.Minor << 32);
        }

        public static ulong CurrentVersion
        {
            get
            {
                var version = GetAppVersion();
                return ((ulong)version.Major << 48) | ((ulong)version.Minor << 32);
            }
        }

        public static Windows.ApplicationModel.PackageVersion GetAppVersion()
        {
            Windows.ApplicationModel.Package package = Windows.ApplicationModel.Package.Current;
            Windows.ApplicationModel.PackageId packageId = package.Id;
            return packageId.Version;
        }

        #endregion

        private ChatSettingsBase _chats;
        public ChatSettingsBase Chats
        {
            get
            {
                return _chats = _chats ?? new ChatSettingsBase(_own);
            }
        }

        private NotificationsSettings _notifications;
        public NotificationsSettings Notifications
        {
            get
            {
                return _notifications = _notifications ?? new NotificationsSettings(_container);
            }
        }

        private static StickersSettings _stickers;
        public StickersSettings Stickers
        {
            get
            {
                return _stickers = _stickers ?? new StickersSettings(_local);
            }
        }

        private static EmojiSettings _emoji;
        public EmojiSettings Emoji
        {
            get
            {
                return _emoji = _emoji ?? new EmojiSettings();
                // c# 8.0: return _emoji ??= new EmojiSettings();
            }
        }

        private AutoDownloadSettings _autoDownload;
        public AutoDownloadSettings AutoDownload
        {
            get
            {
                return _autoDownload = _autoDownload ?? new AutoDownloadSettings(_own.CreateContainer("AutoDownload", ApplicationDataCreateDisposition.Always));
            }
            set
            {
                _autoDownload = value ?? AutoDownloadSettings.Default;
                _autoDownload.Save(_own.CreateContainer("AutoDownload", ApplicationDataCreateDisposition.Always));
            }
        }

        private static AppearanceSettings _appearance;
        public AppearanceSettings Appearance
        {
            get
            {
                return _appearance = _appearance ?? new AppearanceSettings();
            }
        }

        private static DiagnosticsSettings _diagnostics;
        public DiagnosticsSettings Diagnostics
        {
            get
            {
                return _diagnostics = _diagnostics ?? new DiagnosticsSettings();
            }
        }

        private FiltersSettings _filters;
        public FiltersSettings Filters
        {
            get
            {
                return _filters = _filters ?? new FiltersSettings(_own);
            }
        }

        private static PasscodeLockSettings _passcodeLock;
        public PasscodeLockSettings PasscodeLock
        {
            get
            {
                return _passcodeLock = _passcodeLock ?? new PasscodeLockSettings();
            }
        }

        private static PlaybackSettings _playback;
        public PlaybackSettings Playback
        {
            get
            {
                return _playback = _playback ?? new PlaybackSettings(_local);
            }
        }

        private static VoIPSettings _voip;
        public VoIPSettings VoIP
        {
            get
            {
                return _voip = _voip ?? new VoIPSettings();
            }
        }

        private string _filesDirectory;
        public string FilesDirectory
        {
            get
            {
                if (_filesDirectory == null)
                    _filesDirectory = GetValueOrDefault("FilesDirectory", null as string);

                return _filesDirectory;
            }
            set
            {
                _filesDirectory = value;
                AddOrUpdateValue("FilesDirectory", value);
            }
        }

        private int? _verbosityLevel;
        public int VerbosityLevel
        {
            get
            {
                if (_verbosityLevel == null)
#if DEBUG
                    // Public phone betas need useful startup logs, not full TDLib
                    // message/update dumps on every reconnect. Higher levels remain opt-in.
                    _verbosityLevel = GetValueOrDefault(_local, "VerbosityLevel", 1);

                return _verbosityLevel ?? 1;
#else
                    _verbosityLevel = GetValueOrDefault(_local, "VerbosityLevel", 0);

                return _verbosityLevel ?? 0;
#endif
            }
            set
            {
                _verbosityLevel = value;
                AddOrUpdateValue(_local, "VerbosityLevel", value);
            }
        }

        private bool? _useTestDC;
        public bool UseTestDC
        {
            get
            {
                if (_useTestDC == null)
                    _useTestDC = GetValueOrDefault(_own, "UseTestDC", false);

                return _useTestDC ?? false;
            }
            set
            {
                _useTestDC = value;
                AddOrUpdateValue(_own, "UseTestDC", value);
            }
        }

        private long? _userId;
        private void UpdateSessionRoute(string prefix, long previousId, long currentId)
        {
            if (_local == null)
            {
                return;
            }

            if (previousId > 0 && previousId != currentId)
            {
                _local.Values.Remove(prefix + previousId);
            }

            if (currentId > 0)
            {
                AddOrUpdateValue(_local, prefix + currentId, Session);
            }
        }

        public long UserId
        {
            get
            {
                if (_userId == null)
                    _userId = GetValueOrDefault(_own, "UserId", 0L);

                return _userId ?? 0;
            }
            set
            {
                var previousId = UserId;
                _userId = value;
                UpdateSessionRoute("User", previousId, value);
                AddOrUpdateValue(_own, "UserId", value);
            }
        }

        private long? _pushReceiverId;
        public long PushReceiverId
        {
            get
            {
                if (_pushReceiverId == null)
                    _pushReceiverId = GetValueOrDefault(_own, "PushReceiverId", 0L);

                return _pushReceiverId ?? 0L;
            }
            set
            {
                var previousId = PushReceiverId;
                _pushReceiverId = value;
                UpdateSessionRoute("PushReceiverId", previousId, value);
                AddOrUpdateValue(_own, "PushReceiverId", value);
            }
        }

        private static int? _distanceUnits;
        public DistanceUnits DistanceUnits
        {
            get
            {
                if (_distanceUnits == null)
                    _distanceUnits = GetValueOrDefault("DistanceUnits", 0);

                return (DistanceUnits)(_distanceUnits ?? 0);
            }
            set
            {
                _distanceUnits = (int)value;
                AddOrUpdateValue("DistanceUnits", (int)value);
            }
        }

        private static double? _dialogsWidthRatio;
        public double DialogsWidthRatio
        {
            get
            {
                if (_dialogsWidthRatio == null)
                    _dialogsWidthRatio = GetValueOrDefault(_local, "DialogsWidthRatio", 5d / 14d);

                return _dialogsWidthRatio ?? 5d / 14d;
            }
            set
            {
                _dialogsWidthRatio = value;
                AddOrUpdateValue(_local, "DialogsWidthRatio", value);
            }
        }

        private bool? _isSidebarOpen;
        public bool IsSidebarOpen
        {
            get
            {
                if (_isSidebarOpen == null)
                    _isSidebarOpen = GetValueOrDefault(_local, "IsSidebarOpen", true);

                return _isSidebarOpen ?? true;
            }
            set
            {
                _isSidebarOpen = value;
                AddOrUpdateValue(_local, "IsSidebarOpen", value);
            }
        }

        private static bool? _isAdaptiveWideEnabled;
        public bool IsAdaptiveWideEnabled
        {
            get
            {
                if (_isAdaptiveWideEnabled == null)
                    _isAdaptiveWideEnabled = GetValueOrDefault(_local, "IsAdaptiveWideEnabled", false);

                return _isAdaptiveWideEnabled ?? false;
            }
            set
            {
                _isAdaptiveWideEnabled = value;
                AddOrUpdateValue(_local, "IsAdaptiveWideEnabled", value);
            }
        }
        private static bool? _showRecentFiles;
        public bool ShowRecentFiles
        {
            get
            {
                if (_showRecentFiles == null)
                    _showRecentFiles = GetValueOrDefault(_local, "ShowRecentFiles", true);

                return _showRecentFiles ?? true;
            }
            set
            {
                _showRecentFiles = value;
                AddOrUpdateValue(_local, "ShowRecentFiles", value);
            }
        }

        private static bool? _isTrayVisible;
        public bool IsTrayVisible
        {
            get
            {
                if (_isTrayVisible == null)
                    _isTrayVisible = GetValueOrDefault(_local, "IsTrayVisible", true);

                return _isTrayVisible ?? true;
            }
            set
            {
                _isTrayVisible = value;
                AddOrUpdateValue(_local, "IsTrayVisible", value);
            }
        }

        private static bool? _isLaunchMinimized;
        public bool IsLaunchMinimized
        {
            get
            {
                if (_isLaunchMinimized == null)
                    _isLaunchMinimized = GetValueOrDefault(_local, "IsLaunchMinimized", false);

                return _isLaunchMinimized ?? false;
            }
            set
            {
                _isLaunchMinimized = value;
                AddOrUpdateValue(_local, "IsLaunchMinimized", value);
            }
        }

        private static bool? _useThreeLinesLayout;
        public bool UseThreeLinesLayout
        {
            get
            {
                if (_useThreeLinesLayout == null)
                    _useThreeLinesLayout = GetValueOrDefault(_local, "UseThreeLinesLayout", false);

                return _useThreeLinesLayout ?? false;
            }
            set
            {
                _useThreeLinesLayout = value;
                AddOrUpdateValue(_local, "UseThreeLinesLayout", value);
            }
        }

        private static bool? _collapseArchivedChats;
        public bool CollapseArchivedChats
        {
            get
            {
                if (_collapseArchivedChats == null)
                    _collapseArchivedChats = GetValueOrDefault(_local, "CollapseArchivedChats", false);

                return _collapseArchivedChats ?? false;
            }
            set
            {
                _collapseArchivedChats = value;
                AddOrUpdateValue(_local, "CollapseArchivedChats", value);
            }
        }

        private static bool? _isAccountsSelectorExpanded;
        public bool IsAccountsSelectorExpanded
        {
            get
            {
                if (_isAccountsSelectorExpanded == null)
                    _isAccountsSelectorExpanded = GetValueOrDefault(_local, "IsAccountsSelectorExpanded", false);

                return _isAccountsSelectorExpanded ?? false;
            }
            set
            {
                _isAccountsSelectorExpanded = value;
                AddOrUpdateValue(_local, "IsAccountsSelectorExpanded", value);
            }
        }

        private static bool? _isAllAccountsNotifications;
        public bool IsAllAccountsNotifications
        {
            get
            {
                if (_isAllAccountsNotifications == null)
                    _isAllAccountsNotifications = GetValueOrDefault(_local, "IsAllAccountsNotifications", true);

                return _isAllAccountsNotifications ?? true;
            }
            set
            {
                _isAllAccountsNotifications = value;
                AddOrUpdateValue(_local, "IsAllAccountsNotifications", value);
            }
        }

        private static bool? _isLeftTabsEnabled;
        public bool IsLeftTabsEnabled
        {
            get
            {
                if (_isLeftTabsEnabled == null)
                    _isLeftTabsEnabled = GetValueOrDefault(_local, "IsLeftTabsEnabled", false);

                return _isLeftTabsEnabled ?? false;
            }
            set
            {
                _isLeftTabsEnabled = value;
                AddOrUpdateValue(_local, "IsLeftTabsEnabled", value);
            }
        }

        private static bool? _autocorrectWords;
        public bool AutocorrectWords
        {
            get
            {
                if (_autocorrectWords == null)
                    _autocorrectWords = GetValueOrDefault(_local, "AutocorrectWords", true);

                return _autocorrectWords ?? true;
            }
            set
            {
                _autocorrectWords = value;
                AddOrUpdateValue(_local, "AutocorrectWords", value);
            }
        }

        private static bool? _highlightWords;
        public bool HighlightWords
        {
            get
            {
                if (_highlightWords == null)
                    _highlightWords = GetValueOrDefault(_local, "HighlightWords", true);

                return _highlightWords ?? true;
            }
            set
            {
                _highlightWords = value;
                AddOrUpdateValue(_local, "HighlightWords", value);
            }
        }

        private bool? _isSendByEnterEnabled;
        public bool IsSendByEnterEnabled
        {
            get
            {
                if (_isSendByEnterEnabled == null)
                    _isSendByEnterEnabled = GetValueOrDefault("IsSendByEnterEnabled", true);

                return _isSendByEnterEnabled ?? true;
            }
            set
            {
                _isSendByEnterEnabled = value;
                AddOrUpdateValue("IsSendByEnterEnabled", value);
            }
        }

        private bool? _isTextFormattingVisible;
        public bool IsTextFormattingVisible
        {
            get
            {
                if (_isTextFormattingVisible == null)
                    _isTextFormattingVisible = GetValueOrDefault("IsTextFormattingVisible", false);

                return _isTextFormattingVisible ?? false;
            }
            set
            {
                _isTextFormattingVisible = value;
                AddOrUpdateValue("IsTextFormattingVisible", value);
            }
        }

        private bool? _isReplaceEmojiEnabled;
        public bool IsReplaceEmojiEnabled
        {
            get
            {
                if (_isReplaceEmojiEnabled == null)
                    _isReplaceEmojiEnabled = GetValueOrDefault("IsReplaceEmojiEnabled", true);

                return _isReplaceEmojiEnabled ?? true;
            }
            set
            {
                _isReplaceEmojiEnabled = value;
                AddOrUpdateValue("IsReplaceEmojiEnabled", value);
            }
        }

        private static bool? _isLargeEmojiEnabled;
        public bool IsLargeEmojiEnabled
        {
            get
            {
                if (_isLargeEmojiEnabled == null)
                    _isLargeEmojiEnabled = GetValueOrDefault(_local, "IsLargeEmojiEnabled", true);

                return _isLargeEmojiEnabled ?? true;
            }
            set
            {
                _isLargeEmojiEnabled = value;
                AddOrUpdateValue(_local, "IsLargeEmojiEnabled", value);
            }
        }

        private bool? _isContactsSyncEnabled;
        public bool IsContactsSyncEnabled
        {
            get
            {
                if (_isContactsSyncEnabled == null)
                    _isContactsSyncEnabled = GetValueOrDefault("IsContactsSyncEnabled", true);

                return _isContactsSyncEnabled ?? true;
            }
            set
            {
                _isContactsSyncEnabled = value;
                AddOrUpdateValue("IsContactsSyncEnabled", value);
            }
        }

        private bool? _isContactsSyncRequested;
        public bool IsContactsSyncRequested
        {
            get
            {
                if (_isContactsSyncRequested == null)
                    _isContactsSyncRequested = GetValueOrDefault("IsContactsSyncRequested", false);

                return _isContactsSyncRequested ?? false;
            }
            set
            {
                _isContactsSyncRequested = value;
                AddOrUpdateValue("IsContactsSyncRequested", value);
            }
        }

        private bool? _isContactsSortedByEpoch;
        public bool IsContactsSortedByEpoch
        {
            get
            {
                if (_isContactsSortedByEpoch == null)
                    _isContactsSortedByEpoch = GetValueOrDefault("IsContactsSortedByEpoch", true);

                return _isContactsSortedByEpoch ?? true;
            }
            set
            {
                _isContactsSortedByEpoch = value;
                AddOrUpdateValue("IsContactsSortedByEpoch", value);
            }
        }

        private bool? _isSecretPreviewsEnabled;
        public bool IsSecretPreviewsEnabled
        {
            get
            {
                if (_isSecretPreviewsEnabled == null)
                    _isSecretPreviewsEnabled = GetValueOrDefault("IsSecretPreviewsEnabled", false);

                return _isSecretPreviewsEnabled ?? true;
            }
            set
            {
                _isSecretPreviewsEnabled = value;
                AddOrUpdateValue("IsSecretPreviewsEnabled", value);
            }
        }

        private bool? _isAutoPlayEnabled;
        public bool IsAutoPlayAnimationsEnabled
        {
            get
            {
                if (_isAutoPlayEnabled == null)
                    _isAutoPlayEnabled = GetValueOrDefault("IsAutoPlayEnabled", true);

                return _isAutoPlayEnabled ?? true;
            }
            set
            {
                _isAutoPlayEnabled = value;
                AddOrUpdateValue("IsAutoPlayEnabled", value);
            }
        }

        private bool? _isAutoPlayVideosEnabled;
        public bool IsAutoPlayVideosEnabled
        {
            get
            {
                if (_isAutoPlayVideosEnabled == null)
                    _isAutoPlayVideosEnabled = GetValueOrDefault("IsAutoPlayVideosEnabled", true);

                return _isAutoPlayVideosEnabled ?? true;
            }
            set
            {
                _isAutoPlayVideosEnabled = value;
                AddOrUpdateValue("IsAutoPlayVideosEnabled", value);
            }
        }

        private bool? _isSendGrouped;
        public bool IsSendGrouped
        {
            get
            {
                if (_isSendGrouped == null)
                    _isSendGrouped = GetValueOrDefault("IsSendGrouped", true);

                return _isSendGrouped ?? true;
            }
            set
            {
                _isSendGrouped = value;
                AddOrUpdateValue("IsSendGrouped", value);
            }
        }

        private bool? _isStreamingEnabled;
        public bool IsStreamingEnabled
        {
            get
            {
                if (_isStreamingEnabled == null)
                    _isStreamingEnabled = GetValueOrDefault("IsStreamingEnabled", true);

                return _isStreamingEnabled ?? true;
            }
            set
            {
                _isStreamingEnabled = value;
                AddOrUpdateValue("IsStreamingEnabled", value);
            }
        }

        private static double? _volumeLevel;
        public double VolumeLevel
        {
            get
            {
                if (_volumeLevel == null)
                    _volumeLevel = GetValueOrDefault("VolumeLevel", 1d);

                return _volumeLevel ?? 1d;
            }
            set
            {
                _volumeLevel = value;
                AddOrUpdateValue("VolumeLevel", value);
            }
        }

        private static Vector2? _pencil;
        public Vector2 Pencil
        {
            get
            {
                if (_pencil == null)
                {
                    var offset = GetValueOrDefault(_local, "PencilOffset", 1f);
                    var thickness = GetValueOrDefault(_local, "PencilThickness", 0.22f);

                    _pencil = new Vector2(offset, thickness);
                }

                return _pencil ?? new Vector2(1f, 0.22f);
            }
            set
            {
                _pencil = value;
                AddOrUpdateValue(_local, "PencilOffset", value.X);
                AddOrUpdateValue(_local, "PencilThickness", value.Y);
            }
        }

        private int? _lastMessageTtl;
        public int LastMessageTtl
        {
            get
            {
                if (_lastMessageTtl == null)
                    _lastMessageTtl = GetValueOrDefault("LastMessageTtl", 7);

                return _lastMessageTtl ?? 7;
            }
            set
            {
                _lastMessageTtl = value;
                AddOrUpdateValue("LastMessageTtl", value);
            }
        }

        private int? _previousSession;
        public int PreviousSession
        {
            get
            {
                if (_previousSession == null)
                    _previousSession = GetValueOrDefault(_local, "PreviousSession", 0);

                return _activeSession ?? 0;
            }
            set
            {
                _previousSession = value;
                AddOrUpdateValue(_local, "PreviousSession", value);
            }
        }

        private int? _activeSession;
        public int ActiveSession
        {
            get
            {
                if (_activeSession == null)
                    _activeSession = GetValueOrDefault(_local, "SelectedAccount", 0);

                return _activeSession ?? 0;
            }
            set
            {
                _activeSession = value;
                AddOrUpdateValue(_local, "SelectedAccount", value);
            }
        }

        private string _languagePackId;
        public string LanguagePackId
        {
            get
            {
                if (_languagePackId == null)
                    _languagePackId = GetValueOrDefault(_local, "LanguagePackId", ApplicationLanguages.Languages[0].Split('-').First());

                return _languagePackId;
            }
            set
            {
                _languagePackId = value;
                AddOrUpdateValue(_local, "LanguagePackId", value);
            }
        }

        private string _languagePluralId;
        public string LanguagePluralId
        {
            get
            {
                if (_languagePluralId == null)
                    _languagePluralId = GetValueOrDefault(_local, "LanguagePluralId", ApplicationLanguages.Languages[0].Split('-').First());

                return _languagePluralId;
            }
            set
            {
                _languagePluralId = value;
                AddOrUpdateValue(_local, "LanguagePluralId", value);
            }
        }

        private string _languageShownId;
        public string LanguageShownId
        {
            get
            {
                if (_languageShownId == null)
                    _languageShownId = GetValueOrDefault<string>(_local, "LanguageShownId", null);

                return _languageShownId;
            }
            set
            {
                _languageShownId = value;
                AddOrUpdateValue(_local, "LanguageShownId", value);
            }
        }

        private string _pushToken;
        public string PushToken
        {
            get
            {
                if (_pushToken == null)
                    _pushToken = GetValueOrDefault<string>("ChannelUri", null);

                return _pushToken;
            }
            set
            {
                _pushToken = value;
                AddOrUpdateValue("ChannelUri", value);
            }
        }

        private long? _pushRegisteredUnixTime;
        public long PushRegisteredUnixTime
        {
            get
            {
                if (_pushRegisteredUnixTime == null)
                    _pushRegisteredUnixTime = GetValueOrDefault(_own, "PushRegisteredUnixTime", 0L);
                return _pushRegisteredUnixTime ?? 0L;
            }
            set
            {
                _pushRegisteredUnixTime = value;
                AddOrUpdateValue(_own, "PushRegisteredUnixTime", value);
            }
        }

        private libtgvoip.DataSavingMode? _useLessData;
        public libtgvoip.DataSavingMode UseLessData
        {
            get
            {
                if (_useLessData == null)
                    _useLessData = (libtgvoip.DataSavingMode)GetValueOrDefault("UseLessData", 0);

                return _useLessData ?? libtgvoip.DataSavingMode.Never;
            }
            set
            {
                _useLessData = value;
                AddOrUpdateValue("UseLessData", (int)value);
            }
        }

        private bool? _createAndSaveGifThumbnails;
        public bool CreateAndSaveGifThumbnails
        {
            get
            {
                if (_createAndSaveGifThumbnails == null)
                    _createAndSaveGifThumbnails = GetValueOrDefault("CreateAndSaveGifThumbnails", true);

                return _createAndSaveGifThumbnails ?? true;
            }
            set
            {
                _createAndSaveGifThumbnails = value;
                AddOrUpdateValue("CreateAndSaveGifThumbnails", value);
            }
        }

        private bool? _saveCameraMediaInGallery;
        public bool SaveCameraMediaInGallery
        {
            get
            {
                if (_saveCameraMediaInGallery == null)
                    _saveCameraMediaInGallery = GetValueOrDefault("SaveCameraMediaInGallery", true);

                return _saveCameraMediaInGallery ?? true;
            }
            set
            {
                _saveCameraMediaInGallery = value;
                AddOrUpdateValue("SaveCameraMediaInGallery", value);
            }
        }

        public void SetChatPinnedMessage(long chatId, long messageId)
        {
            var container = _own.CreateContainer("PinnedMessages", ApplicationDataCreateDisposition.Always);
            AddOrUpdateValue(container, $"{chatId}", messageId);
        }

        public long GetChatPinnedMessage(long chatId)
        {
            var container = _own.CreateContainer("PinnedMessages", ApplicationDataCreateDisposition.Always);
            return GetValueOrDefault(container, $"{chatId}", 0L);
        }

        public void CleanUp()
        {
            // Here should be cleaned up all the settings that are shared with background tasks.
            _useLessData = null;
        }

        public new void Clear()
        {
            // Capture the route keys before clearing the session values. Reading
            // either property afterwards would return its default and leave a
            // stale toast/WNS activation route in the global LocalSettings map.
            var userId = UserId;
            var pushReceiverId = PushReceiverId;

            _container.Values.Clear();

            if (_own != null)
            {
                _own.Values.Clear();
            }

            if (_local != null)
            {
                UpdateSessionRoute("User", userId, 0);
                UpdateSessionRoute("PushReceiverId", pushReceiverId, 0);
            }

            _userId = 0;
            _pushReceiverId = 0;
            _pushToken = null;
            _pushRegisteredUnixTime = 0;
        }
    }

    public class ChatSettingsBase : SettingsServiceBase
    {
        public ChatSettingsBase(ApplicationDataContainer container = null)
            : base(container)
        {
        }

        public object this[long chatId, long threadId, ChatSetting key]
        {
            //get => GetValueOrDefault<object>(chatId + key, null);
            set => AddOrUpdateValue(ConvertToKey(chatId, threadId, key), value);
        }

        public bool TryRemove<T>(long chatId, long threadId, ChatSetting key, out T value)
        {
            if (_container.Values.ContainsKey(ConvertToKey(chatId, threadId, key)))
            {
                value = (T)_container.Values[ConvertToKey(chatId, threadId, key)];
                _container.Values.Remove(ConvertToKey(chatId, threadId, key));
                return true;
            }

            value = default;
            return false;
        }

        private string ConvertToKey(long chatId, long threadId, ChatSetting setting)
        {
            if (threadId != 0)
            {
                return $"{chatId}{threadId}{setting}";
            }

            return $"{chatId}{setting}";
        }
    }

    public enum ChatSetting
    {
        Index,
        Pixel,
        ReadInboxMaxId
    }
}
