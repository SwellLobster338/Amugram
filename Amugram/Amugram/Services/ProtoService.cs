using Amugram.Controls;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Entities;
using Windows.Storage;

namespace Amugram.Services
{
    public interface IProtoService : ICacheService
    {
        ModernFeaturesStore ModernFeatures { get; }
        bool TryInitialize();

        BaseObject Execute(Function function);

        //void Send(Function function);
        //void Send(Function function, ClientResultHandler handler);
        void Send(Function function, Action<BaseObject> handler = null);
        Task<BaseObject> SendAsync(Function function);

        ProfileAccentColor GetProfileAccentColor(int profileAccentColorId);
        IList<ProfileAccentColor> GetAvailableProfileAccentColors();

        Task<BaseObject> CheckChatInviteLinkAsync(string inviteLink);

        Task<StorageFile> GetFileAsync(File file);

        void DownloadFile(int fileId, int priority, int offset = 0, int limit = 0, bool synchronous = false);
        void CancelDownloadFile(int fileId, bool onlyIfPending = false);
        bool IsDownloadFileCanceled(int fileId);

        Task<Chats> GetChatListAsync(ChatList chatList, int offset, int limit);

        int SessionId { get; }

        Client Client { get; }
    }

    public interface ICacheService
    {
        IOptionsService Options { get; }
        JsonValueObject Config { get; }

        IList<ChatFolderInfo> ChatFilters { get; }

        IList<string> AnimationSearchEmojis { get; }
        string AnimationSearchProvider { get; }

        Background GetSelectedBackground(bool darkTheme);
        Background SelectedBackground { get; }

        AuthorizationState GetAuthorizationState();
        AuthorizationState AuthorizationState { get; }
        ConnectionState GetConnectionState();

        string GetTitle(Chat chat, bool tiny = false);
        string GetTitle(MessageForwardInfo info);

        Chat GetChat(long id);
        IList<Chat> GetChats(IList<long> ids);

        IDictionary<MessageSender, ChatAction> GetChatActions(long id);

        bool IsSavedMessages(User user);
        bool IsSavedMessages(Chat chat);

        bool IsRepliesChat(Chat chat);

        bool IsChatAccessible(Chat chat);

        bool CanPostMessages(Chat chat);

        BaseObject GetMessageSender(MessageSender sender);

        bool TryGetChat(long chatId, out Chat chat);
        bool TryGetChat(MessageSender sender, out Chat value);
        bool TryGetChatFromUser(long userId, out Chat chat);
        bool TryGetChatFromSecret(int secretId, out Chat chat);

        SecretChat GetSecretChat(int id);
        SecretChat GetSecretChat(Chat chat);
        SecretChat GetSecretChatForUser(long id);

        User GetUser(Chat chat);
        User GetUser(long id);
        bool TryGetUser(long id, out User value);
        bool TryGetUser(Chat chat, out User value);
        bool TryGetUser(MessageSender sender, out User value);

        UserFullInfo GetUserFull(long id);
        UserFullInfo GetUserFull(Chat chat);
        IList<User> GetUsers(IList<long> ids);

        BasicGroup GetBasicGroup(long id);
        BasicGroup GetBasicGroup(Chat chat);
        bool TryGetBasicGroup(long id, out BasicGroup value);
        bool TryGetBasicGroup(Chat chat, out BasicGroup value);

        BasicGroupFullInfo GetBasicGroupFull(long id);
        BasicGroupFullInfo GetBasicGroupFull(Chat chat);
        bool TryGetBasicGroupFull(long id, out BasicGroupFullInfo value);
        bool TryGetBasicGroupFull(Chat chat, out BasicGroupFullInfo value);

        Supergroup GetSupergroup(long id);
        Supergroup GetSupergroup(Chat chat);
        bool TryGetSupergroup(long id, out Supergroup value);
        bool TryGetSupergroup(Chat chat, out Supergroup value);

        SupergroupFullInfo GetSupergroupFull(long id);
        SupergroupFullInfo GetSupergroupFull(Chat chat);

        Community GetCommunity(long id);
        CommunityFullInfo GetCommunityFull(long id);
        bool TryGetCommunityFull(long id, out CommunityFullInfo value);

        bool IsAnimationSaved(int id);
        bool IsStickerFavorite(int id);
        bool IsStickerSetInstalled(long id);

        ChatListUnreadCount GetUnreadCount(ChatList chatList);
        void SetUnreadCount(ChatList chatList, UpdateUnreadChatCount chatCount = null, UpdateUnreadMessageCount messageCount = null);

        int GetNotificationSettingsMuteFor(Chat chat);
        ScopeNotificationSettings GetScopeNotificationSettings(Chat chat);

        Task<StickerSet> GetAnimatedSetAsync(AnimatedSetType type);
        bool TryGetAnimatedSet(AnimatedSetType type, out StickerSet set);
        bool IsDiceEmoji(string text, out string dice);
    }

    public partial class ProtoService : IProtoService, ClientResultHandler
    {
        private Client _client;
        public Task InitializationTask { get; private set; }

        private readonly int _session;

        private readonly IDeviceInfoService _deviceInfoService;
        private readonly ISettingsService _settings;
        private readonly IOptionsService _options;
        private readonly ILocaleService _locale;
        private readonly IEventAggregator _aggregator;

        private readonly Lazy<ModernFeaturesStore> _modernFeatures =
            new Lazy<ModernFeaturesStore>(() => new ModernFeaturesStore());
        public ModernFeaturesStore ModernFeatures => _modernFeatures.Value;
        private readonly Dictionary<long, Chat> _chats = new Dictionary<long, Chat>();
        private readonly ConcurrentDictionary<long, long> _privateChatByUser = new ConcurrentDictionary<long, long>();
        private readonly ConcurrentDictionary<long, ConcurrentDictionary<MessageSender, ChatAction>> _chatActions = new ConcurrentDictionary<long, ConcurrentDictionary<MessageSender, ChatAction>>();

        private readonly Dictionary<int, SecretChat> _secretChats = new Dictionary<int, SecretChat>();

        private readonly Dictionary<long, User> _users = new Dictionary<long, User>();
        private readonly Dictionary<long, UserFullInfo> _usersFull = new Dictionary<long, UserFullInfo>();

        private readonly Dictionary<long, BasicGroup> _basicGroups = new Dictionary<long, BasicGroup>();
        private readonly Dictionary<long, BasicGroupFullInfo> _basicGroupsFull = new Dictionary<long, BasicGroupFullInfo>();

        private readonly Dictionary<long, Supergroup> _supergroups = new Dictionary<long, Supergroup>();
        private readonly Dictionary<long, SupergroupFullInfo> _supergroupsFull = new Dictionary<long, SupergroupFullInfo>();

        // Community updates arrive on TDLib's receive thread while pages can read
        // them on the UI thread. Keep these small feature caches concurrent.
        private readonly ConcurrentDictionary<long, Community> _communities = new ConcurrentDictionary<long, Community>();
        private readonly ConcurrentDictionary<long, CommunityFullInfo> _communitiesFull = new ConcurrentDictionary<long, CommunityFullInfo>();

        // TDLib publishes the profile palette as an update and has no palette
        // query in the shipped ARM32 API. Keep the latest server snapshot so the
        // settings UI can render only colors TDLib says are currently available.
        private readonly object _profileAccentColorsSync = new object();
        private ProfileAccentColor[] _profileAccentColors = Array.Empty<ProfileAccentColor>();
        private int[] _availableProfileAccentColorIds = Array.Empty<int>();
        private bool _hasProfileAccentColors;

        private readonly Dictionary<Type, ScopeNotificationSettings> _scopeNotificationSettings = new Dictionary<Type, ScopeNotificationSettings>();

        private readonly Dictionary<int, ChatListUnreadCount> _unreadCounts = new Dictionary<int, ChatListUnreadCount>();

        private readonly FlatFileContext<long> _chatsMap = new FlatFileContext<long>();
        private readonly FlatFileContext<long> _usersMap = new FlatFileContext<long>();

        private static void ForgetReplacedPhotoFiles(FlatFileContext<long> map, long owner,
            File oldSmall, File oldBig, File newSmall, File newBig)
        {
            void Forget(File file)
            {
                if (file == null || file.Id == newSmall?.Id || file.Id == newBig?.Id) return;
                // Remove only this owner's entry. A newer mapping may already exist.
                ((ICollection<KeyValuePair<int, long>>)map).Remove(new KeyValuePair<int, long>(file.Id, owner));
            }
            Forget(oldSmall);
            Forget(oldBig);
        }

        private StickerSet[] _animatedSet = new StickerSet[2] { null, null };
        private TaskCompletionSource<StickerSet>[] _animatedSetTask = new TaskCompletionSource<StickerSet>[2] { null, null };

        private IList<string> _diceEmojis;

        private IList<int> _savedAnimations;
        private IList<int> _favoriteStickers;
        private IList<long> _installedStickerSets;
        private IList<long> _installedMaskSets;

        private IList<ChatFolderInfo> _chatFilters = new ChatFolderInfo[0];

        private UpdateAnimationSearchParameters _animationSearchParameters;

        private AuthorizationState _authorizationState;
        private ConnectionState _connectionState;

        private JsonValueObject _config;

        private Background _selectedBackground;
        private Background _selectedBackgroundDark;

        private static Task _longRunningTask;
        private static readonly object _clientRunSync = new object();

        private string _databaseDirectory;
        private string _filesDirectory;
        private int _tdlibParametersGeneration;
        private readonly object _tdlibParametersSync = new object();
        private bool _tdlibParametersClientReady;
        private bool _tdlibParametersPending;
        private bool _tdlibParametersStarted;

        // Temporary on-device runtime diagnostics for the TDLib 1.8.67 port.
        // Keep these as simple counters/strings so the old UWP UI can inspect them
        // without touching TDLib collections from the UI thread.
        private int _diagUpdateCount;
        private long _diagProcessingTicks;
        private long _diagProcessingStarted;
        private volatile string _diagProcessingType = "-";
        private int _diagNewChatCount;
        private int _diagChatPositionCount;
        private int _diagChatAddedCount;
        private int _diagChatRemovedCount;
        private int _diagCachedChatCount;
        private int _diagUiChatCount;
        private int _diagCurrentStateCount;
        private long _diagMeId;
        private volatile string _diagGetChats = "-";
        private volatile string _diagLoadChats = "-";
        private volatile string _diagLastError = null;

        public void SetDiagnosticUiChatCount(int count)
        {
            Interlocked.Exchange(ref _diagUiChatCount, count);
        }

        public string GetRuntimeDiagnosticsLine1()
        {
            var connection = _connectionState?.GetType().Name ?? "null";
            if (connection.StartsWith("ConnectionState"))
            {
                connection = connection.Substring("ConnectionState".Length);
            }

            return $"Conn:{connection} G:{_diagGetChats} L:{_diagLoadChats} S:{Volatile.Read(ref _diagCurrentStateCount)}";
        }

        public string GetRuntimeDiagnosticsLine2()
        {
            var error = _diagLastError;
            if (!string.IsNullOrEmpty(error))
            {
                return $"ERR: {error}";
            }

            var publishError = EventAggregator.LastPublishError;
            if (!string.IsNullOrEmpty(publishError))
            {
                return $"EV:{publishError}";
            }

            return $"U:{Volatile.Read(ref _diagUpdateCount)} N:{Volatile.Read(ref _diagNewChatCount)} A:{Volatile.Read(ref _diagChatAddedCount)} P:{Volatile.Read(ref _diagChatPositionCount)} C:{Volatile.Read(ref _diagCachedChatCount)} UI:{Volatile.Read(ref _diagUiChatCount)}";
        }

        public ProtoService(int session, bool online, IDeviceInfoService deviceInfoService, ISettingsService settings, ILocaleService locale, IEventAggregator aggregator)
        {
            _session = session;
            _deviceInfoService = deviceInfoService;
            _settings = settings;
            _locale = locale;
            _options = new OptionsService(this);
            _aggregator = aggregator;

            Initialize(online);
        }

        public bool TryInitialize()
        {
            if (_authorizationState == null || _authorizationState is AuthorizationStateClosed)
            {
                Initialize();
                return true;
            }

            return false;
        }

        private void Initialize(bool online = true)
        {
            // Client.Create can take several seconds on ARM32 and performs native
            // initialization. Keep it off the dispatcher so the lightweight launch
            // surface and startup animation continue to respond.
            InitializationTask = Task.Run(() => InitializeCore(online));
        }

        private void InitializeCore(bool online)
        {
            StartupDiagnostics.Stage("TDLib.initialize.begin:" + _session);
#if DEBUG || AMUGRAM_DIAGNOSTICS
            StartupDiagnostics.RuntimeState = () => GetRuntimeDiagnosticsLine1() + " " + GetRuntimeDiagnosticsLine2()
                + " processingMs=" + (Interlocked.Read(ref _diagProcessingTicks) * 1000 / System.Diagnostics.Stopwatch.Frequency)
                + " current=" + _diagProcessingType + ":" + (Interlocked.Read(ref _diagProcessingStarted) == 0 ? 0
                    : (System.Diagnostics.Stopwatch.GetTimestamp() - Interlocked.Read(ref _diagProcessingStarted)) * 1000 / System.Diagnostics.Stopwatch.Frequency)
                + " " + StartupDiagnostics.GetChatRowRuntimeState()
                + " " + StartupDiagnostics.GetTdlibUpdateRuntimeState()
                + " inlineEmojiEntries=" + InlineEmojiPlayback.EntryCount
                + " inlineEmojiPlaying=" + InlineEmojiPlayback.PlayingCount;
#endif
            // TDLib's official UWP example starts the global receive loop before
            // creating a client. Old Amugram did this in the opposite order, which
            // can leave a newly-created client parked in WaitTdlibParameters.
            EnsureClientRunStarted();
            lock (_tdlibParametersSync)
            {
                _tdlibParametersClientReady = false;
                _tdlibParametersPending = false;
                _tdlibParametersStarted = false;
            }
            StartupDiagnostics.Stage("TDLib.client.create.begin:" + _session);
            _client = Client.Create(this);
            StartupDiagnostics.Stage("TDLib.client.create.done:" + _session);

            // TDLib's synchronous file logger can take 5–7 seconds to initialize on
            // the Lumia's slow storage. Do not hold the UI thread in the service
            // constructor: start the client first, then configure the same persistent
            // log stream on a worker while the startup shell remains responsive.
            Task.Run(() =>
            {
                try
                {
                    InitializeDiagnostics();
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Failure(ex, "TDLib.InitializeDiagnostics");
                }
            });

            _databaseDirectory = System.IO.Path.Combine(ApplicationData.Current.LocalFolder.Path, $"{_session}");
            _filesDirectory = _settings.FilesDirectory ?? _databaseDirectory;
            Interlocked.Increment(ref _tdlibParametersGeneration);

            // Follow TDLib's Android Java example: answer the explicit
            // WaitTdlibParameters authorization state. The state can arrive while
            // Client.Create is still returning, so release any pending state here.
            bool initializeParameters;
            lock (_tdlibParametersSync)
            {
                _tdlibParametersClientReady = true;
                initializeParameters = _tdlibParametersPending && !_tdlibParametersStarted;
                if (initializeParameters)
                {
                    _tdlibParametersPending = false;
                    _tdlibParametersStarted = true;
                }
            }
            if (initializeParameters)
            {
                StartupDiagnostics.Stage("TDLib.parameters.state-ready:" + _session);
                InitializeTdlibParameters();
            }

#if MOCKUP
            ProfilePhoto ProfilePhoto(string name)
            {
                return new ProfilePhoto(0, new Telegram.Td.Api.File(0, 0, 0, new LocalFile(System.IO.Path.Combine(Windows.ApplicationModel.Package.Current.InstalledLocation.Path, "Assets\\Mockup\\", name), true, true, false, true, 0, 0, 0), null), null);
            }

            ChatPhoto ChatPhoto(string name)
            {
                return new ChatPhoto(new Telegram.Td.Api.File(0, 0, 0, new LocalFile(System.IO.Path.Combine(Windows.ApplicationModel.Package.Current.InstalledLocation.Path, "Assets\\Mockup\\", name), true, true, false, true, 0, 0, 0), null), null);
            }

            _users[ 0] = new User( 0, "Jane",string.Empty,                  string.Empty, string.Empty, null,                               null,                   false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[ 1] = new User( 1, "Tyrion", "Lannister",                string.Empty, string.Empty, null,                               null,                   false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[ 2] = new User( 2, "Alena", "Shy",                       string.Empty, string.Empty, null,                               null,                   false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[ 3] = new User( 3, "Heisenberg", string.Empty,           string.Empty, string.Empty, null,                               null,                   false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[ 4] = new User( 4, "Bender", string.Empty,               string.Empty, string.Empty, null,                               null,                   false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[ 5] = new User( 5, "EVE", string.Empty,                  string.Empty, string.Empty, null,                               null,                   false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[16] = new User(16, "Nick", string.Empty,                 string.Empty, string.Empty, null,                               null,                   false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[ 7] = new User( 7, "Eileen", "Lockhard \uD83D\uDC99",    string.Empty, string.Empty, new UserStatusOnline(int.MaxValue), ProfilePhoto("a5.png"), false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[11] = new User(11, "Thomas", string.Empty,               string.Empty, string.Empty, null,                               ProfilePhoto("a3.png"), false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[ 9] = new User( 9, "Daenerys", string.Empty,             string.Empty, string.Empty, null,                               ProfilePhoto("a2.png"), false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[13] = new User(13, "Angela", "Merkel",                   string.Empty, string.Empty, null,                               ProfilePhoto("a1.png"), false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[10] = new User(10, "Julian", "Assange",                  string.Empty, string.Empty, null,                               null,                   false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[ 8] = new User( 8, "Pierre", string.Empty,               string.Empty, string.Empty, null,                               null,                   false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[17] = new User(17, "Alexmitter", string.Empty,           string.Empty, string.Empty, null,                               null,                   false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);
            _users[18] = new User(18, "Jaina", "Moore",                     string.Empty, string.Empty, null,                               null,                   false, false, false, false, string.Empty, false, true, new UserTypeRegular(), string.Empty);

            _secretChats[1] = new SecretChat(1, 7, new SecretChatStateReady(), false, 15, new byte[0], 75);

            _supergroups[0] = new Supergroup(0, string.Empty, 0, new ChatMemberStatusMember(), 0, false, false, false, false, true, true, string.Empty, false);
            _supergroups[1] = new Supergroup(1, string.Empty, 0, new ChatMemberStatusMember(), 0, false, false, false, false, true, false, string.Empty, false);
            _supergroups[2] = new Supergroup(2, string.Empty, 0, new ChatMemberStatusMember(), 7, false, false, false, false, false, false, string.Empty, false);
            _supergroups[3] = new Supergroup(3, string.Empty, 0, new ChatMemberStatusMember(), 0, false, false, false, false, false, false, string.Empty, false);

            int TodayDate(int hour, int minute)
            {
                var dateTime = DateTime.Now.Date.AddHours(hour).AddMinutes(minute);

                var dtDateTime = new DateTime(1970, 1, 1, 0, 0, 0, 0);
                DateTime.SpecifyKind(dtDateTime, DateTimeKind.Utc);

                return (int)(dateTime.ToUniversalTime() - dtDateTime).TotalSeconds;
            }

            int TuesdayDate()
            {
                var last = DateTime.Now;
                do
                {
                    last = last.AddDays(-1);
                }
                while (last.DayOfWeek != DayOfWeek.Tuesday);

                var dtDateTime = new DateTime(1970, 1, 1, 0, 0, 0, 0);
                DateTime.SpecifyKind(dtDateTime, DateTimeKind.Utc);

                return (int)(last.ToUniversalTime() - dtDateTime).TotalSeconds;
            }

            var lastMessage0  = new Message(long.MaxValue, 0,  0,  null, null, false, false, false, false, false, false, false, TodayDate(17, 07),  0, null, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, new MessageText(new FormattedText("Great news everyone! Amugram X is now available in the Microsoft Store", new TextEntity[0]), null), null);
            var lastMessage1  = new Message(long.MaxValue, 1,  1,  null, null, false, false, false, false, false, false, false, TodayDate(15, 34),  0, null, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, new MessageText(new FormattedText("Well I do help animals. Maybe I'll have a few cats in my new luxury apartment. 😊", new TextEntity[0]), null), null);
            var lastMessage2  = new Message(long.MaxValue, 2,  2,  null, null, false, false, false, false, false, false, false, TodayDate(18, 12),  0, null, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, new MessageText(new FormattedText("Sometimes possession is an abstract concept. They took my purse, but the...", new TextEntity[0]), null), null);
            var lastMessage3  = new Message(long.MaxValue, 3,  3,  null, null, false, false, false, false, false, false, false, TodayDate(18, 00),  0, null, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, new MessageSticker(new Sticker(0, 0, 0, "😍", false, false, null, null, null)), null);
            var lastMessage4  = new Message(long.MaxValue, 4,  4,  null, null, false, false, false, false, false, false, false, TodayDate(17, 23),  0, null, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, new MessageText(new FormattedText("Thanks, Telegram helps me a lot. You have my financial support if you need more servers.", new TextEntity[0]), null), null);
            var lastMessage5  = new Message(long.MaxValue, 5,  5,  null, null, false, false, false, false, false, false, false, TodayDate(15, 10),  0, null, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, new MessageText(new FormattedText("I looove new Surfaces! If fact, they invited me to a focus group.", new TextEntity[0]), null), null);
            var lastMessage6  = new Message(long.MaxValue, 6,  6,  null, null, false, false, false, false, false, false, false, TodayDate(12, 53),  0, null, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, new MessageText(new FormattedText("Telegram just updated their iOS app!", new TextEntity[0]), null), null);
            var lastMessage7  = new Message(long.MaxValue, 7,  7,  null, null, false, false, false, false, false, false, false, TuesdayDate(),      0, null, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, new MessageDocument(new Document("LaserBlastSafetyGuide.pdf", string.Empty, null, null, null), new FormattedText(string.Empty, new TextEntity[0])), null);
            var lastMessage8  = new Message(long.MaxValue, 8,  8,  null, null, false, false, false, false, false, false, false, TuesdayDate(),      0, null, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, new MessageText(new FormattedText("It's impossible.", new TextEntity[0]), null), null);
            var lastMessage9  = new Message(long.MaxValue, 9,  9,  null, null, false, false, false, false, false, false, false, TuesdayDate(),      0, null, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, new MessageText(new FormattedText("Hola!", new TextEntity[0]), null), null);
            var lastMessage10 = new Message(long.MaxValue, 17, 12, null, null, false, false, false, false, false, false, false, TuesdayDate(),      0, null, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, new MessageText(new FormattedText("Let's design more robust memes", new TextEntity[0]), null), null);
            var lastMessage11 = new Message(long.MaxValue, 18, 13, null, null, false, false, false, false, false, false, false, TuesdayDate(),      0, null, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, new MessageText(new FormattedText("What?! 😱", new TextEntity[0]), null), null);

            var permissions = Amugram.Common.TdExtensions.CreateLegacyChatPermissions(true, true, true, true, true, true, true, true);

            _chats[ 0] = new Chat( 0, new ChatTypeSupergroup(0, true),      "Amugram News",     ChatPhoto("a0.png"),    permissions, lastMessage0,     new[] { new ChatPosition(new ChatListMain(), long.MaxValue - 0,  true,  null) },    false, false, false, false, false, false, 0, 0, 0, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true),             null, 0, 0, null, string.Empty);
            _chats[ 1] = new Chat( 1, new ChatTypePrivate(0),               "Jane",             ChatPhoto("a6.png"),    permissions, lastMessage1,     new[] { new ChatPosition(new ChatListMain(), long.MaxValue - 1,  true,  null) },    false, false, false, false, false, false, 0, 0, 0, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true),             null, 0, 0, null, string.Empty);
            _chats[ 2] = new Chat( 2, new ChatTypePrivate(1),               "Tyrion Lannister", null,                   permissions, lastMessage2,     new[] { new ChatPosition(new ChatListMain(), long.MaxValue - 2,  false, null) },    false, false, false, false, false, false, 1, 0, 0, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true),             null, 0, 0, null, string.Empty);
            _chats[ 3] = new Chat( 3, new ChatTypePrivate(2),               "Alena Shy",        ChatPhoto("a7.png"),    permissions, lastMessage3,     new[] { new ChatPosition(new ChatListMain(), long.MaxValue - 3,  false, null) },    false, false, false, false, false, false, 0, 0, 0, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true),             null, 0, 0, null, string.Empty);
            _chats[ 4] = new Chat( 4, new ChatTypeSecret(0, 3),             "Heisenberg",       ChatPhoto("a8.png"),    permissions, lastMessage4,     new[] { new ChatPosition(new ChatListMain(), long.MaxValue - 4,  false, null) },    false, false, false, false, false, false, 0, 0, 0, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true),             null, 0, 0, null, string.Empty);
            _chats[ 5] = new Chat( 5, new ChatTypePrivate(4),               "Bender",           ChatPhoto("a9.png"),    permissions, lastMessage5,     new[] { new ChatPosition(new ChatListMain(), long.MaxValue - 5,  false, null) },    false, false, false, false, false, false, 0, 0, 0, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true),             null, 0, 0, null, string.Empty);
            _chats[ 6] = new Chat( 6, new ChatTypeSupergroup(1, true),      "World News Today", ChatPhoto("a10.png"),   permissions, lastMessage6,     new[] { new ChatPosition(new ChatListMain(), long.MaxValue - 6,  false, null) },    false, false, false, false, false, false, 1, 0, 0, 0, new ChatNotificationSettings(false, int.MaxValue, false, string.Empty, false, true, true, true, true, true),  null, 0, 0, null, string.Empty);
            _chats[ 7] = new Chat( 7, new ChatTypePrivate(5),               "EVE",              ChatPhoto("a11.png"),   permissions, lastMessage7,     new[] { new ChatPosition(new ChatListMain(), long.MaxValue - 7,  false, null) },    false, false, false, false, false, false, 0, 0, 0, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true),             null, 0, 0, null, string.Empty);
            _chats[ 8] = new Chat( 8, new ChatTypePrivate(16),              "Nick",             null,                   permissions, lastMessage8,     new[] { new ChatPosition(new ChatListMain(), long.MaxValue - 8,  false, null) },    false, false, false, false, false, false, 0, 0, 0, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true),             null, 0, 0, null, string.Empty);
            _chats[11] = new Chat(11, new ChatTypePrivate(16),              "Kate Rodriguez",   ChatPhoto("a13.png"),   permissions, lastMessage9,     new[] { new ChatPosition(new ChatListMain(), long.MaxValue - 9,  false, null) },    false, false, false, false, false, false, 0, 0, 0, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true),             null, 0, 0, null, string.Empty);
            _chats[12] = new Chat(12, new ChatTypeSupergroup(3, false),     "Meme Factory",     ChatPhoto("a14.png"),   permissions, lastMessage10,    new[] { new ChatPosition(new ChatListMain(), long.MaxValue - 10, false, null) },    false, false, false, false, false, false, 0, 0, 0, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true),             null, 0, 0, null, string.Empty);
            _chats[13] = new Chat(13, new ChatTypePrivate(18),              "Jaina Moore",      null,                   permissions, lastMessage11,    new[] { new ChatPosition(new ChatListMain(), long.MaxValue - 11, false, null) },    false, false, false, false, false, false, 0, 0, 0, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true),             null, 0, 0, null, string.Empty);

            _chats[ 9] = new Chat( 9, new ChatTypeSupergroup(2, false),        "Weekend Plans", ChatPhoto("a4.png"),    permissions, null,             new [] { new ChatPosition(new ChatListMain(), 0, false, null) },                    false, false, false, false, false, false, 0, 0, long.MaxValue, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true), null, 0, 0, null, string.Empty);
            _chats[10] = new Chat(10, new ChatTypeSecret(1, 7), "Eileen Lockhard \uD83D\uDC99", ChatPhoto("a5.png"),    permissions, null,             new [] { new ChatPosition(new ChatListMain(), 0, false, null) },                    false, false, false, false, false, false, 0, 0, long.MaxValue, 0, new ChatNotificationSettings(false, 0, false, string.Empty, false, true, true, true, true, true), null, 0, 0, null, string.Empty);
#endif

        }

        private static void EnsureClientRunStarted()
        {
            lock (_clientRunSync)
            {
                if (_longRunningTask == null || _longRunningTask.IsCompleted)
                {
                    _longRunningTask = Task.Factory.StartNew(Client.Run, TaskCreationOptions.LongRunning);
                }
            }
        }

        private void InitializeDiagnostics()
        {
            StartupDiagnostics.Stage("TDLib.log.initialize:" + _session);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            StartupDiagnostics.Stage("TDLib.log.stream.configure.begin:" + _session);
            Client.Execute(new SetLogStream(new LogStreamFile(System.IO.Path.Combine(ApplicationData.Current.LocalFolder.Path, "tdlib_log.txt"), 16 * 1024 * 1024, false)));
            StartupDiagnostics.Stage("TDLib.log.stream.configure.done:" + _session + ":" + timer.ElapsedMilliseconds);
            timer.Restart();
            StartupDiagnostics.Stage("TDLib.log.verbosity.configure.begin:" + _session);
            Client.Execute(new SetLogVerbosityLevel(Math.Max(1, SettingsService.Current.VerbosityLevel)));
            StartupDiagnostics.Stage("TDLib.log.verbosity.configure.done:" + _session + ":" + timer.ElapsedMilliseconds);
            StartupDiagnostics.Stage("TDLib.log.stream.ready:" + _session);

            timer.Restart();
            var tags = Client.Execute(new GetLogTags()) as LogTags;
            StartupDiagnostics.Stage("TDLib.log.tags.query.done:" + _session + ":" + timer.ElapsedMilliseconds);
            StartupDiagnostics.Stage("TDLib.log.tags.ready:" + _session);
            if (tags == null)
            {
                return;
            }

            foreach (var tag in tags.Tags)
            {
                // Unconfigured tags already use TDLib defaults. Querying every
                // native tag synchronously stalls W10M startup for several seconds.
                var saved = _settings.Diagnostics.GetValueOrDefault(tag, -1);
                if (saved > -1)
                    Client.Execute(new SetLogTagVerbosityLevel(tag, saved));
            }
            StartupDiagnostics.Stage("TDLib.log.ready:" + _session + ":" + timer.ElapsedMilliseconds);
        }

        private void InitializeTdlibParameters()
        {
            var generation = _tdlibParametersGeneration;
            ApplicationData.Current.LocalSettings.Values[$"TDLibStartupError_{_session}"] = "SetTdlibParameters: pending";

            var request = new SetTdlibParameters
            {
                UseTestDc = _settings.UseTestDC,
                DatabaseDirectory = _databaseDirectory,
                FilesDirectory = _filesDirectory,
                DatabaseEncryptionKey = new byte[0],
                UseFileDatabase = true,
                UseChatInfoDatabase = true,
                UseMessageDatabase = true,
                UseSecretChats = true,
                ApiId = Constants.ApiId,
                ApiHash = Constants.ApiHash,
                SystemLanguageCode = _deviceInfoService.SystemLanguageCode,
                DeviceModel = _deviceInfoService.DeviceModel,
                SystemVersion = _deviceInfoService.SystemVersion,
                ApplicationVersion = string.Format(
                    "{0}.{1}.{2}.{3}",
                    Windows.ApplicationModel.Package.Current.Id.Version.Major,
                    Windows.ApplicationModel.Package.Current.Id.Version.Minor,
                    Windows.ApplicationModel.Package.Current.Id.Version.Build,
                    Windows.ApplicationModel.Package.Current.Id.Version.Revision)
            };

            _client.Send(request, result =>
            {
                if (generation != _tdlibParametersGeneration)
                {
                    return;
                }

                if (result is Error error)
                {
                    var message = $"{error.Code}: {error.Message}";
                    ApplicationData.Current.LocalSettings.Values[$"TDLibStartupError_{_session}"] = message;
                    StartupDiagnostics.Stage("TDLib.parameters.response:" + _session + ":Error:" + error.Code);
                    System.Diagnostics.Debug.WriteLine($"TDLib SetTdlibParameters failed: {message}");
                }
                else
                {
                    ApplicationData.Current.LocalSettings.Values.Remove($"TDLibStartupError_{_session}");
                    StartupDiagnostics.Stage("TDLib.parameters.response:" + _session + ":" + (result?.GetType().Name ?? "null"));
                    InitializeClientOptions();
                    RestoreEmbeddedProxy();
                }
            });
        }

        private void InitializeClientOptions()
        {
            // TDLib rejects regular functions until SetTdlibParameters succeeds.
            // Keep startup options and the application-config query behind that
            // acknowledgement, including for newly-created account sessions.
            StartupDiagnostics.Stage("TDLib.client.options.begin:" + _session);
            _client.Send(new SetOption("language_pack_database_path", new OptionValueString(System.IO.Path.Combine(ApplicationData.Current.LocalFolder.Path, "langpack"))));
            _client.Send(new SetOption("localization_target", new OptionValueString("android")));
            _client.Send(new SetOption("language_pack_id", new OptionValueString(SettingsService.Current.LanguagePackId)));
            // A selected account is not necessarily a foreground account:
            // cold push/timer activations must retain TDLib's offline default.
            // App activation/visibility events own the online option.
            _client.Send(new SetOption("notification_group_count_max", new OptionValueInteger(25)));
            _client.Send(new GetApplicationConfig(), result => UpdateConfig(result));
            StartupDiagnostics.Stage("TDLib.client.options.sent:" + _session);
        }

        private async void InitializeReady()
        {
            StartupDiagnostics.Stage("TDLib.Ready:" + _session);
            // Only warm the visible account's main list during startup. Every
            // account still initializes TDLib and receives updates, while an
            // inactive account loads its chat list when its UI is selected.
            // Starting LoadChats for all accounts here competes with the first
            // page on ARM32 and duplicates work the inactive account does not
            // need before the user switches to it.
            var activeSessionId = SettingsService.Current.ActiveSession;
            if (activeSessionId == _session)
            {
                // Local cached chats must not wait for an independent GetMe reply.
                _ = WarmMainChatListAsync();
            }
            else
            {
                StartupDiagnostics.Stage("TDLib.Ready.chatList.prefetch.skippedInactive:" + _session
                    + ":active=" + activeSessionId);
            }
            // TDLib already feeds the canonical cache through normal updates. Replaying
            // GetCurrentState here duplicates hundreds of updates into the legacy UI
            // pipeline and makes startup progressively slower. Modern Amugram bootstraps
            // the chat list with LoadChats and lets chat position updates build the list.

            // Do not rely solely on the legacy "my_id" option/update ordering.
            // On newer TDLib versions the UI can reach Ready before old Amugram has
            // populated its own user cache. Bootstrap the current user explicitly.
            var me = await SendAsync(new GetMe()) as User;
            StartupDiagnostics.Stage("TDLib.GetMe.completed:" + _session);
            if (me != null)
            {
                Interlocked.Exchange(ref _diagMeId, me.Id);
                // Feed the values through the same paths used by normal TDLib updates
                // so Options, Settings, caches and subscribers all stay in sync.
                OnResult(new UpdateOption("my_id", new OptionValueInteger(me.Id)));
                StartupDiagnostics.Stage("TDLib.Ready.bootstrap.myId.applied:" + _session);
                OnResult(new UpdateUser(me));
                StartupDiagnostics.Stage("TDLib.Ready.bootstrap.user.applied:" + _session);
            }

            UpdateVersion();
            StartupDiagnostics.Stage("TDLib.Ready.bootstrap.complete:" + _session);
        }

        private async Task ReplayCurrentStateAsync()
        {
            try
            {
                var state = await SendAsync(new GetCurrentState());
                if (state == null)
                {
                    return;
                }

                // The generated C++/CX wrapper names the vector property differently
                // across TDLib generations (typically UpdatesValue). Resolve it by
                // reflection so this compatibility layer survives wrapper naming drift.
                var property = state.GetType().GetRuntimeProperties()
                    .FirstOrDefault(x => x.Name == "UpdatesValue" || x.Name == "Updates");
                var values = property?.GetValue(state) as System.Collections.IEnumerable;
                if (values == null)
                {
                    ApplicationData.Current.LocalSettings.Values[$"TDLibRuntimeError_{_session}"] =
                        $"GetCurrentState: no updates property on {state.GetType().Name}";
                    return;
                }

                var count = 0;
                foreach (var value in values)
                {
                    // Replaying Ready would recursively enter InitializeReady again.
                    if (value is BaseObject current && !(current is UpdateAuthorizationState))
                    {
                        OnResult(current);
                        count++;
                    }
                }

                Interlocked.Exchange(ref _diagCurrentStateCount, count);
                ApplicationData.Current.LocalSettings.Values[$"TDLibCurrentStateCount_{_session}"] = count;
            }
            catch (Exception ex)
            {
                var message = $"GetCurrentState: {ex.GetType().Name}: {ex.Message}";
                _diagLastError = message;
                ApplicationData.Current.LocalSettings.Values[$"TDLibRuntimeError_{_session}"] = message;
                System.Diagnostics.Debug.WriteLine(message);
            }
        }

        private void UpdateConfig(BaseObject value)
        {
            if (value is JsonValueObject obj)
            {
                _config = obj;
            }
        }

        private static string BuildStartupGreeting(string fullVersion)
        {
            var russian = SettingsService.Current.LanguagePackId?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true;
            return string.Join("\n", new[]
            {
                $"Amugam Version {fullVersion}",
                "",
                "'Cause I've been feeling up, down, put out",
                new string(' ', 6) + "Lost count of every sin",
                new string(' ', 12) + "Just tryna find a new way, true say",
                new string(' ', 18) + "Real change, it's not too late",
                "Fight away the darkness",
                new string(' ', 6) + "New dawn, new day will break",
                new string(' ', 12) + "I'm just holding onto happiness",
                new string(' ', 18) + "From all the pain comes",
                new string(' ', 24) + "Something beautiful",
                "",
                russian ? "Это тестовый публичный билд." : "This is a public test build.",
                russian ? "По всем багам и предложениям обращайтесь к @SwellLobster338" : "For bugs and suggestions, contact @SwellLobster338",
                "https://swlbst.ru"
            });
        }

        private async void UpdateVersion()
        {
            Windows.ApplicationModel.PackageVersion version = SettingsService.GetAppVersion();
            var fullVersion = $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";

            // Keep the old generic app-version bookkeeping for the rest of Amugram,
            // but do not use it as the gate for the experimental-build message.
            // Hotfix builds may keep the same package version and VersionLastStart can
            // also be updated even if AddLocalMessage failed.
            var markerKey = $"ExperimentalBuildMessageVersion_{_session}";
            var marker = ApplicationData.Current.LocalSettings.Values[markerKey] as string;

            if (!string.Equals(marker, fullVersion, StringComparison.Ordinal))
            {
                var response = await SendAsync(new CreatePrivateChat(777000, false));
                if (response is Chat chat)
                {
                    var message = BuildStartupGreeting(fullVersion);

                    var entities = Client.Execute(new GetTextEntities(message)) as TextEntities;
                    var formattedText = new FormattedText(message, entities?.Entities ?? new TextEntity[0]);
                    formattedText = Client.Execute(new ParseMarkdown(formattedText)) as FormattedText ?? formattedText;

                    foreach (var entity in formattedText.Entities)
                    {
                        if (entity.Type is TextEntityTypeTextUrl || entity.Type is TextEntityTypeUrl)
                        {
                            await SendAsync(new GetLinkPreview(formattedText, null));
                            break;
                        }
                    }

                    var added = await SendAsync(new AddLocalMessage(
                        chat.Id,
                        new MessageSenderUser(777000),
                        null,
                        false,
                        Amugram.Common.TdExtensions.CreateLegacyInputMessageText(formattedText, false, false)));

                    // Only remember the marker after TDLib really accepted the local
                    // message. If startup races or the service chat is unavailable,
                    // the next Ready/login will retry instead of silently losing it.
                    if (added is Message)
                    {
                        ApplicationData.Current.LocalSettings.Values[markerKey] = fullVersion;
                    }
                }
            }

            _settings.UpdateVersion();
        }

        public void CleanUp()
        {
            _options.Clear();

            lock (_chatList)
            {
                _chatList.Clear();
                _recordedChatPositions.Clear();
                _haveFullChatList.Clear();
                _initializedChatLists.Clear();
            }

            _avatarRequests.Clear();
            _chats.Clear();
            _privateChatByUser.Clear();
            PlaceholderHelper.ClearAvatarCache();
            CustomEmojiInlineHelper.ClearCache();
            lock (_chatActions) _chatActions.Clear();

            _secretChats.Clear();

            _users.Clear();
            _usersFull.Clear();

            _basicGroups.Clear();
            _basicGroupsFull.Clear();

            _supergroups.Clear();
            _supergroupsFull.Clear();

            _communities.Clear();
            _communitiesFull.Clear();

            _scopeNotificationSettings.Clear();

            _unreadCounts.Clear();

            _chatsMap.Clear();
            _usersMap.Clear();
            
            _diceEmojis = null;

            _savedAnimations = null;
            _favoriteStickers = null;
            _installedStickerSets = null;
            _installedMaskSets = null;

            _chatFilters = new ChatFolderInfo[0];

            _animationSearchParameters = null;

            _authorizationState = null;
            _connectionState = null;
        }



        public BaseObject Execute(Function function)
        {
            return Client.Execute(function);
        }



        //public void Send(Function function)
        //{
        //    _client.Send(function);
        //}

        //public void Send(Function function, ClientResultHandler handler)
        //{
        //    _client.Send(function, handler);
        //}

        public void Send(Function function, Action<BaseObject> handler = null)
        {
            if (IsProxyRequest(function)) SendProxyCallback(function, handler);
            else _client.Send(function, handler);
        }

        private readonly TgWsProxyService _tgWsProxy = new TgWsProxyService();
        private bool _retiredTunnelRemoved;
        private readonly SemaphoreSlim _proxyRequestGate = new SemaphoreSlim(1);
        private static bool IsProxyRequest(Function function) => function is GetProxies || function is AddProxy
            || function is EditProxy || function is EnableProxy || function is DisableProxy || function is RemoveProxy;

        public Task<BaseObject> SendAsync(Function function)
        {
            return IsProxyRequest(function) ? SendProxyAsync(function) : _client.SendAsync(function);
        }

        private async Task<BaseObject> SendProxyAsync(Function function)
        {
            await _proxyRequestGate.WaitAsync();
            AddedProxies previous = null;
            try
            {
                if (!_retiredTunnelRemoved)
                {
                    await RetiredTunnelMigration.RemoveAsync(f => _client.SendAsync(f), SessionId);
                    var folder = ApplicationData.Current.LocalFolder;
                    if (await folder.TryGetItemAsync("WarpProfile.dat") is StorageFile profile) await profile.DeleteAsync();
                    ApplicationData.Current.LocalSettings.Values.Remove("Warp.Secret");
                    ApplicationData.Current.LocalSettings.Values.Remove("Warp.Port");
                    _retiredTunnelRemoved = true;
                }
                if (!(function is GetProxies)) previous = await _client.SendAsync(new GetProxies()) as AddedProxies;
                var result = await _client.SendAsync(function);
                if (result is Error) return result;
                var list = result as AddedProxies ?? await _client.SendAsync(new GetProxies()) as AddedProxies;
                if (list != null && !(_authorizationState is AuthorizationStateClosed))
                {
                    await _tgWsProxy.SynchronizeAsync(list);
                }
                return result;
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "Embedded proxy selection");
                // Listener failure must not leave TDLib pointing at a dead local proxy.
                if (previous != null)
                {
                    var old = previous.Proxies.FirstOrDefault(p => p.IsEnabled);
                    try
                    {
                        await _client.SendAsync(old == null ? (Function)new DisableProxy() : new EnableProxy(old.Id));
                        await _tgWsProxy.SynchronizeAsync(previous);
                    }
                    catch (Exception rollbackError) { _tgWsProxy.Stop(); StartupDiagnostics.Failure(rollbackError, "Proxy restore"); }
                }
                return new Error(500, "Proxy: " + ex.Message);
            }
            finally { _proxyRequestGate.Release(); }
        }

        private DateTime _lastProxyRecovery;
        internal async Task ReconnectEmbeddedProxyAsync(NetworkType network)
        {
            await _proxyRequestGate.WaitAsync();
            try
            {
                var proxies = await _client.SendAsync(new GetProxies()) as AddedProxies;
                var enabled = proxies?.Proxies?.FirstOrDefault(x => x.IsEnabled && TgWsProxyService.IsBuiltIn(x.Proxy));
                if (enabled != null && (DateTime.UtcNow - _lastProxyRecovery).TotalSeconds >= 3)
                {
                    _lastProxyRecovery = DateTime.UtcNow;
                    // Discard suspended TCP/WSS streams. Never replay encrypted upload data.
                    await _client.SendAsync(new SetNetworkType(new NetworkTypeNone()));
                    try { await _tgWsProxy.SynchronizeAsync(proxies, true); }
                    finally { await _client.SendAsync(new SetNetworkType(network)); }
                    StartupDiagnostics.Stage("TG WS Proxy foreground recovery completed");
                }
                else await _client.SendAsync(new SetNetworkType(network));
            }
            finally { _proxyRequestGate.Release(); }
        }

        private async void RestoreEmbeddedProxy()
        {
            try { await SendAsync(new GetProxies()); }
            catch (Exception ex) { StartupDiagnostics.Failure(ex, "TG WS Proxy startup"); }
        }

        private async void SendProxyCallback(Function function, Action<BaseObject> handler)
        {
            var result = await SendAsync(function);
            try { handler?.Invoke(result); }
            catch (Exception ex) { StartupDiagnostics.Failure(ex, "Proxy callback"); }
        }



        private readonly Dictionary<long, DateTime> _chatAccessibleUntil = new Dictionary<long, DateTime>();

        public async Task<BaseObject> CheckChatInviteLinkAsync(string inviteLink)
        {
            if (!inviteLink.StartsWith("http"))
            {
                inviteLink = "https://t.me/joinchat/" + inviteLink;
            }

            var response = await SendAsync(new CheckChatInviteLink(inviteLink));
            if (response is ChatInviteLinkInfo info)
            {
                if (info.ChatId != 0 && info.AccessibleFor != 0)
                {
                    _chatAccessibleUntil[info.ChatId] = DateTime.Now.AddSeconds(info.AccessibleFor);
                }
                else
                {
                    _chatAccessibleUntil.Remove(info.ChatId);
                }
            }

            return response;
        }



        private readonly ConcurrentDictionary<int, byte> _canceledDownloads = new ConcurrentDictionary<int, byte>();

        public async Task<StorageFile> GetFileAsync(File file)
        {
            if (file.Local.IsDownloadingCompleted)
            {
                var path = Compatibility.MissingFrameworkFunctions.GetRelativePath(ApplicationData.Current.LocalFolder.Path, file.Local.Path);

                var item = await ApplicationData.Current.LocalFolder.TryGetItemAsync(path) as StorageFile;
                if (item != null)
                {
                    return item;
                }
                else
                {
                    Send(new DeleteFileW(file.Id));
                }
            }

            return null;
        }

        private readonly ConcurrentDictionary<int, long> _avatarRequests = new ConcurrentDictionary<int, long>();
        private int _avatarRequestInsertions;
        private int _avatarErrors;
        private readonly ConcurrentDictionary<int, File> _avatarFiles = new ConcurrentDictionary<int, File>();

        internal File GetAvatarFile(File candidate)
        {
            return candidate != null && _avatarFiles.TryGetValue(candidate.Id, out var current) ? current : candidate;
        }

        private void RememberAvatarFile(File file)
        {
            _avatarFiles[file.Id] = file;
            if (_avatarFiles.Count > 256)
            {
                var expired = _avatarFiles.Keys.FirstOrDefault(id => id != file.Id);
                _avatarFiles.TryRemove(expired, out _);
            }
        }

        internal void TrackAvatar(Chat chat, File file)
        {
            if (chat != null && file != null) _chatsMap[file.Id] = chat.Id;
        }

        internal void TrackAvatar(User user, File file)
        {
            if (user != null && file != null) _usersMap[file.Id] = user.Id;
        }

        public void DownloadFile(int fileId, int priority, int offset = 0, int limit = 0, bool synchronous = false)
        {
            if (priority != 32 || offset != 0 || limit != 0 || synchronous)
            {
                _client.Send(new DownloadFile(fileId, priority, offset, limit, synchronous));
                return;
            }
            // A visible row can hold an old active File snapshot. Refresh via the
            // request reply too: TDLib need not emit UpdateFile for an already cached file.
            var now = DateTime.UtcNow.Ticks;
            long previous;
            if (_avatarRequests.TryGetValue(fileId, out previous))
            {
                if (now - previous < TimeSpan.FromSeconds(5).Ticks || !_avatarRequests.TryUpdate(fileId, now, previous)) return;
            }
            else if (!_avatarRequests.TryAdd(fileId, now)) return;
            else if ((Interlocked.Increment(ref _avatarRequestInsertions) & 127) == 0)
            {
                // This table only throttles avatar refreshes. Expire old entries so
                // scrolling through large chat lists cannot retain them for the session.
                var cutoff = now - TimeSpan.FromMinutes(1).Ticks;
                foreach (var entry in _avatarRequests)
                    if (entry.Value < cutoff)
                        ((ICollection<KeyValuePair<int, long>>)_avatarRequests).Remove(entry);
            }
            _client.Send(new DownloadFile(fileId, priority, offset, limit, synchronous), result =>
            {
                if (result is File file) OnResult(new UpdateFile(file));
                else if (result is Error error && Interlocked.Increment(ref _avatarErrors) <= 12)
                    StartupDiagnostics.Trace("avatar.download.error id=" + fileId + " code=" + error.Code + " message=" + error.Message);
            });
        }

        public void CancelDownloadFile(int fileId, bool onlyIfPending = false)
        {
            _canceledDownloads.TryAdd(fileId, 0);
            _client.Send(new CancelDownloadFile(fileId, onlyIfPending));
        }

        public bool IsDownloadFileCanceled(int fileId)
        {
            return _canceledDownloads.ContainsKey(fileId);
        }


        public int SessionId => _session;

        public Client Client => _client;

        #region Cache

        public ChatListUnreadCount GetUnreadCount(ChatList chatList)
        {
            var id = GetIdFromChatList(chatList);
            if (_unreadCounts.TryGetValue(id, out ChatListUnreadCount value))
            {
                return value;
            }

            return _unreadCounts[id] = new ChatListUnreadCount
            {
                ChatList = chatList ?? new ChatListMain(),
                UnreadChatCount = new UpdateUnreadChatCount(),
                UnreadMessageCount = new UpdateUnreadMessageCount()
            };
        }

        public void SetUnreadCount(ChatList chatList, UpdateUnreadChatCount chatCount = null, UpdateUnreadMessageCount messageCount = null)
        {
            var id = GetIdFromChatList(chatList);
            if (_unreadCounts.TryGetValue(id, out ChatListUnreadCount value))
            {
                value.UnreadChatCount = chatCount ?? value.UnreadChatCount;
                value.UnreadMessageCount = messageCount ?? value.UnreadMessageCount;

                return;
            }

            _unreadCounts[id] = new ChatListUnreadCount
            {
                ChatList = chatList ?? new ChatListMain(),
                UnreadChatCount = chatCount ?? new UpdateUnreadChatCount(),
                UnreadMessageCount = messageCount ?? new UpdateUnreadMessageCount()
            };
        }

        private int GetIdFromChatList(ChatList chatList)
        {
            if (chatList is ChatListMain || chatList == null)
            {
                return 0;
            }
            else if (chatList is ChatListArchive)
            {
                return 1;
            }
            else if (chatList is ChatListFolder filter)
            {
                return filter.ChatFolderId;
            }

            return -1;
        }

        internal bool TryGetChatIdForFileId(int fileId, out long chatId)
        {
            return _chatsMap.TryGetValue(fileId, out chatId);
        }

        internal bool TryGetUserIdForFileId(int fileId, out long userId)
        {
            return _usersMap.TryGetValue(fileId, out userId);
        }

        internal bool TryGetChatForFileId(int fileId, out Chat chat)
        {
            if (TryGetChatIdForFileId(fileId, out long chatId))
            {
                chat = GetChat(chatId);
                return chat != null;
            }

            chat = null;
            return false;
        }

        internal bool TryGetUserForFileId(int fileId, out User user)
        {
            if (TryGetUserIdForFileId(fileId, out long userId))
            {
                user = GetUser(userId);
                return user != null;
            }

            user = null;
            return false;
        }



        public AuthorizationState GetAuthorizationState()
        {
            return _authorizationState;
        }

        public AuthorizationState AuthorizationState => _authorizationState;

        public ConnectionState GetConnectionState()
        {
            return _connectionState;
        }

        public IOptionsService Options
        {
            get { return _options; }
        }

        public JsonValueObject Config
        {
            get { return _config; }
        }

        public IList<ChatFolderInfo> ChatFilters
        {
            get { return _chatFilters; }
        }

        public IList<string> AnimationSearchEmojis
        {
            get => _animationSearchParameters?.Emojis ?? new string[0];
        }

        public string AnimationSearchProvider
        {
            get => _animationSearchParameters?.Provider;
        }

        public Background SelectedBackground
        {
            get
            {
                return GetSelectedBackground(_settings.Appearance.IsDarkTheme());
            }
        }

        public Background GetSelectedBackground(bool darkTheme)
        {
            if (darkTheme)
            {
                return _selectedBackgroundDark;
            }

            return _selectedBackground;
        }

        public string GetTitle(Chat chat, bool tiny = false)
        {
            if (chat == null)
            {
                return string.Empty;
            }

            var user = GetUser(chat);
            if (user != null)
            {
                if (user.Type is UserTypeDeleted)
                {
                    return Strings.Resources.HiddenName;
                }
                else if (user.Id == _options.MyId)
                {
                    return Strings.Resources.SavedMessages;
                }
                else if (chat.Id == _options.RepliesBotChatId)
                {
                    return Strings.Resources.RepliesTitle;
                }
                else if (tiny)
                {
                    return user.FirstName;
                }
            }

            return chat.Title;
        }

        public string GetTitle(MessageForwardInfo info)
        {
            if (info?.Origin is MessageOriginUser fromUser)
            {
                return GetUser(fromUser.SenderUserId)?.GetFullName();
            }
            else if (info?.Origin is MessageOriginChat fromChat)
            {
                return GetTitle(GetChat(fromChat.SenderChatId));
            }
            else if (info?.Origin is MessageOriginChannel fromChannel)
            {
                return GetTitle(GetChat(fromChannel.ChatId));
            }
            else if (info?.Origin is MessageOriginHiddenUser fromHiddenUser)
            {
                return fromHiddenUser.SenderName;
            }

            return null;
        }

        public Chat GetChat(long id)
        {
            if (_chats.TryGetValue(id, out Chat value))
            {
                return value;
            }

            return null;
        }

        public IDictionary<MessageSender, ChatAction> GetChatActions(long id)
        {
            if (_chatActions.TryGetValue(id, out ConcurrentDictionary<MessageSender, ChatAction> value))
            {
                return value;
            }

            return null;
        }

        public bool IsSavedMessages(User user)
        {
            return user?.Id == _options.MyId;
        }

        public bool IsSavedMessages(Chat chat)
        {
            if (chat?.Type is ChatTypePrivate privata && privata.UserId == _options.MyId)
            {
                return true;
            }

            return false;
        }

        public bool IsRepliesChat(Chat chat)
        {
            return chat.Id == _options.RepliesBotChatId;
        }

        public bool IsChatAccessible(Chat chat)
        {
            // This method is definitely misleading, and it should probably cover more cases
            if (_chatAccessibleUntil.TryGetValue(chat.Id, out DateTime until))
            {
                return until > DateTime.Now;
            }

            return false;
        }

        public bool CanPostMessages(Chat chat)
        {
            if (chat.Type is ChatTypeSupergroup super)
            {
                var supergroup = GetSupergroup(super.SupergroupId);
                if (supergroup != null && supergroup.CanPostMessages())
                {
                    return true;
                }

                return false;
            }
            else if (chat.Type is ChatTypeBasicGroup basic)
            {
                var basicGroup = GetBasicGroup(basic.BasicGroupId);
                if (basicGroup != null && basicGroup.CanPostMessages())
                {
                    return true;
                }

                return false;
            }

            // TODO: secret chats maybe?

            return true;
        }

        public BaseObject GetMessageSender(MessageSender sender)
        {
            if (sender is MessageSenderUser user)
            {
                return GetUser(user.UserId);
            }
            else if (sender is MessageSenderChat chat)
            {
                return GetChat(chat.ChatId);
            }

            return null;
        }

        public bool TryGetChat(long chatId, out Chat chat)
        {
            chat = GetChat(chatId);
            return chat != null;
        }

        public bool TryGetChat(MessageSender sender, out Chat value)
        {
            if (sender is MessageSenderChat senderChat)
            {
                return TryGetChat(senderChat.ChatId, out value);
            }

            value = null;
            return false;
        }

        public bool TryGetChatFromUser(long userId, out Chat chat)
        {
            if (_privateChatByUser.TryGetValue(userId, out var chatId))
            {
                chat = GetChat(chatId);
                if (chat?.Type is ChatTypePrivate peer && peer.UserId == userId) return true;
            }
#if MOCKUP
            chat = _chats.Values.FirstOrDefault(x => x.Type is ChatTypePrivate privata && privata.UserId == userId);
            return chat != null;
#else
            chat = null;
            return false;
#endif
        }

        public bool TryGetChatFromSecret(int secretId, out Chat chat)
        {
            chat = _chats.Values.FirstOrDefault(x => x.Type is ChatTypeSecret secret && secret.SecretChatId == secretId);
            return chat != null;
        }


        public IList<Chat> GetChats(IList<long> ids)
        {
#if MOCKUP
            return _chats.Values.ToList();
#endif

            var result = new List<Chat>(ids.Count);

            foreach (var id in ids)
            {
                var chat = GetChat(id);
                if (chat != null)
                {
                    result.Add(chat);
                }
            }

            return result;
        }

        public IList<User> GetUsers(IList<long> ids)
        {
            var result = new List<User>(ids.Count);

            foreach (var id in ids)
            {
                var user = GetUser(id);
                if (user != null)
                {
                    result.Add(user);
                }
            }

            return result;
        }

        public SecretChat GetSecretChat(int id)
        {
            if (_secretChats.TryGetValue(id, out SecretChat value))
            {
                return value;
            }

            return null;
        }

        public SecretChat GetSecretChat(Chat chat)
        {
            if (chat?.Type is ChatTypeSecret secret)
            {
                return GetSecretChat(secret.SecretChatId);
            }

            return null;
        }

        public SecretChat GetSecretChatForUser(long id)
        {
            return _secretChats.FirstOrDefault(x => x.Value.UserId == id).Value;
        }

        public User GetUser(Chat chat)
        {
            if (chat?.Type is ChatTypePrivate privata)
            {
                return GetUser(privata.UserId);
            }
            else if (chat?.Type is ChatTypeSecret secret)
            {
                return GetUser(secret.UserId);
            }

            return null;
        }

        public User GetUser(long id)
        {
            if (_users.TryGetValue(id, out User value))
            {
                return value;
            }

            return null;
        }

        public IList<ProfileAccentColor> GetAvailableProfileAccentColors()
        {
            lock (_profileAccentColorsSync)
            {
                if (!_hasProfileAccentColors || _profileAccentColors.Length == 0 || _availableProfileAccentColorIds.Length == 0)
                {
                    return Array.Empty<ProfileAccentColor>();
                }

                var colorsById = new Dictionary<int, ProfileAccentColor>(_profileAccentColors.Length);
                foreach (var color in _profileAccentColors)
                {
                    if (color != null)
                    {
                        colorsById[color.Id] = color;
                    }
                }

                var available = new List<ProfileAccentColor>(_availableProfileAccentColorIds.Length);
                foreach (var id in _availableProfileAccentColorIds)
                {
                    if (colorsById.TryGetValue(id, out var color))
                    {
                        available.Add(color);
                    }
                }

                return available;
            }
        }

        public ProfileAccentColor GetProfileAccentColor(int profileAccentColorId)
        {
            if (profileAccentColorId < 0)
            {
                return null;
            }

            lock (_profileAccentColorsSync)
            {
                if (!_hasProfileAccentColors)
                {
                    return null;
                }

                foreach (var color in _profileAccentColors)
                {
                    if (color != null && color.Id == profileAccentColorId)
                    {
                        return color;
                    }
                }
            }

            return null;
        }

        public bool TryGetUser(long id, out User value)
        {
            return _users.TryGetValue(id, out value);
        }

        public bool TryGetUser(MessageSender sender, out User value)
        {
            if (sender is MessageSenderUser senderUser)
            {
                return TryGetUser(senderUser.UserId, out value);
            }

            value = null;
            return false;
        }

        public bool TryGetUser(Chat chat, out User value)
        {
            if (chat?.Type is ChatTypePrivate privata)
            {
                return TryGetUser(privata.UserId, out value);
            }
            else if (chat?.Type is ChatTypeSecret secret)
            {
                return TryGetUser(secret.UserId, out value);
            }

            value = null;
            return false;
        }



        public UserFullInfo GetUserFull(long id)
        {
            if (_usersFull.TryGetValue(id, out UserFullInfo value))
            {
                return value;
            }

            return null;
        }

        public UserFullInfo GetUserFull(Chat chat)
        {
            if (chat?.Type is ChatTypePrivate privata)
            {
                return GetUserFull(privata.UserId);
            }
            else if (chat?.Type is ChatTypeSecret secret)
            {
                return GetUserFull(secret.UserId);
            }

            return null;
        }



        public BasicGroup GetBasicGroup(long id)
        {
            if (_basicGroups.TryGetValue(id, out BasicGroup value))
            {
                return value;
            }

            return null;
        }

        public BasicGroup GetBasicGroup(Chat chat)
        {
            if (chat?.Type is ChatTypeBasicGroup basicGroup)
            {
                return GetBasicGroup(basicGroup.BasicGroupId);
            }

            return null;
        }

        public bool TryGetBasicGroup(long id, out BasicGroup value)
        {
            return _basicGroups.TryGetValue(id, out value);
        }

        public bool TryGetBasicGroup(Chat chat, out BasicGroup value)
        {
            if (chat?.Type is ChatTypeBasicGroup basicGroup)
            {
                return TryGetBasicGroup(basicGroup.BasicGroupId, out value);
            }

            value = null;
            return false;
        }



        public BasicGroupFullInfo GetBasicGroupFull(long id)
        {
            if (_basicGroupsFull.TryGetValue(id, out BasicGroupFullInfo value))
            {
                return value;
            }

            return null;
        }

        public BasicGroupFullInfo GetBasicGroupFull(Chat chat)
        {
            if (chat?.Type is ChatTypeBasicGroup basicGroup)
            {
                return GetBasicGroupFull(basicGroup.BasicGroupId);
            }

            return null;
        }

        public bool TryGetBasicGroupFull(long id, out BasicGroupFullInfo value)
        {
            return _basicGroupsFull.TryGetValue(id, out value);
        }

        public bool TryGetBasicGroupFull(Chat chat, out BasicGroupFullInfo value)
        {
            if (chat?.Type is ChatTypeBasicGroup basicGroup)
            {
                return TryGetBasicGroupFull(basicGroup.BasicGroupId, out value);
            }

            value = null;
            return false;
        }

        

        public Supergroup GetSupergroup(long id)
        {
            if (_supergroups.TryGetValue(id, out Supergroup value))
            {
                return value;
            }

            return null;
        }

        public Supergroup GetSupergroup(Chat chat)
        {
            if (chat?.Type is ChatTypeSupergroup supergroup)
            {
                return GetSupergroup(supergroup.SupergroupId);
            }

            return null;
        }

        public bool TryGetSupergroup(long id, out Supergroup value)
        {
            return _supergroups.TryGetValue(id, out value);
        }

        public bool TryGetSupergroup(Chat chat, out Supergroup value)
        {
            if (chat?.Type is ChatTypeSupergroup supergroup)
            {
                return TryGetSupergroup(supergroup.SupergroupId, out value);
            }

            value = null;
            return false;
        }



        public SupergroupFullInfo GetSupergroupFull(long id)
        {
            if (_supergroupsFull.TryGetValue(id, out SupergroupFullInfo value))
            {
                return value;
            }

            return null;
        }

        public SupergroupFullInfo GetSupergroupFull(Chat chat)
        {
            if (chat?.Type is ChatTypeSupergroup supergroup)
            {
                return GetSupergroupFull(supergroup.SupergroupId);
            }

            return null;
        }

        public Community GetCommunity(long id)
        {
            _communities.TryGetValue(id, out Community value);
            return value;
        }

        public CommunityFullInfo GetCommunityFull(long id)
        {
            _communitiesFull.TryGetValue(id, out CommunityFullInfo value);
            return value;
        }

        public bool TryGetCommunityFull(long id, out CommunityFullInfo value)
        {
            return _communitiesFull.TryGetValue(id, out value);
        }



        public int GetNotificationSettingsMuteFor(Chat chat)
        {
            if (chat.NotificationSettings.UseDefaultMuteFor)
            {
                Type scope = null;
                switch (chat.Type)
                {
                    case ChatTypePrivate privata:
                    case ChatTypeSecret secret:
                        scope = typeof(NotificationSettingsScopePrivateChats);
                        break;
                    case ChatTypeBasicGroup basicGroup:
                        scope = typeof(NotificationSettingsScopeGroupChats);
                        break;
                    case ChatTypeSupergroup supergroup:
                        scope = supergroup.IsChannel ? typeof(NotificationSettingsScopeChannelChats) : typeof(NotificationSettingsScopeGroupChats);
                        break;
                }

                if (scope != null && _scopeNotificationSettings.TryGetValue(scope, out ScopeNotificationSettings value))
                {
                    return value.MuteFor;
                }
            }

            return chat.NotificationSettings.MuteFor;
        }

        public ScopeNotificationSettings GetScopeNotificationSettings(Chat chat)
        {
            Type scope = null;
            switch (chat.Type)
            {
                case ChatTypePrivate privata:
                case ChatTypeSecret secret:
                    scope = typeof(NotificationSettingsScopePrivateChats);
                    break;
                case ChatTypeBasicGroup basicGroup:
                    scope = typeof(NotificationSettingsScopeGroupChats);
                    break;
                case ChatTypeSupergroup supergroup:
                    scope = supergroup.IsChannel ? typeof(NotificationSettingsScopeChannelChats) : typeof(NotificationSettingsScopeGroupChats);
                    break;
            }

            if (scope != null && _scopeNotificationSettings.TryGetValue(scope, out ScopeNotificationSettings value))
            {
                return value;
            }

            return null;
        }



        public bool IsStickerFavorite(int id)
        {
            if (_favoriteStickers != null)
            {
                return _favoriteStickers.Contains(id);
            }

            return false;
        }

        public bool IsStickerSetInstalled(long id)
        {
            if (_installedStickerSets != null)
            {
                return _installedStickerSets.Contains(id);
            }

            return false;
        }

        public bool IsAnimationSaved(int id)
        {
            if (_savedAnimations != null)
            {
                return _savedAnimations.Contains(id);
            }

            return false;
        }

        public bool TryGetAnimatedSet(AnimatedSetType type, out StickerSet set)
        {
            set = _animatedSet[(int)type];
            return set != null;
        }

        public async Task<StickerSet> GetAnimatedSetAsync(AnimatedSetType type)
        {
            var set = _animatedSet[(int)type];
            if (set != null)
            {
                return set;
            }

            var tsc = _animatedSetTask[(int)type];
            if (tsc != null)
            {
                return await tsc.Task;
            }

            tsc = _animatedSetTask[(int)type] = new TaskCompletionSource<StickerSet>();

            var task = GetAnimatedSetAsyncInternal(type);
            var result = await Task.WhenAny(task, Task.Delay(2000));

            set = result == task ? task.Result as StickerSet : null;
            tsc.TrySetResult(set);

            return set;
        }

        private async Task<StickerSet> GetAnimatedSetAsyncInternal(AnimatedSetType type)
        {
            string name;
            if (type == AnimatedSetType.Emoji)
            {
                name = Options.AnimatedEmojiStickerSetName ?? "AnimatedEmojies";
            }
            else
            {
                return null;
            }

            var response = await SendAsync(new SearchStickerSet(name, false));
            if (response is StickerSet set)
            {
                _animatedSet[(int)type] = set;
                _animatedSetTask[(int)type].TrySetResult(set);
                return set;
            }

            return null;
        }

        public bool IsDiceEmoji(string text, out string dice)
        {
            text = text.Trim();

            if (_diceEmojis == null)
            {
                dice = null;
                return false;
            }

            dice = text;
            return _diceEmojis.Contains(text);
        }

        #endregion



        public void OnResult(BaseObject update)
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var began = System.Diagnostics.Stopwatch.GetTimestamp();
            _diagProcessingType = update?.GetType().Name ?? "null";
            Interlocked.Exchange(ref _diagProcessingStarted, began);
#endif
            try
            {
                ProcessResult(update);
            }
            catch (Exception ex)
            {
                // Keep the TDLib receive loop alive even if one legacy update handler
                // isn't compatible with a newer TDLib object shape.
                var type = update?.GetType().Name ?? "null";
                var message = $"{type}: {ex.GetType().Name}: {ex.Message}";
                _diagLastError = message;
                ApplicationData.Current.LocalSettings.Values[$"TDLibRuntimeError_{_session}"] = message;
                StartupDiagnostics.Failure(ex, "TDLib.OnResult:" + type);
                System.Diagnostics.Debug.WriteLine($"TDLib update handler failed: {message}");
            }
#if DEBUG || AMUGRAM_DIAGNOSTICS
            finally
            {
                var elapsedTicks = System.Diagnostics.Stopwatch.GetTimestamp() - began;
                Interlocked.Add(ref _diagProcessingTicks, elapsedTicks);
                if (StartupDiagnostics.IsMetricsWindowActive)
                {
                    StartupDiagnostics.RecordTdlibUpdateProcessing(GetRuntimeUpdateCategory(update), elapsedTicks);
                }
                Interlocked.Exchange(ref _diagProcessingStarted, 0);
            }
#endif
        }

        private static int GetRuntimeUpdateCategory(BaseObject update)
        {
            if (update is UpdateChatPosition || update is UpdateChatLastMessage || update is UpdateChatTitle
                || update is UpdateChatPhoto || update is UpdateChatIsMarkedAsUnread || update is UpdateChatNotificationSettings
                || update is UpdateChatUnreadMentionCount || update is UpdateUnreadChatCount)
                return 1;

            if (update is UpdateNewMessage || update is UpdateMessageContent || update is UpdateMessageEdited)
                return 2;

            if (update is UpdateFile)
                return 3;

            if (update is UpdateChatAction || update is UpdateUserStatus || update is UpdateChatActionBar)
                return 4;

            return 0;
        }

        private void ProcessResult(BaseObject update)
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            Interlocked.Increment(ref _diagUpdateCount);
#endif
            // A supplementary feature cache must not prevent authorization/chat
            // updates from reaching the established receive pipeline on the phone.
            try { ModernFeatures.Update(update); }
            catch (Exception ex)
            {
                _diagLastError = "ModernFeatures: " + ex.GetType().Name + ": " + ex.Message;
                ApplicationData.Current.LocalSettings.Values[$"TDLibRuntimeError_{_session}"] = _diagLastError;
            }

            if (update is UpdateAuthorizationState updateAuthorizationState)
            {
                // Store the state before running state-specific actions. This prevents
                // a fast follow-up authorization transition from being overwritten by
                // the previous state while startup is still being wired.
                _authorizationState = updateAuthorizationState.AuthorizationState;
                ApplicationData.Current.LocalSettings.Values[$"TDLibAuthState_{_session}"] = _authorizationState.GetType().Name;

                switch (updateAuthorizationState.AuthorizationState)
                {
                    case AuthorizationStateWaitTdlibParameters waitTdlibParameters:
                        // TDLib clients initialize from this authorization state. Save
                        // an early event until Client.Create and storage paths are ready.
                        bool initializeParameters = false;
                        lock (_tdlibParametersSync)
                        {
                            if (!_tdlibParametersClientReady)
                            {
                                _tdlibParametersPending = true;
                            }
                            else if (!_tdlibParametersStarted)
                            {
                                _tdlibParametersStarted = true;
                                initializeParameters = true;
                            }
                        }
                        if (initializeParameters)
                        {
                            StartupDiagnostics.Stage("TDLib.parameters.state-ready:" + _session);
                            InitializeTdlibParameters();
                        }
                        break;
                    case AuthorizationStateLoggingOut loggingOut:
                        _settings.Clear();
                        break;
                    case AuthorizationStateClosed closed:
                        _tgWsProxy.Stop();
                        CleanUp();
                        break;
                    case AuthorizationStateReady ready:
                        InitializeReady();
                        break;
                }

            }
            else if (update is UpdateAnimationSearchParameters updateAnimationSearchParameters)
            {
                _animationSearchParameters = updateAnimationSearchParameters;
            }
            else if (update is UpdateBasicGroup updateBasicGroup)
            {
                _basicGroups[updateBasicGroup.BasicGroup.Id] = updateBasicGroup.BasicGroup;
            }
            else if (update is UpdateBasicGroupFullInfo updateBasicGroupFullInfo)
            {
                _basicGroupsFull[updateBasicGroupFullInfo.BasicGroupId] = updateBasicGroupFullInfo.BasicGroupFullInfo;
            }
            else if (update is UpdateCall updateCall)
            {

            }
            else if (update is UpdateChatActionBar updateChatActionBar)
            {
                if (_chats.TryGetValue(updateChatActionBar.ChatId, out Chat value))
                {
                    value.ActionBar = updateChatActionBar.ActionBar;
                }
            }
            else if (update is UpdateChatHasProtectedContent updateChatHasProtectedContent)
            {
                if (_chats.TryGetValue(updateChatHasProtectedContent.ChatId, out Chat value))
                {
                    value.HasProtectedContent = updateChatHasProtectedContent.HasProtectedContent;
                }
            }
            else if (update is UpdateChatIsTranslatable updateChatIsTranslatable)
            {
                if (_chats.TryGetValue(updateChatIsTranslatable.ChatId, out Chat value))
                    value.IsTranslatable = updateChatIsTranslatable.IsTranslatable;
            }
            else if (update is UpdateChatDefaultDisableNotification updateChatDefaultDisableNotification)
            {
                if (_chats.TryGetValue(updateChatDefaultDisableNotification.ChatId, out Chat value))
                {
                    value.DefaultDisableNotification = updateChatDefaultDisableNotification.DefaultDisableNotification;
                }
            }
            else if (update is UpdateChatDraftMessage updateChatDraftMessage)
            {
                if (_chats.TryGetValue(updateChatDraftMessage.ChatId, out Chat value))
                {
                    Monitor.Enter(value);

                    value.DraftMessage = updateChatDraftMessage.DraftMessage;
                    SetChatPositions(value, updateChatDraftMessage.Positions);
                    
                    Monitor.Exit(value);
                }
            }
            else if (update is UpdateChatFolders UpdateChatFolders)
            {
                _chatFilters = UpdateChatFolders.ChatFolders.ToList();
            }
            else if (update is UpdateChatHasScheduledMessages updateChatHasScheduledMessages)
            {
                if (_chats.TryGetValue(updateChatHasScheduledMessages.ChatId, out Chat value))
                {
                    value.HasScheduledMessages = updateChatHasScheduledMessages.HasScheduledMessages;
                }
            }
            else if (update is UpdateChatHasWelcomeMessages updateChatHasWelcomeMessages)
            {
                if (_chats.TryGetValue(updateChatHasWelcomeMessages.ChatId, out Chat value))
                {
                    value.HasWelcomeMessages = updateChatHasWelcomeMessages.HasWelcomeMessages;
                }
            }
            else if (update is UpdateChatIsMarkedAsUnread updateChatIsMarkedAsUnread)
            {
                if (_chats.TryGetValue(updateChatIsMarkedAsUnread.ChatId, out Chat value))
                {
                    value.IsMarkedAsUnread = updateChatIsMarkedAsUnread.IsMarkedAsUnread;
                }
            }
            else if (update is UpdateChatLastMessage updateChatLastMessage)
            {
                if (_chats.TryGetValue(updateChatLastMessage.ChatId, out Chat value))
                {
                    Monitor.Enter(value);

                    value.LastMessage = updateChatLastMessage.LastMessage;
                    SetChatPositions(value, updateChatLastMessage.Positions);
                    
                    Monitor.Exit(value);
                }
            }
            else if (update is UpdateChatNotificationSettings updateNotificationSettings)
            {
                if (_chats.TryGetValue(updateNotificationSettings.ChatId, out Chat value))
                {
                    value.NotificationSettings = updateNotificationSettings.NotificationSettings;
                }
            }
            else if (update is UpdateChatPermissions updateChatPermissions)
            {
                if (_chats.TryGetValue(updateChatPermissions.ChatId, out Chat value))
                {
                    value.Permissions = updateChatPermissions.Permissions;
                }
            }
            else if (update is UpdateChatPhoto updateChatPhoto)
            {
                if (_chats.TryGetValue(updateChatPhoto.ChatId, out Chat value))
                {
                    ForgetReplacedPhotoFiles(_chatsMap, value.Id, value.Photo?.Small, value.Photo?.Big,
                        updateChatPhoto.Photo?.Small, updateChatPhoto.Photo?.Big);
                    value.Photo = updateChatPhoto.Photo;
                }

                if (updateChatPhoto.Photo != null)
                {
                    _chatsMap[updateChatPhoto.Photo.Small.Id] = updateChatPhoto.ChatId;
                    _chatsMap[updateChatPhoto.Photo.Big.Id] = updateChatPhoto.ChatId;
                }
            }
            else if (update is UpdateChatAddedToList updateChatAddedToList)
            {
#if DEBUG || AMUGRAM_DIAGNOSTICS
                Interlocked.Increment(ref _diagChatAddedCount);
#endif
            }
            else if (update is UpdateChatRemovedFromList updateChatRemovedFromList)
            {
                Interlocked.Increment(ref _diagChatRemovedCount);
            }
            else if (update is UpdateChatPosition updateChatPosition)
            {
#if DEBUG || AMUGRAM_DIAGNOSTICS
                Interlocked.Increment(ref _diagChatPositionCount);
#endif
                if (_chats.TryGetValue(updateChatPosition.ChatId, out Chat value))
                {
                    Monitor.Enter(value);

                    int i;
                    for (i = 0; i < value.Positions.Count; i++)
                    {
                        if (value.Positions[i].List.ToId()  == updateChatPosition.Position.List.ToId())
                        {
                            break;
                        }
                    }

                    var newPositions = new List<ChatPosition>(value.Positions.Count + (updateChatPosition.Position.Order == 0 ? 0 : 1) - (i < value.Positions.Count ? 1 : 0));
                    if (updateChatPosition.Position.Order != 0)
                    {
                        newPositions.Add(updateChatPosition.Position);
                    }

                    for (int j = 0; j < value.Positions.Count; j++)
                    {
                        if (j != i)
                        {
                            newPositions.Add(value.Positions[j]);
                        }
                    }

                    SetChatPositions(value, newPositions);

                    Monitor.Exit(value);
                }
            }
            else if (update is UpdateChatReadInbox updateChatReadInbox)
            {
                if (_chats.TryGetValue(updateChatReadInbox.ChatId, out Chat value))
                {
                    value.UnreadCount = updateChatReadInbox.UnreadCount;
                    value.LastReadInboxMessageId = updateChatReadInbox.LastReadInboxMessageId;
                }
            }
            else if (update is UpdateChatReadOutbox updateChatReadOutbox)
            {
                if (_chats.TryGetValue(updateChatReadOutbox.ChatId, out Chat value))
                {
                    value.LastReadOutboxMessageId = updateChatReadOutbox.LastReadOutboxMessageId;
                }
            }
            else if (update is UpdateChatReplyMarkup updateChatReplyMarkup)
            {
                if (_chats.TryGetValue(updateChatReplyMarkup.ChatId, out Chat value))
                {
                    value.ReplyMarkupMessageId = updateChatReplyMarkup.ReplyMarkupMessage?.Id ?? 0;
                }
            }
            else if (update is UpdateChatVideoChat updateChatVideoChat)
            {
                if (_chats.TryGetValue(updateChatVideoChat.ChatId, out Chat value))
                {
                    value.VideoChat = updateChatVideoChat.VideoChat;
                }
            }
            else if (update is UpdateChatTitle updateChatTitle)
            {
                if (_chats.TryGetValue(updateChatTitle.ChatId, out Chat value))
                {
                    value.Title = updateChatTitle.Title;
                }
            }
            else if (update is UpdateChatUnreadMentionCount updateChatUnreadMentionCount)
            {
                if (_chats.TryGetValue(updateChatUnreadMentionCount.ChatId, out Chat value))
                {
                    value.UnreadMentionCount = updateChatUnreadMentionCount.UnreadMentionCount;
                }
            }
            else if (update is UpdateConnectionState updateConnectionState)
            {
                _connectionState = updateConnectionState.State;
            }
            else if (update is UpdateDeleteMessages updateDeleteMessages)
            {

            }
            else if (update is UpdateDiceEmojis updateDiceEmojis)
            {
                _diceEmojis = updateDiceEmojis.Emojis.ToArray();
            }
            else if (update is UpdateFavoriteStickers updateFavoriteStickers)
            {
                _favoriteStickers = updateFavoriteStickers.StickerIds;
            }
            else if (update is UpdateFile updateFile)
            {
                if (_avatarRequests.ContainsKey(updateFile.File.Id)) RememberAvatarFile(updateFile.File);
                CustomEmojiInlineHelper.OnFileUpdated(this, updateFile.File);
                if (TryGetChatForFileId(updateFile.File.Id, out Chat chat))
                {
                    chat.UpdateFile(updateFile.File);
                }

                if (TryGetUserForFileId(updateFile.File.Id, out User user))
                {
                    user.UpdateFile(updateFile.File);
                }
            }
            else if (update is UpdateFileGenerationStart updateFileGenerationStart)
            {

            }
            else if (update is UpdateFileGenerationStop updateFileGenerationStop)
            {

            }
            else if (update is UpdateInstalledStickerSets updateInstalledStickerSets)
            {
                if (updateInstalledStickerSets.StickerType is StickerTypeMask)
                {
                    _installedMaskSets = updateInstalledStickerSets.StickerSetIds;
                }
                else
                {
                    _installedStickerSets = updateInstalledStickerSets.StickerSetIds;
                }
            }
            else if (update is UpdateLanguagePackStrings updateLanguagePackStrings)
            {
                _locale.Handle(updateLanguagePackStrings);

                // Language cache updates are internal; do not insert debug messages into 777000.
            }
            else if (update is UpdateMessageContent updateMessageContent)
            {

            }
            else if (update is UpdateMessageContentOpened updateMessageContentOpened)
            {

            }
            else if (update is UpdateMessageEdited updateMessageEdited)
            {

            }
            else if (update is UpdateMessageInteractionInfo updateMessageInteractionInfo)
            {

            }
            else if (update is UpdateMessageIsPinned updateMessageIsPinned)
            {
                _settings.SetChatPinnedMessage(updateMessageIsPinned.ChatId, 0);
            }
            else if (update is UpdateMessageMentionRead updateMessageMentionRead)
            {
                if (_chats.TryGetValue(updateMessageMentionRead.ChatId, out Chat value))
                {
                    value.UnreadMentionCount = updateMessageMentionRead.UnreadMentionCount;
                }
            }
            else if (update is UpdateMessageSendAcknowledged updateMessageSendAcknowledged)
            {

            }
            else if (update is UpdateMessageSendFailed updateMessageSendFailed)
            {

            }
            else if (update is UpdateMessageSendSucceeded updateMessageSendSucceeded)
            {

            }
            else if (update is UpdateNewChat updateNewChat)
            {
#if DEBUG || AMUGRAM_DIAGNOSTICS
                Interlocked.Increment(ref _diagNewChatCount);
#endif
                if (_chats.TryGetValue(updateNewChat.Chat.Id, out var oldChat) &&
                    oldChat.Type is ChatTypePrivate oldPeer &&
                    (!(updateNewChat.Chat.Type is ChatTypePrivate newPeer) || newPeer.UserId != oldPeer.UserId))
                    ((ICollection<KeyValuePair<long, long>>)_privateChatByUser).Remove(
                        new KeyValuePair<long, long>(oldPeer.UserId, oldChat.Id));
                _chats[updateNewChat.Chat.Id] = updateNewChat.Chat;
                if (updateNewChat.Chat.Type is ChatTypePrivate privatePeer)
                    _privateChatByUser[privatePeer.UserId] = updateNewChat.Chat.Id;
#if DEBUG || AMUGRAM_DIAGNOSTICS
                // ConcurrentDictionary.Count acquires all bucket locks. This
                // count is diagnostic only and is unnecessary for chat caching.
                Interlocked.Exchange(ref _diagCachedChatCount, _chats.Count);
#endif

                Monitor.Enter(updateNewChat.Chat);
                SetChatPositions(updateNewChat.Chat, updateNewChat.Chat.Positions);
                Monitor.Exit(updateNewChat.Chat);

                if (updateNewChat.Chat.Photo != null)
                {
                    if (!(updateNewChat.Chat.Photo.Small.Local.IsDownloadingCompleted && updateNewChat.Chat.Photo.Small.Remote.IsUploadingCompleted))
                    {
                        _chatsMap[updateNewChat.Chat.Photo.Small.Id] = updateNewChat.Chat.Id;
                    }

                    if (!(updateNewChat.Chat.Photo.Big.Local.IsDownloadingCompleted && updateNewChat.Chat.Photo.Big.Remote.IsUploadingCompleted))
                    {
                        _chatsMap[updateNewChat.Chat.Photo.Big.Id] = updateNewChat.Chat.Id;
                    }
                }
            }
            else if (update is UpdateNewMessage updateNewMessage)
            {

            }
            else if (update is UpdateOption updateOption)
            {
                _options.Handle(updateOption);

                if (updateOption.Name == "my_id" && updateOption.Value is OptionValueInteger myId)
                {
                    _settings.UserId = myId.Value;

#if !DEBUG
                    Microsoft.AppCenter.AppCenter.SetUserId($"uid={myId.Value}");
#endif
                }
            }
            else if (update is UpdateRecentStickers updateRecentStickers)
            {

            }
            else if (update is UpdateSavedAnimations updateSavedAnimations)
            {
                _savedAnimations = updateSavedAnimations.AnimationIds;
            }
            else if (update is UpdateScopeNotificationSettings updateScopeNotificationSettings)
            {
                _scopeNotificationSettings[updateScopeNotificationSettings.Scope.GetType()] = updateScopeNotificationSettings.NotificationSettings;
            }
            else if (update is UpdateSecretChat updateSecretChat)
            {
                _secretChats[updateSecretChat.SecretChat.Id] = updateSecretChat.SecretChat;
            }
            else if (update is UpdateDefaultBackground UpdateDefaultBackground)
            {
                if (UpdateDefaultBackground.ForDarkTheme)
                {
                    _selectedBackgroundDark = UpdateDefaultBackground.Background;
                }
                else
                {
                    _selectedBackground = UpdateDefaultBackground.Background;
                }
            }
            else if (update is UpdateServiceNotification updateServiceNotification)
            {

            }
            else if (update is UpdateStickerSet updateStickerSet)
            {
                if (string.Equals(updateStickerSet.StickerSet.Name, Options.AnimatedEmojiStickerSetName, StringComparison.OrdinalIgnoreCase))
                {
                    _animatedSet[(int)AnimatedSetType.Emoji] = updateStickerSet.StickerSet;
                }
            }
            else if (update is UpdateSupergroup updateSupergroup)
            {
                _supergroups[updateSupergroup.Supergroup.Id] = updateSupergroup.Supergroup;
            }
            else if (update is UpdateSupergroupFullInfo updateSupergroupFullInfo)
            {
                _supergroupsFull[updateSupergroupFullInfo.SupergroupId] = updateSupergroupFullInfo.SupergroupFullInfo;
            }
            else if (update is UpdateCommunity updateCommunity)
            {
                _communities[updateCommunity.Community.Id] = updateCommunity.Community;
            }
            else if (update is UpdateCommunityFullInfo updateCommunityFullInfo)
            {
                _communitiesFull[updateCommunityFullInfo.CommunityId] = updateCommunityFullInfo.CommunityFullInfo;
            }
            else if (update is UpdateTermsOfService updateTermsOfService)
            {

            }
            else if (update is UpdateTrendingStickerSets updateTrendingStickerSets)
            {

            }
            else if (update is UpdateUnreadChatCount updateUnreadChatCount)
            {
                SetUnreadCount(updateUnreadChatCount.ChatList, chatCount: updateUnreadChatCount);
            }
            else if (update is UpdateUnreadMessageCount updateUnreadMessageCount)
            {
                SetUnreadCount(updateUnreadMessageCount.ChatList, messageCount: updateUnreadMessageCount);
            }
            else if (update is UpdateUser updateUser)
            {
                if (_users.TryGetValue(updateUser.User.Id, out var previousUser))
                    ForgetReplacedPhotoFiles(_usersMap, updateUser.User.Id,
                        previousUser.ProfilePhoto?.Small, previousUser.ProfilePhoto?.Big,
                        updateUser.User.ProfilePhoto?.Small, updateUser.User.ProfilePhoto?.Big);
                _users[updateUser.User.Id] = updateUser.User;

                if (updateUser.User.ProfilePhoto != null)
                {
                    if (!(updateUser.User.ProfilePhoto.Small.Local.IsDownloadingCompleted && updateUser.User.ProfilePhoto.Small.Remote.IsUploadingCompleted))
                    {
                        _usersMap[updateUser.User.ProfilePhoto.Small.Id] = updateUser.User.Id;
                    }

                    if (!(updateUser.User.ProfilePhoto.Big.Local.IsDownloadingCompleted && updateUser.User.ProfilePhoto.Big.Remote.IsUploadingCompleted))
                    {
                        _usersMap[updateUser.User.ProfilePhoto.Big.Id] = updateUser.User.Id;
                    }
                }
            }
            else if (update is UpdateChatAction updateUserChatAction)
            {
                // Serialize removal with insertion so an action cannot be added
                // to a dictionary just after it has been removed from the index.
                lock (_chatActions)
                {
                    if (updateUserChatAction.Action is ChatActionCancel)
                    {
                        if (_chatActions.TryGetValue(updateUserChatAction.ChatId, out var actions))
                        {
                            actions.TryRemove(updateUserChatAction.SenderId, out _);
                            if (actions.IsEmpty) _chatActions.TryRemove(updateUserChatAction.ChatId, out _);
                        }
                    }
                    else
                    {
                        var actions = _chatActions.GetOrAdd(updateUserChatAction.ChatId, x => new ConcurrentDictionary<MessageSender, ChatAction>(new MessageSenderEqualityComparer()));
                        actions[updateUserChatAction.SenderId] = updateUserChatAction.Action;
                    }
                }
            }
            else if (update is UpdateUserFullInfo updateUserFullInfo)
            {
                _usersFull[updateUserFullInfo.UserId] = updateUserFullInfo.UserFullInfo;
            }
            else if (update is UpdateUserPrivacySettingRules updateUserPrivacySettingRules)
            {

            }
            else if (update is UpdateProfileAccentColors updateProfileAccentColors)
            {
                lock (_profileAccentColorsSync)
                {
                    _profileAccentColors = updateProfileAccentColors.Colors?.ToArray() ?? Array.Empty<ProfileAccentColor>();
                    _availableProfileAccentColorIds = updateProfileAccentColors.AvailableAccentColorIds?.ToArray() ?? Array.Empty<int>();
                    _hasProfileAccentColors = true;
                }
            }
            else if (update is UpdateUserStatus updateUserStatus)
            {
                if (_users.TryGetValue(updateUserStatus.UserId, out User value))
                {
                    value.Status = updateUserStatus.Status;
                }
            }

            _aggregator.Publish(update);

            // Avatar ownership lasts as long as its chat/user cache. A completed
            // download can later be evicted or downloaded again; dropping ownership
            // here prevented subsequent UpdateFile events from refreshing those rows.

        }
    }

    public enum AnimatedSetType
    {
        Emoji
    }

    public class ChatListUnreadCount
    {
        public ChatList ChatList { get; set; }

        public UpdateUnreadChatCount UnreadChatCount { get; set; }
        public UpdateUnreadMessageCount UnreadMessageCount { get; set; }
    }

    public class FileContext<T> : ConcurrentDictionary<int, List<T>>
    {
        public new List<T> this[int id]
        {
            get
            {
                if (TryGetValue(id, out List<T> items))
                {
                    return items;
                }

                return this[id] = new List<T>();
            }
            set
            {
                base[id] = value;
            }
        }
    }

    public class FlatFileContext<T> : ConcurrentDictionary<int, T>
    {
        // File ownership is populated by TDLib update callbacks and read again by
        // UI subscribers while those updates are being published. Dictionary<> is
        // not safe for that access pattern on .NET Native/ARM and was the source of
        // EV:UpdateFile>MainPage:Exception. Keep the old Remove API used above.
        public bool Remove(int id)
        {
            T value;
            return TryRemove(id, out value);
        }
    }

    static class TdExtensions
    {
        public static void Send(this Client client, Function function, Action<BaseObject> handler)
        {
            if (handler == null)
            {
                client.Send(function, null);
            }
            else
            {
                client.Send(function, new TdHandler(handler));
            }
        }

        public static void Send(this Client client, Function function)
        {
            client.Send(function, null);
        }

        public static Task<BaseObject> SendAsync(this Client client, Function function)
        {
            var tsc = new TdCompletionSource();
            client.Send(function, tsc);

            return tsc.Task;
        }



        public static bool CodeEquals(this Error error, ErrorCode code)
        {
            if (error == null)
            {
                return false;
            }

            if (Enum.IsDefined(typeof(ErrorCode), error.Code))
            {
                return (ErrorCode)error.Code == code;
            }

            return false;
        }

        public static bool TypeEquals(this Error error, ErrorType type)
        {
            if (error == null || error.Message == null)
            {
                return false;
            }

            var strings = error.Message.Split(':');
            var typeString = strings[0];
            if (Enum.IsDefined(typeof(ErrorType), typeString))
            {
                var value = (ErrorType)Enum.Parse(typeof(ErrorType), typeString, true);

                return value == type;
            }

            return false;
        }
    }

    class TdCompletionSource : TaskCompletionSource<BaseObject>, ClientResultHandler
    {
        public void OnResult(BaseObject result)
        {
            SetResult(result);
        }
    }

    class TdHandler : ClientResultHandler
    {
        private Action<BaseObject> _callback;

        public TdHandler(Action<BaseObject> callback)
        {
            _callback = callback;
        }

        public void OnResult(BaseObject result)
        {
            _callback(result);
        }
    }

    public class MessageSenderEqualityComparer : IEqualityComparer<MessageSender>
    {
        public bool Equals(MessageSender x, MessageSender y)
        {
            return x.IsEqual(y);
        }

        public int GetHashCode(MessageSender obj)
        {
            if (obj is MessageSenderUser user)
            {
                return user.UserId.GetHashCode();
            }
            else if (obj is MessageSenderChat chat)
            {
                return chat.ChatId.GetHashCode();
            }

            return obj.GetHashCode();
        }
    }
}
