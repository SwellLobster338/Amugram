using System;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Storage;
using System.Collections.Generic;
using Telegram.Td.Api;
using Amugram.Services;
using Amugram.Common;
using Windows.Data.Json;
using JsonValue = Windows.Data.Json.JsonValue;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;
using Windows.UI.Xaml.Shapes;
using Windows.UI.Core;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Markup;
using Windows.System;
using Windows.UI.ViewManagement;
using Windows.ApplicationModel.DataTransfer;
using Windows.Networking.BackgroundTransfer;
using Windows.Storage.Pickers;
using Windows.UI.Notifications;
using Windows.UI;
using Windows.Devices.Sensors;
using Windows.Foundation;
using Unigram.Native;
using Amugram.Navigation;

namespace Amugram.Views
{
    public sealed partial class MiniAppPage : HostedPage, INavigablePage
    {
        private WebView _web;
#if VENETIUM_MINIAPP
        private Amugram.Venetium.MiniAppView _nativeView;
        private bool _nativeReceivedEvent;
        private PointerEventHandler _nativePointerHandler;
#endif
        private IProtoService _service;
        private Uri _origin;
        private long _launchId;
        private long _botId;
        private long _sourceChatId;
        private string _buttonText;
        private bool _keyboard;
        private readonly Button _mainButton;
        private readonly Button _secondaryButton;
        private JsonObject _mainButtonSettings;
        private JsonObject _secondaryButtonSettings;
        private readonly Grid _buttonBar;
        private readonly Grid _layout;
        private TextBlock _headerTitle;
        private Grid _miniAppHeader;
        private SymbolIcon _miniAppRefreshIcon;
        private Amugram.Controls.BackButton _miniAppHeaderBack;
        private string _secondaryPosition = "left";
        private readonly Grid _settingsBar;
        private readonly Button _settingsButton;
        private readonly Grid _errorPanel;
        private readonly TextBlock _errorText;
        private bool _nativeMemoryPressureFailure;
        private readonly Button _retryButton;
        private readonly Amugram.Common.MiniAppLocation _location = new Amugram.Common.MiniAppLocation();
        private readonly MiniAppBiometry _biometry = new MiniAppBiometry();
        private Uri _canonicalMiniAppLink;
        private bool _homeRequestActive;
        private DateTimeOffset _lastHomeGesture = DateTimeOffset.MinValue;
        private MiniAppQrScanner _qrScanner;
        private bool _qrClosedByApp;
        private bool _backEnabled;
        private bool _needCloseConfirmation;
        private bool _closePromptActive;
        private Action _dismissClosePrompt;
        private readonly System.Threading.SemaphoreSlim _customRequests = new System.Threading.SemaphoreSlim(8);
        private int _customMethodTraceCount;
        private int _customIngressTraceCount;
        private int _bridgeTraceCount;
        private readonly HashSet<string> _postEventMemoryTypes = new HashSet<string>(StringComparer.Ordinal);
        private static readonly object PostCloseMemoryLock = new object();
        private static System.Threading.CancellationTokenSource PostCloseMemoryCancellation;
#if DEBUG || AMUGRAM_DIAGNOSTICS
        private static readonly object BridgeLogLock = new object();
        private static readonly Queue<string> BridgeLogQueue = new Queue<string>();
        private static readonly Dictionary<string, long> BridgeLogLastRepeated = new Dictionary<string, long>();
        private static bool BridgeLogWorker;
        private static long BridgeLogBytes;
        private static bool BridgeLogInitialized;
        private static readonly HashSet<string> BridgeLogEvents = new HashSet<string>(StringComparer.Ordinal)
        {
            "accelerometer_changed",
            "accelerometer_failed",
            "accelerometer_started",
            "accelerometer_stopped",
            "activated",
            "back_button_pressed",
            "biometry_auth_requested",
            "biometry_info_received",
            "biometry_token_updated",
            "clipboard_text_received",
            "content_safe_area_changed",
            "custom_method_invoked",
            "deactivated",
            "device_orientation_changed",
            "device_orientation_failed",
            "device_orientation_started",
            "device_orientation_stopped",
            "device_storage_cleared",
            "device_storage_failed",
            "device_storage_key_received",
            "device_storage_key_saved",
            "emoji_status_access_requested",
            "emoji_status_failed",
            "file_download_requested",
            "fullscreen_changed",
            "fullscreen_failed",
            "gyroscope_changed",
            "gyroscope_failed",
            "gyroscope_started",
            "gyroscope_stopped",
            "home_screen_added",
            "home_screen_checked",
            "home_screen_failed",
            "invoice_closed",
            "location_checked",
            "location_requested",
            "main_button_pressed",
            "native_failed",
            "phone_requested",
            "popup_closed",
            "prepared_message_failed",
            "prepared_message_sent",
            "qr_text_received",
            "requested_chat_failed",
            "requested_chat_sent",
            "safe_area_changed",
            "scan_qr_popup_closed",
            "secondary_button_pressed",
            "secure_storage_cleared",
            "secure_storage_failed",
            "secure_storage_key_received",
            "secure_storage_key_saved",
            "settings_button_pressed",
            "theme_changed",
            "viewport_changed",
            "web_app_add_to_home_screen",
            "web_app_allowed_protocols",
            "web_app_biometry_get_info",
            "web_app_biometry_open_settings",
            "web_app_biometry_request_access",
            "web_app_biometry_request_auth",
            "web_app_biometry_update_token",
            "web_app_check_home_screen",
            "web_app_check_location",
            "web_app_close",
            "web_app_close_scan_qr_popup",
            "web_app_data_send",
            "web_app_device_storage_clear",
            "web_app_device_storage_get_key",
            "web_app_device_storage_save_key",
            "web_app_exit_fullscreen",
            "web_app_expand",
            "web_app_hide_keyboard",
            "web_app_invoke_custom_method",
            "web_app_open_invoice",
            "web_app_open_link",
            "web_app_open_location_settings",
            "web_app_open_popup",
            "web_app_open_scan_qr_popup",
            "web_app_open_tg_link",
            "web_app_read_text_from_clipboard",
            "web_app_ready",
            "web_app_request_chat",
            "web_app_request_content_safe_area",
            "web_app_request_emoji_status_access",
            "web_app_request_file_download",
            "web_app_request_fullscreen",
            "web_app_request_location",
            "web_app_request_phone",
            "web_app_request_safe_area",
            "web_app_request_theme",
            "web_app_request_viewport",
            "web_app_request_write_access",
            "web_app_secure_storage_clear",
            "web_app_secure_storage_get_key",
            "web_app_secure_storage_restore_key",
            "web_app_secure_storage_save_key",
            "web_app_send_prepared_message",
            "web_app_set_background_color",
            "web_app_set_bottom_bar_color",
            "web_app_set_emoji_status",
            "web_app_set_header_color",
            "web_app_setup_back_button",
            "web_app_setup_closing_behavior",
            "web_app_setup_main_button",
            "web_app_setup_secondary_button",
            "web_app_setup_settings_button",
            "web_app_setup_swipe_behavior",
            "web_app_share_to_story",
            "web_app_start_accelerometer",
            "web_app_start_device_orientation",
            "web_app_start_gyroscope",
            "web_app_stop_accelerometer",
            "web_app_stop_device_orientation",
            "web_app_stop_gyroscope",
            "web_app_switch_inline_query",
            "web_app_toggle_orientation_lock",
            "web_app_trigger_haptic_feedback",
            "write_access_requested",
        };

        // Only fixed labels and numeric measurements are passed to this log.
        private static void TraceBridge(string direction, string type, string stage, long elapsed = 0)
        {
            try
            {
                var safeType = type != null && BridgeLogEvents.Contains(type) ? type : "other";
                lock (BridgeLogLock)
                {
                    if (safeType == "accelerometer_changed" || safeType == "gyroscope_changed" ||
                        safeType == "device_orientation_changed" ||
                        safeType == "viewport_changed" || safeType == "web_app_request_viewport" ||
                        safeType == "safe_area_changed" || safeType == "content_safe_area_changed")
                    {
                        var key = direction + ":" + safeType;
                        var now = System.Diagnostics.Stopwatch.GetTimestamp();
                        if (BridgeLogLastRepeated.TryGetValue(key, out var previous) &&
                            now - previous < System.Diagnostics.Stopwatch.Frequency) return;
                        BridgeLogLastRepeated[key] = now;
                    }
                    if (BridgeLogQueue.Count >= 256) return;
                    var line = DateTimeOffset.UtcNow.ToString("O") + " direction=" + direction +
                        " type=" + safeType + " stage=" + stage + " elapsed_ms=" + elapsed + "\n";
                    BridgeLogQueue.Enqueue(line);
                    if (!BridgeLogWorker)
                    {
                        BridgeLogWorker = true;
                        System.Threading.Tasks.Task.Run((Action)DrainBridgeLog);
                    }
                }
            }
            catch (Exception) { /* Diagnostics must never interrupt the bridge. */ }
        }

        // The method is supplied by web content. Record only short identifier-shaped
        // names; never write parameters, request IDs, response JSON, or error text.
        private static string SafeCustomMethodName(string method)
        {
            if (string.IsNullOrEmpty(method) || method.Length > 48 ||
                method[0] < 'a' || method[0] > 'z') return "other";
            for (var i = 1; i < method.Length; i++)
            {
                var c = method[i];
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                    (c >= '0' && c <= '9') || c == '_')) return "other";
            }
            return method;
        }

        private static void TraceCustomMethodOutcome(string method, string outcome, int code, long elapsed)
        {
            try
            {
                lock (BridgeLogLock)
                {
                    if (BridgeLogQueue.Count >= 256) return;
                    BridgeLogQueue.Enqueue(DateTimeOffset.UtcNow.ToString("O") +
                        " direction=request type=web_app_invoke_custom_method stage=outcome method=" +
                        SafeCustomMethodName(method) + " outcome=" + outcome + " code=" + code +
                        " elapsed_ms=" + elapsed + "\n");
                    if (!BridgeLogWorker)
                    {
                        BridgeLogWorker = true;
                        System.Threading.Tasks.Task.Run((Action)DrainBridgeLog);
                    }
                }
            }
            catch (Exception) { /* Diagnostics must never interrupt the bridge. */ }
        }

        // A single background writer preserves event order and rotates the log.
        private static void DrainBridgeLog()
        {
            while (true)
            {
                string batch;
                lock (BridgeLogLock)
                {
                    if (BridgeLogQueue.Count == 0)
                    {
                        BridgeLogWorker = false;
                        return;
                    }
                    var buffer = new System.Text.StringBuilder();
                    while (BridgeLogQueue.Count > 0) buffer.Append(BridgeLogQueue.Dequeue());
                    batch = buffer.ToString();
                }
                try
                {
                    var path = System.IO.Path.Combine(ApplicationData.Current.LocalFolder.Path, "MiniAppBridgeTrace.txt");
                    if (!BridgeLogInitialized)
                    {
                        BridgeLogBytes = System.IO.File.Exists(path) ? new FileInfo(path).Length : 0;
                        BridgeLogInitialized = true;
                    }
                    var length = System.Text.Encoding.UTF8.GetByteCount(batch);
                    if (BridgeLogBytes + length > 65536)
                    {
                        if (System.IO.File.Exists(path)) System.IO.File.Copy(path, path + ".previous", true);
                        System.IO.File.WriteAllText(path, string.Empty);
                        BridgeLogBytes = 0;
                    }
                    System.IO.File.AppendAllText(path, batch);
                    BridgeLogBytes += length;
                }
                catch (Exception) { BridgeLogInitialized = false; }
            }
        }
#else
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        private static void TraceBridge(string direction, string type, string stage, long elapsed = 0) { }
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        private static void TraceCustomMethodOutcome(string method, string outcome, int code, long elapsed) { }
#endif
        private int _viewportTraceCount;
        private bool _permissionPromptActive;
        private ContentDialog _localNetworkPrompt;
        private bool _popupActive;
        private bool _linkPromptActive;
        private bool _fileDownloadPromptActive;
        private bool _invoiceActive;
        private bool _preparedMessageActive;
        private System.Threading.CancellationTokenSource _preparedCancellation;

        private bool _storyDraftActive;
        private System.Threading.CancellationTokenSource _storyCancellation;
        private System.Threading.CancellationTokenSource _invoiceCancellation;
        private bool _requestChatPromptActive;
        private DateTimeOffset _lastMiniAppInteraction = DateTimeOffset.MinValue;
        private bool _openLinkUsedSinceInteraction;
        private readonly Queue<DateTimeOffset> _popupTimes = new Queue<DateTimeOffset>();
        private double _lastHeight;
        private int _navigationGeneration;
        private System.Threading.CancellationTokenSource _memorySampleCancellation;
        private bool _longScriptReported;
        private int _proxyCallbackEntryReported;
        private bool _miniAppWindowVisible;
        private IDisposable _emojiSuspension;
        private bool _constrainedMiniApp;
        private bool _visibilityHandlerAttached;
        private bool _miniAppEnteredFullscreen;
        private bool _hapticFeedbackActive;
        private long _lastHapticTimestamp;
        private const int MiniAppHapticCooldownMs = 250;
        private readonly Amugram.Common.MiniAppOrientationLock _orientationLock = new Amugram.Common.MiniAppOrientationLock();
        private Amugram.Common.MiniAppAccelerometerBridge _accelerometerBridge;
        private int _accelerometerGeneration;
        private Amugram.Common.MiniAppGyroscopeBridge _gyroscopeBridge;
        private int _gyroscopeGeneration;
        private Inclinometer _orientationSensor;
        private TypedEventHandler<Inclinometer, InclinometerReadingChangedEventArgs> _orientationReading;
        private int _orientationGeneration;
        private static bool _inlineModuleProbeStarted;

        public MiniAppPage()
        {
            InitializeComponent();
            NavigationCacheMode = NavigationCacheMode.Disabled;
            Header = _miniAppHeader = CreateHeader();
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.construct.main_button.before");
            _mainButton = new Button { HorizontalAlignment = HorizontalAlignment.Stretch, Visibility = Visibility.Collapsed, MinHeight = 48 };
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.construct.main_button.after");
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.construct.secondary_button.before");
            _secondaryButton = new Button { HorizontalAlignment = HorizontalAlignment.Stretch, Visibility = Visibility.Collapsed, MinHeight = 48 };
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.construct.secondary_button.after");
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.construct.button_bar.before");
            _buttonBar = new Grid();
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.construct.button_bar.after");
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.construct.settings_bar.before");
            _settingsBar = new Grid { Visibility = Visibility.Collapsed, MinHeight = 44 };
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.construct.settings_bar.after");
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.construct.settings_button.before");
            _settingsButton = new Button { Content = "⋮", HorizontalAlignment = HorizontalAlignment.Right };
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.construct.settings_button.after");
            _errorPanel = new Grid { Visibility = Visibility.Collapsed };
            _retryButton = new Button { Content = Strings.Resources.Retry, MinHeight = 48, HorizontalAlignment = HorizontalAlignment.Center };
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.construct.layout.before");
            _layout = new Grid();
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.construct.layout.after");
            _layout.RowDefinitions.Add(new RowDefinition());
            _layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _layout.RowDefinitions.Insert(0, new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(_settingsBar, 0);
            _settingsBar.Children.Add(_settingsButton);
            _layout.Children.Add(_settingsBar);
            var errorContent = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(24) };
            _errorText = new TextBlock { Text = Strings.Resources.MiniAppLoadFailed, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, FontSize = 18, Margin = new Thickness(0, 0, 0, 16) };
            errorContent.Children.Add(_errorText);
            errorContent.Children.Add(_retryButton);
            _errorPanel.Children.Add(errorContent);
            Grid.SetRow(_errorPanel, 1);
            _layout.Children.Add(_errorPanel);
            Grid.SetRow(_buttonBar, 2);
            _layout.Children.Add(_buttonBar);
            Content = _layout;
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(_settingsButton, Amugram.Strings.Resources.Settings);
            AttachPageHandlers();
        }

        private bool _pageHandlersAttached;
        private Button _headerRetryButton;

        private void AttachPageHandlers()
        {
            if (_pageHandlersAttached) return;
            _pageHandlersAttached = true;
            Loaded += PageLoaded;
            Unloaded += PageUnloaded;
            _settingsButton.Click += SettingsButtonClick;
            _retryButton.Click += RetryButtonClick;
            _mainButton.Click += MainButtonClick;
            _secondaryButton.Click += SecondaryButtonClick;
            if (_headerRetryButton != null) _headerRetryButton.Click += HeaderRetryClick;
            _layout.SizeChanged += LayoutSizeChanged;
        }

        private void DetachPageHandlers()
        {
            if (!_pageHandlersAttached) return;
            _pageHandlersAttached = false;
            Loaded -= PageLoaded;
            Unloaded -= PageUnloaded;
            _settingsButton.Click -= SettingsButtonClick;
            _retryButton.Click -= RetryButtonClick;
            _mainButton.Click -= MainButtonClick;
            _secondaryButton.Click -= SecondaryButtonClick;
            if (_headerRetryButton != null) _headerRetryButton.Click -= HeaderRetryClick;
            _layout.SizeChanged -= LayoutSizeChanged;
        }

        private void PageLoaded(object sender, RoutedEventArgs e) => AcquireMiniAppMemoryScope();
        private void PageUnloaded(object sender, RoutedEventArgs e)
        {
            TraceBridge("lifecycle", null, "unloaded");
            ReleaseMiniAppMemoryScope();
        }
        private void SettingsButtonClick(object sender, RoutedEventArgs e)
        {
            SendEvent("settings_button_pressed", "null");
            RegisterMiniAppInteraction();
        }
        private void MainButtonClick(object sender, RoutedEventArgs e)
        {
            SendEvent("main_button_pressed", "null");
            RegisterMiniAppInteraction();
        }
        private void SecondaryButtonClick(object sender, RoutedEventArgs e)
        {
            SendEvent("secondary_button_pressed", "null");
            RegisterMiniAppInteraction();
        }
        private void RetryButtonClick(object sender, RoutedEventArgs e) => RetryNavigation();
        private void HeaderRetryClick(object sender, RoutedEventArgs e) => RetryCurrentMiniApp();
        private void LayoutSizeChanged(object sender, SizeChangedEventArgs e) => SendViewport();

        private void EnsureLegacyWebView()
        {
            if (_web != null) return;
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.legacy_webview.create.before");
            var web = new WebView();
            web.PointerPressed += LegacyWebPointerPressed;
            web.Loaded += LegacyWebLoaded;
            web.NavigationStarting += NavigationStarting;
            web.ContentLoading += WebContentLoading;
            web.NavigationCompleted += NavigationCompleted;
            web.DOMContentLoaded += DocumentContentLoaded;
            web.LongRunningScriptDetected += LongRunningScriptDetected;
            web.ScriptNotify += ScriptNotify;
            Grid.SetRow(web, 1);
            _web = web;
            _layout.Children.Add(web);
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.legacy_webview.create.after");
        }

        private void LegacyWebPointerPressed(object sender, PointerRoutedEventArgs e) => RegisterMiniAppInteraction();
        private void LegacyWebLoaded(object sender, RoutedEventArgs e) => SendViewport(true);

        private void ReleaseLegacyWebView()
        {
            var web = _web;
            if (web == null) return;
            _web = null;
            web.PointerPressed -= LegacyWebPointerPressed;
            web.Loaded -= LegacyWebLoaded;
            web.NavigationStarting -= NavigationStarting;
            web.ContentLoading -= WebContentLoading;
            web.NavigationCompleted -= NavigationCompleted;
            web.DOMContentLoaded -= DocumentContentLoaded;
            web.LongRunningScriptDetected -= LongRunningScriptDetected;
            web.ScriptNotify -= ScriptNotify;
            if (_layout.Children.Contains(web)) _layout.Children.Remove(web);
            try { web.NavigateToString(string.Empty); } catch (Exception) { }
        }

        private Grid CreateHeader()
        {
            var header = new Grid
            {
                Height = 48,
                Style = (Style)Resources["MiniAppHeaderStyle"]
            };

            var waveCanvas = new Canvas { Width = 720, Height = 96, IsHitTestVisible = false };
            AddWave(waveCanvas,
                "M0,82 C60,80 95,68 145,68 C190,68 205,42 252,38 C299,34 319,64 363,64 C411,64 425,30 473,28 C522,26 542,58 588,59 C635,60 675,64 720,64 L720,96 L0,96 Z",
                Color.FromArgb(255, 0x15, 0x9B, 0xE7));
            AddWave(waveCanvas,
                "M0,86 C68,84 110,74 155,76 C208,78 220,58 270,55 C320,52 342,75 385,75 C434,75 456,50 505,49 C557,48 576,70 618,72 C660,74 690,72 720,70 L720,96 L0,96 Z",
                Color.FromArgb(255, 0x08, 0x74, 0xD1));
            AddWave(waveCanvas,
                "M0,91 C80,89 110,82 162,83 C214,84 228,70 278,68 C330,66 348,84 396,85 C448,86 467,66 520,65 C572,64 588,82 634,83 C675,84 700,78 720,76 L720,96 L0,96 Z",
                Color.FromArgb(255, 0x06, 0x4C, 0x9A));
            AddWave(waveCanvas,
                "M0,73 C90,72 125,89 224,80 C326,70 365,62 452,72 C550,83 628,93 720,75 L720,84 C628,102 550,92 452,81 C365,71 326,79 224,88 C125,97 90,81 0,82 Z",
                Color.FromArgb(255, 0x22, 0xC8, 0xEB));
            AddWave(waveCanvas,
                "M0,82 C90,81 125,97 224,88 C326,79 365,71 452,81 C550,92 628,102 720,84 L720,96 L0,96 Z",
                Color.FromArgb(255, 0x00, 0xBC, 0xE5));
            var waves = new Viewbox
            {
                Stretch = Stretch.Fill,
                Height = 48,
                VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false,
                Child = waveCanvas
            };
            header.Children.Add(waves);

            var content = new Grid { Height = 48, Padding = new Thickness(0, 0, 8, 0) };
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            content.ColumnDefinitions.Add(new ColumnDefinition());
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var back = new Amugram.Controls.BackButton
            {
                Width = 40,
                Height = 48,
                Margin = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Stretch
            };
            _miniAppHeaderBack = back;
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(back, Strings.Resources.Back);
            content.Children.Add(back);

            _headerTitle = new TextBlock
            {
                Text = Constants.AppDisplayName,
                FontSize = 20,
                FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                Style = (Style)Resources["MiniAppTitleStyle"],
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(_headerTitle, 1);
            content.Children.Add(_headerTitle);
            var retry = new Button
            {
                Content = _miniAppRefreshIcon = new SymbolIcon(Symbol.Refresh)
                {
                    Style = (Style)Resources["MiniAppRefreshStyle"]
                },
                Width = 44,
                Height = 44,
                Padding = new Thickness(0),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(retry, Strings.Resources.Retry);
            ToolTipService.SetToolTip(retry, Strings.Resources.Retry);
            _headerRetryButton = retry;
            Grid.SetColumn(retry, 2);
            content.Children.Add(retry);
            header.Children.Add(content);
            return header;
        }

        private static void AddWave(Canvas canvas, string geometry, Color color)
        {
            var path = XamlReader.Load(
                "<Path xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" Data=\"" + geometry + "\" />") as Windows.UI.Xaml.Shapes.Path;
            if (path == null)
                return;

            path.Fill = new SolidColorBrush(color);
            path.IsHitTestVisible = false;
            canvas.Children.Add(path);
        }

        private void UpdateHeaderTitle()
        {
            var user = _service?.GetUser(_botId);
            var title = user?.GetFullName();
            if (string.IsNullOrWhiteSpace(title))
                title = string.IsNullOrWhiteSpace(_buttonText) ? Constants.AppDisplayName : _buttonText;
            _headerTitle.Text = title;
        }

        internal static bool NeedsMemoryRelief()
        {
            try
            {
                var limit = Windows.System.MemoryManager.AppMemoryUsageLimit;
                var usage = Windows.System.MemoryManager.AppMemoryUsage;
                return limit > 0 && (limit <= 512UL * 1024 * 1024 || usage >= limit - limit / 4);
            }
            catch (Exception) { return false; }
        }

        internal static void PrepareMemoryForNavigation()
        {
            if (!NeedsMemoryRelief()) return;
            PlaceholderHelper.ClearAvatarCache();
            Amugram.Controls.CustomEmojiInlineHelper.ClearCache();
        }

        private void ReclaimMemoryBeforeEngine()
        {
            if (!_constrainedMiniApp) return;
            try
            {
                var limit = Windows.System.MemoryManager.AppMemoryUsageLimit;
                var usage = Windows.System.MemoryManager.AppMemoryUsage;
                if (limit == 0) return;
                // The engine itself can take us past 40% before the first
                // frame. On phones, collect detached chat visuals earlier.
                if (limit <= 512UL * 1024 * 1024 ? usage < limit / 4 : usage < limit / 5 * 2) return;
                PlaceholderHelper.ClearAvatarCache();
                Amugram.Controls.CustomEmojiInlineHelper.ClearCache();
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.memory.collect.before usage=" +
                    Windows.System.MemoryManager.AppMemoryUsage);
                GC.Collect();
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.memory.collect.after usage=" +
                    Windows.System.MemoryManager.AppMemoryUsage);
            }
            catch (Exception error)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.memory.collect.failed type=" + error.GetType().Name);
            }
        }

        private void AcquireMiniAppMemoryScope()
        {
            if (_origin != null && _constrainedMiniApp && _emojiSuspension == null)
                _emojiSuspension = Amugram.Controls.InlineEmojiPlayback.SuspendForMiniApp();
        }

        private void ReleaseMiniAppMemoryScope()
        {
            var suspension = _emojiSuspension;
            _emojiSuspension = null;
            suspension?.Dispose();
        }

        private static void CancelPostCloseMemorySamples()
        {
            lock (PostCloseMemoryLock)
            {
                var previous = PostCloseMemoryCancellation;
                PostCloseMemoryCancellation = null;
                previous?.Cancel();
            }
        }

        private static void SchedulePostCloseMemorySamples()
        {
            var cancellation = new System.Threading.CancellationTokenSource();
            lock (PostCloseMemoryLock)
            {
                PostCloseMemoryCancellation?.Cancel();
                PostCloseMemoryCancellation = cancellation;
            }
            // Static async work does not retain the closed page or its XAML tree.
            var ignored = SamplePostCloseMemoryAsync(cancellation);
        }

        private static async System.Threading.Tasks.Task SamplePostCloseMemoryAsync(
            System.Threading.CancellationTokenSource cancellation)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                await System.Threading.Tasks.Task.Delay(1000, cancellation.Token);
                TracePostCloseMemory(1000, timer.ElapsedMilliseconds, cancellation);
                await System.Threading.Tasks.Task.Delay(9000, cancellation.Token);
                TracePostCloseMemory(10000, timer.ElapsedMilliseconds, cancellation);
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.post_close_memory.failed type=" + error.GetType().Name);
            }
            finally
            {
                lock (PostCloseMemoryLock)
                {
                    if (ReferenceEquals(PostCloseMemoryCancellation, cancellation)) PostCloseMemoryCancellation = null;
                    cancellation.Dispose();
                }
            }
        }

        private static void TracePostCloseMemory(int targetMilliseconds, long elapsedMilliseconds,
            System.Threading.CancellationTokenSource cancellation)
        {
            lock (PostCloseMemoryLock)
            {
                if (!ReferenceEquals(PostCloseMemoryCancellation, cancellation) || cancellation.IsCancellationRequested) return;
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.post_close_memory target_ms=" +
                    targetMilliseconds + " elapsed_ms=" + elapsedMilliseconds + " usage=" +
                    Windows.System.MemoryManager.AppMemoryUsage + " limit=" +
                    Windows.System.MemoryManager.AppMemoryUsageLimit + " managed_bytes=" + GC.GetTotalMemory(false));
            }
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            if (!_pageHandlersAttached)
            {
                Content = _layout;
                Header = _miniAppHeader;
                AttachPageHandlers();
            }
            try { InitializeMiniApp(e); }
            catch
            {
                _origin = null;
                ReleaseMiniAppMemoryScope();
                throw;
            }
        }

        private void InitializeMiniApp(NavigationEventArgs e)
        {
            TraceBridge("lifecycle", null, "open");
            if (!(e.Parameter is Dictionary<string, object> data) ||
                !data.TryGetValue("service", out var service) || !(service is IProtoService proto) ||
                !data.TryGetValue("url", out var url) || !(url is string address) ||
                !Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != "https")
                return;
            CancelPostCloseMemorySamples();
            _service = proto;
            _launchId = (long)data["launchId"];
            _botId = (long)data["botId"];
            _sourceChatId = data.ContainsKey("sourceChatId") && data["sourceChatId"] is long sourceChatId ? sourceChatId : 0L;
            _buttonText = (string)data["buttonText"];
            _keyboard = (bool)data["keyboard"];
            // Log only the launch host. Query strings and fragments can contain
            // Telegram authorization data and must never enter diagnostics.
            var launchHost = uri.IdnHost;
            if (launchHost.Length <= 253 && Uri.CheckHostName(launchHost) == UriHostNameType.Dns)
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.launch.host=" + launchHost);
            // TDLib supplies the authenticated URL. Verify its fragment shape
            // without persisting any authorization value or identifying fields.
            var fragment = uri.Fragment;
            var initDataPresent = false;
            const string initDataKey = "tgWebAppData=";
            for (var index = fragment.IndexOf(initDataKey, StringComparison.Ordinal);
                index >= 0; index = fragment.IndexOf(initDataKey, index + initDataKey.Length, StringComparison.Ordinal))
            {
                if (index > 0 && fragment[index - 1] != '#' && fragment[index - 1] != '&' &&
                    fragment[index - 1] != '?') continue;
                var valueStart = index + initDataKey.Length;
                initDataPresent = valueStart < fragment.Length && fragment[valueStart] != '&';
                break;
            }
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.launch.fragment_present=" +
                (fragment.Length > 0 ? "1" : "0") + " init_data_present=" + (initDataPresent ? "1" : "0"));
            _origin = uri;
            _postEventMemoryTypes.Clear();
            ResetCloseConfirmation();
            _constrainedMiniApp = NeedsMemoryRelief();
            AcquireMiniAppMemoryScope();
            _location.Reset();
            _lastMiniAppInteraction = DateTimeOffset.MinValue;
            _openLinkUsedSinceInteraction = false;
            _canonicalMiniAppLink = data.TryGetValue("canonicalLink", out var canonical) &&
                canonical is string link && Uri.TryCreate(link, UriKind.Absolute, out var parsed) &&
                MiniAppHomeScreen.IsCanonicalLink(parsed) ? parsed : null;
            _lastHomeGesture = DateTimeOffset.MinValue;
            UpdateHeaderTitle();
            _layout.ClearValue(Panel.BackgroundProperty);
            _settingsBar.ClearValue(Panel.BackgroundProperty);
            _buttonBar.ClearValue(Panel.BackgroundProperty);
            ResetMiniAppHeaderColor();
            _mainButtonSettings = null;
            _secondaryButtonSettings = null;
            _mainButton.Visibility = Visibility.Collapsed;
            _secondaryButton.Visibility = Visibility.Collapsed;
            ArrangeButtons();
            AttachWindowVisibility();
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigated_to.back_requested.before");
            BootStrapper.BackRequested += BootBackRequested;
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigated_to.back_requested.after");
            if (_constrainedMiniApp) OpenAfterNavigationSettles(uri);
            else OpenMiniAppRenderer(uri);
        }

        private async void OpenAfterNavigationSettles(Uri uri)
        {
            // Let the previous chat leave the visual tree before collecting.
            // Navigation can be cancelled while the low-priority work is queued.
            try { await Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => { }); }
            catch (Exception) { }
            if (!ReferenceEquals(_origin, uri)) return;
            try
            {
                ReclaimMemoryBeforeEngine();
                OpenMiniAppRenderer(uri);
            }
            catch (Exception error)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.deferred_open.failed type=" + error.GetType().Name);
                ShowErrorPanel();
            }
        }

        private void ShowErrorPanel()
        {
            var dark = SettingsService.Current.Appearance.GetActualTheme() == ElementTheme.Dark;
            _errorPanel.RequestedTheme = dark ? ElementTheme.Dark : ElementTheme.Light;
            _errorPanel.Background = new SolidColorBrush(dark ? Windows.UI.Colors.Black : Windows.UI.Colors.White);
            _errorText.Foreground = new SolidColorBrush(dark ? Windows.UI.Colors.White : Windows.UI.Colors.Black);
            _errorPanel.Visibility = Visibility.Visible;
        }

#if VENETIUM_MINIAPP
        private async void SampleManagedMiniAppMemory(Uri origin)
        {
            // Release evictable UI cache references while the page is active.
            // Keep the sampler alive until navigation closes this Mini App.
            try
            {
                StopManagedMemorySamples();
                var cancellation = new System.Threading.CancellationTokenSource();
                _memorySampleCancellation = cancellation;
                var token = cancellation.Token;
                var generation = _navigationGeneration;
                var elapsed = System.Diagnostics.Stopwatch.StartNew();
                long lastTrim = -15000;
                long lastLog = -10000;
                while (true)
                {
                    await System.Threading.Tasks.Task.Delay(1000, token);
                    if (token.IsCancellationRequested) return;
                    if (generation != _navigationGeneration || !ReferenceEquals(origin, _origin) || _nativeView == null) return;
                    var limit = Windows.System.MemoryManager.AppMemoryUsageLimit;
                    var usage = Windows.System.MemoryManager.AppMemoryUsage;
                    var now = elapsed.ElapsedMilliseconds;
                    if (limit > 0 && limit <= 512UL * 1024 * 1024 &&
                        usage >= limit * 7 / 10 && now - lastTrim >= 15000)
                    {
                        lastTrim = now;
                        var managed = GC.GetTotalMemory(false);
                        PlaceholderHelper.ClearAvatarCache();
                        Amugram.Controls.CustomEmojiInlineHelper.ClearCache();
                        if (usage >= limit * 4 / 5 && managed >= 32L * 1024 * 1024)
                            GC.Collect();
                        Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.cache.trim before=" + usage +
                            " after=" + Windows.System.MemoryManager.AppMemoryUsage + " limit=" + limit +
                            " managed=" + managed);
                    }
                    if (now - lastLog >= 10000)
                    {
                        lastLog = now;
                        Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.managed_heap bytes=" +
                            GC.GetTotalMemory(false) + " usage=" + usage + " limit=" + limit);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception) { /* Diagnostics must not interrupt navigation. */ }
        }

        private void StopManagedMemorySamples()
        {
            var cancellation = _memorySampleCancellation;
            _memorySampleCancellation = null;
            if (cancellation == null) return;
            cancellation.Cancel();
            cancellation.Dispose();
        }
#endif

        private void OpenMiniAppRenderer(Uri uri)
        {
#if VENETIUM_MINIAPP
            var nativeStage = "create";
            try
            {
                _nativeReceivedEvent = false;
                _nativeView = new Amugram.Venetium.MiniAppView();
                nativeStage = "attach";
                if (_nativeView.Root == null) throw new InvalidOperationException("Native view unavailable");
                _nativePointerHandler = new PointerEventHandler((sender, args) => RegisterMiniAppInteraction());
                _nativeView.Root.AddHandler(UIElement.PointerPressedEvent, _nativePointerHandler, true);
                _nativeView.WebEvent += NativeWebEvent;
                _nativeView.StartupFailed += NativeStartupFailed;
                if (_nativeView.Root is FrameworkElement nativeRoot) nativeRoot.Loaded += NativeRootLoaded;
                Grid.SetRow((FrameworkElement)_nativeView.Root, 1);
                _layout.Children.Add(_nativeView.Root);
                nativeStage = "navigate";
                _nativeView.Navigate(uri.AbsoluteUri, uri.Scheme + "://" + uri.Authority);
                if (_constrainedMiniApp) SampleManagedMiniAppMemory(uri);
                nativeStage = "viewport";
                SendViewport(true);
                return;
            }
            catch (Exception ex)
            {
                ResetCloseConfirmation();
                var nativeDetail = ex.Message != null && ex.Message.StartsWith("Venetium stage ", StringComparison.Ordinal)
                    ? " " + ex.Message : string.Empty;
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.native.failed stage=" + nativeStage +
                    " hresult=0x" + ex.HResult.ToString("X8") + nativeDetail);
                if (_nativeView != null)
                {
                    DetachNativePointerHandler(_nativeView.Root);
                    if (_nativeView.Root is FrameworkElement root) root.Loaded -= NativeRootLoaded;
                    _nativeView.StartupFailed -= NativeStartupFailed;
                    _nativeView.WebEvent -= NativeWebEvent;
                    if (_nativeView.Root != null) _layout.Children.Remove(_nativeView.Root);
                    _nativeView.Close();
                    _nativeView = null;
                }
            }
#endif
            NavigateLegacy(uri);
        }

        private void NavigateLegacy(Uri uri)
        {
            try { EnsureLegacyWebView(); }
            catch (Exception exception)
            {
                ReleaseLegacyWebView();
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.legacy_webview.create.failed type=" + exception.GetType().Name);
                ShowErrorPanel();
                return;
            }
            _web.Visibility = Visibility.Visible;
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigated_to.allowed_notify_uris.before");
            try
            {
                _web.AllowedScriptNotifyUris = new[] { uri };
            }
            catch (NotImplementedException)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigated_to.allowed_notify_uris.unsupported");
            }
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigated_to.allowed_notify_uris.after");
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigated_to.navigate.before");
            _web.Navigate(uri);
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigated_to.navigate.after");
        }

        private void NavigationCompleted(WebView sender, WebViewNavigationCompletedEventArgs e)
        {
            if (!ReferenceEquals(sender, _web)) return;
            if (!e.IsSuccess)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigation_completed.failed status=" + e.WebErrorStatus.ToString());
                _web.Visibility = Visibility.Collapsed;
                ShowErrorPanel();
                return;
            }
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigation_completed.success");
            _nativeMemoryPressureFailure = false;
            _errorPanel.Visibility = Visibility.Collapsed;
            _web.Visibility = Visibility.Visible;
            if (e.Uri == null || _origin == null || e.Uri.Authority != _origin.Authority) return;
            SendTheme();
            SendViewport();
            var ignored = Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => SendViewport(true));
            TraceDocumentState();
            ScheduleEmptyDocumentCheck(e.Uri);
        }

        private async void ScheduleEmptyDocumentCheck(Uri completedUri)
        {
            var generation = _navigationGeneration;
            var expectedOrigin = _origin;
            if (completedUri == null || expectedOrigin == null ||
                !IsSameHttpsOrigin(completedUri, expectedOrigin))
                return;

            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.document.empty_check.scheduled delay_ms=9000");
            try
            {
                await System.Threading.Tasks.Task.Delay(9000);
                if (!IsCurrentCompletedNavigation(generation, expectedOrigin, completedUri))
                    return;

                var state = await ReadVisualDocumentStateAsync();
                if (!IsCurrentCompletedNavigation(generation, expectedOrigin, completedUri))
                    return;
                if (!IsVisualEmptyDocumentState(state))
                {
                    TraceVisualDocumentCheckResult(state, "non_empty");
                    return;
                }

                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.document.empty_check.visual_empty_sample=1");
                await System.Threading.Tasks.Task.Delay(2000);
                if (!IsCurrentCompletedNavigation(generation, expectedOrigin, completedUri))
                    return;

                var confirmState = await ReadVisualDocumentStateAsync();
                if (!IsCurrentCompletedNavigation(generation, expectedOrigin, completedUri))
                    return;
                if (!IsVisualEmptyDocumentState(confirmState) ||
                    !string.Equals(state, confirmState, StringComparison.Ordinal))
                {
                    TraceVisualDocumentCheckResult(confirmState, "changed_or_non_empty");
                    return;
                }

                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.document.empty_check.result=visual_empty_confirmed");
                // A page may render after a delayed network response. Keep it
                // alive so its scripts can finish and the user can retry.
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.document.empty_after_delay");
            }
            catch (Exception exception)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.document.empty_check.failed type=" + exception.GetType().Name);
            }
        }

        private async System.Threading.Tasks.Task<string> ReadVisualDocumentStateAsync()
        {
            if (_web == null) return string.Empty;
            return await _web.InvokeScriptAsync("eval", new[]
            {
                "(function(){var d=document,b=d&&d.body,r=b&&b.children.length?b.children[0]:null,s=r&&window.getComputedStyle?window.getComputedStyle(r):null;return (d?d.readyState:'none')+'|'+(s?s.display:'none')+'|'+(s?s.visibility:'none')+'|'+(r?r.offsetWidth:0)+'|'+(r?r.offsetHeight:0)+'|'+(r?r.children.length:0)+'|'+(b?b.clientHeight:0)+'|'+(b?(b.innerText||'').length:0)+'|'+(b?b.getElementsByTagName('canvas').length:0)+'|'+(b?b.getElementsByTagName('img').length:0);})()"
            });
        }

        private bool IsCurrentCompletedNavigation(int generation, Uri expectedOrigin, Uri completedUri)
        {
            if (_web == null) return false;
            var current = _web.Source;
            if (generation != _navigationGeneration)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.document.empty_check.stale reason=generation");
                return false;
            }
            if (!ReferenceEquals(expectedOrigin, _origin))
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.document.empty_check.stale reason=origin");
                return false;
            }
            if (!IsSameHttpsOrigin(current, completedUri))
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.document.empty_check.stale reason=current_uri");
                return false;
            }
            return true;
        }

        private static bool IsSameHttpsOrigin(Uri first, Uri second)
        {
            return first != null && second != null &&
                string.Equals(first.Scheme, "https", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(second.Scheme, "https", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(first.Authority, second.Authority, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsVisualEmptyDocumentState(string state)
        {
            if (string.IsNullOrEmpty(state)) return false;
            var fields = state.Split('|');
            // A hidden empty root can leave only placeholder text when the
            // system renderer cannot execute the page's scripts.
            if (fields.Length == 10 && fields[0] == "complete" &&
                fields[1] == "none" && fields[2] == "visible" &&
                fields[3] == "0" && fields[4] == "0" && fields[5] == "0" &&
                fields[6] == "0" && int.TryParse(fields[7], out var text) &&
                text >= 0 && text <= 8 && fields[8] == "0" && fields[9] == "0")
                return true;
            return fields.Length == 10 && fields[0] == "complete" &&
                fields[1] != "none" && fields[2] == "visible" &&
                int.TryParse(fields[3], out var rootWidth) && rootWidth > 0 && rootWidth <= 10000 &&
                int.TryParse(fields[4], out var rootHeight) && rootHeight >= 0 && rootHeight <= 1 &&
                int.TryParse(fields[5], out var rootChildren) && rootChildren == 0 &&
                int.TryParse(fields[6], out var bodyHeight) && bodyHeight >= 0 && bodyHeight <= 1 &&
                int.TryParse(fields[7], out var textLength) && textLength == 0 &&
                int.TryParse(fields[8], out var canvasCount) && canvasCount == 0 &&
                int.TryParse(fields[9], out var imageCount) && imageCount == 0;
        }

        private static void TraceVisualDocumentCheckResult(string state, string result)
        {
            if (string.IsNullOrEmpty(state)) return;
            var fields = state.Split('|');
            if (fields.Length != 10 ||
                (fields[0] != "loading" && fields[0] != "interactive" && fields[0] != "complete") ||
                !IsSafeDiagnosticToken(fields[1]) || fields[1].Length > 12 ||
                (fields[2] != "visible" && fields[2] != "hidden" && fields[2] != "collapse") ||
                !int.TryParse(fields[3], out var rootWidth) || rootWidth < 0 || rootWidth > 10000 ||
                !int.TryParse(fields[4], out var rootHeight) || rootHeight < 0 || rootHeight > 10000 ||
                !int.TryParse(fields[5], out var rootChildren) || rootChildren < 0 || rootChildren > 10000 ||
                !int.TryParse(fields[6], out var bodyHeight) || bodyHeight < 0 || bodyHeight > 10000 ||
                !int.TryParse(fields[7], out var textLength) || textLength < 0 || textLength > 10000000 ||
                !int.TryParse(fields[8], out var canvasCount) || canvasCount < 0 || canvasCount > 10000 ||
                !int.TryParse(fields[9], out var imageCount) || imageCount < 0 || imageCount > 10000 ||
                (result != "non_empty" && result != "changed_or_non_empty"))
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.document.empty_check.result=invalid");
                return;
            }

            Amugram.Common.StartupDiagnostics.TraceImmediate(
                "miniapp.document.empty_check.result=" + result + " ready=" + fields[0] +
                " root_display=" + fields[1] + " root_visibility=" + fields[2] +
                " root_size=" + rootWidth + "x" + rootHeight + " root_children=" + rootChildren +
                " body_height=" + bodyHeight + " text_chars=" + textLength +
                " canvas=" + canvasCount + " images=" + imageCount);
        }

        private void WebContentLoading(WebView sender, WebViewContentLoadingEventArgs e)
        {
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.content_loading");
            if (e.Uri == null || _origin == null || !IsSameHttpsOrigin(e.Uri, _origin)) return;
            InstallMiniAppErrorCounters(sender, _navigationGeneration, _origin, e.Uri);
        }

        private async void InstallMiniAppErrorCounters(WebView sender, int generation, Uri expectedOrigin, Uri eventUri)
        {
            if (!IsCurrentDiagnosticNavigation(sender, generation, expectedOrigin, eventUri, "install")) return;
            try
            {
                var result = await sender.InvokeScriptAsync("eval", new[]
                {
                    "(function(){try{var k='__amugramMiniAppDiag',d=window[k];if(!d){d={errors:0,rejections:0,syntax:0,reference:0,type:0,resource:0,security:0,other:0,installed:false};window[k]=d;window.addEventListener('error',function(e){if(d.errors>=9999)return;d.errors++;var n=e&&e.error&&e.error.name,t=e&&e.target,c='other';if(t&&t!==window&&t.tagName)c='resource';else if(n==='SyntaxError')c='syntax';else if(n==='ReferenceError')c='reference';else if(n==='TypeError')c='type';else if(n==='SecurityError'||n==='NotAllowedError')c='security';d[c]++;},true);window.addEventListener('unhandledrejection',function(){if(d.rejections<9999)d.rejections++;});d.installed=true;}return d.installed?'1':'0';}catch(x){return '0';}})()"
                });
                if (!IsCurrentDiagnosticNavigation(sender, generation, expectedOrigin, eventUri, "install")) return;
                Amugram.Common.StartupDiagnostics.TraceImmediate(result == "1"
                    ? "miniapp.js_errors.install=ok"
                    : "miniapp.js_errors.install=unavailable");
            }
            catch (Exception exception)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.js_errors.install.failed type=" + exception.GetType().Name);
            }
        }

        private void LongRunningScriptDetected(WebView sender, WebViewLongRunningScriptDetectedEventArgs e)
        {
            if (_longScriptReported) return;
            _longScriptReported = true;
            var elapsed = e.ExecutionTime.TotalMilliseconds;
            var elapsedMilliseconds = double.IsNaN(elapsed) || elapsed < 0 ? 0 : (int)Math.Min(600000, elapsed);
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.long_running_script elapsed_ms=" + elapsedMilliseconds);
        }

        private void DocumentContentLoaded(WebView sender, WebViewDOMContentLoadedEventArgs e)
        {
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.dom_content_loaded");
            TraceDocumentState();
            if (e.Uri != null && _origin != null && IsSameHttpsOrigin(e.Uri, _origin))
                SampleMiniAppErrorCounters(sender, _navigationGeneration, _origin, e.Uri);
        }

        private async void SampleMiniAppErrorCounters(WebView sender, int generation, Uri expectedOrigin, Uri eventUri)
        {
            if (!IsCurrentDiagnosticNavigation(sender, generation, expectedOrigin, eventUri, "sample")) return;
            try
            {
                await System.Threading.Tasks.Task.Delay(1200);
                if (!IsCurrentDiagnosticNavigation(sender, generation, expectedOrigin, eventUri, "sample")) return;
                var result = await sender.InvokeScriptAsync("eval", new[]
                {
                    "(function(){var d=window.__amugramMiniAppDiag;return d&&d.installed?[d.errors,d.rejections,d.syntax,d.reference,d.type,d.resource,d.security,d.other].join('|'):'-1';})()"
                });
                if (!IsCurrentDiagnosticNavigation(sender, generation, expectedOrigin, eventUri, "sample")) return;
                var fields = (result ?? string.Empty).Split('|');
                if (fields.Length != 8 || !int.TryParse(fields[0], out var errors) ||
                    !int.TryParse(fields[1], out var rejections) || errors < 0 || errors > 9999 ||
                    rejections < 0 || rejections > 9999)
                {
                    Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.js_errors.sample=unavailable");
                    return;
                }
                var categories = new int[6];
                for (int i = 0; i < categories.Length; i++)
                {
                    if (!int.TryParse(fields[i + 2], out categories[i]) || categories[i] < 0 || categories[i] > 9999)
                    {
                        Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.js_errors.sample=unavailable");
                        return;
                    }
                }
                Amugram.Common.StartupDiagnostics.TraceImmediate(
                    "miniapp.js_errors.sample errors=" + errors + " rejections=" + rejections +
                    " syntax=" + categories[0] + " reference=" + categories[1] + " type=" + categories[2] +
                    " resource=" + categories[3] + " security=" + categories[4] + " other=" + categories[5]);
            }
            catch (Exception exception)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.js_errors.sample.failed type=" + exception.GetType().Name);
            }
        }

        private bool IsCurrentDiagnosticNavigation(WebView sender, int generation, Uri expectedOrigin, Uri eventUri, string stage)
        {
            string reason = null;
            if (generation != _navigationGeneration) reason = "generation";
            else if (!ReferenceEquals(expectedOrigin, _origin)) reason = "origin";
            else if (!IsSameHttpsOrigin(sender?.Source, eventUri)) reason = "current_uri";
            if (reason == null) return true;
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.js_errors." + stage + ".stale reason=" + reason);
            return false;
        }

        private async void TraceDocumentState()
        {
            if (_web == null) return;
            try
            {
                var state = await _web.InvokeScriptAsync("eval", new[] { "(function(){var d=document,b=d&&d.body,r=b&&b.children.length?b.children[0]:null,s=b&&window.getComputedStyle?window.getComputedStyle(b):null,rs=r&&window.getComputedStyle?window.getComputedStyle(r):null,w=window.Telegram&&window.Telegram.WebApp,p=window.performance,sc=d?d.getElementsByTagName('script'):null,mc=0,ms=window.HTMLScriptElement,mt=d&&d.createElement?d.createElement('script'):null,mf=mt&&'noModule'in mt?'yes':'no',msp='na';if(sc)for(var i=0;i<sc.length;i++)if(sc[i].type==='module')mc++;if(ms&&typeof ms.supports==='function')try{msp=ms.supports('module')?'yes':'no';}catch(x){}return (d?d.readyState:'none')+'|'+(d&&d.documentElement?d.documentElement.clientWidth:0)+'|'+(d&&d.documentElement?d.documentElement.clientHeight:0)+'|'+(window.innerHeight||0)+'|'+(w&&typeof w.viewportHeight==='number'?w.viewportHeight:0)+'|'+(b?b.children.length:0)+'|'+(b?(b.innerText||'').length:0)+'|'+(s?s.visibility:'none')+'|'+(s?s.display:'none')+'|'+(b?b.getElementsByTagName('canvas').length:0)+'|'+(b?b.getElementsByTagName('img').length:0)+'|'+(r?r.tagName:'none')+'|'+(rs?rs.display:'none')+'|'+(rs?rs.visibility:'none')+'|'+(r?r.offsetWidth:0)+'|'+(r?r.offsetHeight:0)+'|'+(r?r.children.length:0)+'|'+(b?b.clientHeight:0)+'|'+(b?b.scrollHeight:0)+'|'+(r?r.clientHeight:0)+'|'+(sc?sc.length:0)+'|'+mc+'|'+(d&&d.styleSheets?d.styleSheets.length:0)+'|'+(p&&p.getEntriesByType?p.getEntriesByType('resource').length:0)+'|'+mf+'|'+msp;})()" });
                var fields = (state ?? string.Empty).Split('|');
                int width;
                int height;
                int windowHeight;
                int telegramViewportHeight;
                int childCount;
                int textLength;
                int canvasCount;
                int imageCount;
                int rootWidth;
                int rootHeight;
                int rootChildren;
                int bodyHeight;
                int bodyScrollHeight;
                int rootClientHeight;
                int scriptCount;
                int styleSheetCount;
                int resourceCount;
                int moduleScriptCount;
                if (fields.Length != 26)
                {
                    Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.document.state.invalid field_count=" + fields.Length);
                    return;
                }
                var invalidChecks = 0;
                if (fields[0] != "loading" && fields[0] != "interactive" && fields[0] != "complete") invalidChecks |= 1;
                if (!int.TryParse(fields[1], out width) || width < 0 || width > 10000) invalidChecks |= 2;
                if (!int.TryParse(fields[2], out height) || height < 0 || height > 10000) invalidChecks |= 4;
                if (!int.TryParse(fields[3], out windowHeight) || windowHeight < 0 || windowHeight > 10000) invalidChecks |= 8;
                if (!int.TryParse(fields[4], out telegramViewportHeight) || telegramViewportHeight < 0 || telegramViewportHeight > 10000) invalidChecks |= 16;
                if (!int.TryParse(fields[5], out childCount) || childCount < 0 || childCount > 10000) invalidChecks |= 32;
                if (!int.TryParse(fields[6], out textLength) || textLength < 0 || textLength > 10000000) invalidChecks |= 64;
                if (fields[7] != "visible" && fields[7] != "hidden" && fields[7] != "collapse") invalidChecks |= 128;
                if (!IsSafeDiagnosticToken(fields[8])) invalidChecks |= 256;
                if (!int.TryParse(fields[9], out canvasCount) || canvasCount < 0 || canvasCount > 10000) invalidChecks |= 512;
                if (!int.TryParse(fields[10], out imageCount) || imageCount < 0 || imageCount > 10000) invalidChecks |= 1024;
                if (!IsSafeDiagnosticToken(fields[11]) || fields[11].Length > 12) invalidChecks |= 2048;
                if (!IsSafeDiagnosticToken(fields[12])) invalidChecks |= 4096;
                if (fields[13] != "visible" && fields[13] != "hidden" && fields[13] != "collapse") invalidChecks |= 8192;
                if (!int.TryParse(fields[14], out rootWidth) || rootWidth < 0 || rootWidth > 10000) invalidChecks |= 16384;
                if (!int.TryParse(fields[15], out rootHeight) || rootHeight < 0 || rootHeight > 10000) invalidChecks |= 32768;
                if (!int.TryParse(fields[16], out rootChildren) || rootChildren < 0 || rootChildren > 10000) invalidChecks |= 65536;
                if (!int.TryParse(fields[17], out bodyHeight) || bodyHeight < 0 || bodyHeight > 10000) invalidChecks |= 131072;
                if (!int.TryParse(fields[18], out bodyScrollHeight) || bodyScrollHeight < 0 || bodyScrollHeight > 10000) invalidChecks |= 262144;
                if (!int.TryParse(fields[19], out rootClientHeight) || rootClientHeight < 0 || rootClientHeight > 10000) invalidChecks |= 524288;
                if (!int.TryParse(fields[20], out scriptCount) || scriptCount < 0 || scriptCount > 10000) invalidChecks |= 1048576;
                if (!int.TryParse(fields[21], out moduleScriptCount) || moduleScriptCount < 0 || moduleScriptCount > 10000) invalidChecks |= 2097152;
                if (!int.TryParse(fields[22], out styleSheetCount) || styleSheetCount < 0 || styleSheetCount > 10000) invalidChecks |= 4194304;
                if (!int.TryParse(fields[23], out resourceCount) || resourceCount < 0 || resourceCount > 100000) invalidChecks |= 8388608;
                if (fields[24] != "yes" && fields[24] != "no") invalidChecks |= 16777216;
                if (fields[25] != "yes" && fields[25] != "no" && fields[25] != "na") invalidChecks |= 33554432;
                if (invalidChecks != 0)
                {
                    var summary = "miniapp.document.state.invalid checks=" + invalidChecks;
                    summary += SafeDiagnosticCount(fields, 5, 10000, "body_children");
                    summary += SafeDiagnosticCount(fields, 20, 10000, "scripts");
                    summary += SafeDiagnosticCount(fields, 21, 10000, "module_scripts");
                    summary += SafeDiagnosticCount(fields, 22, 10000, "styles");
                    summary += SafeDiagnosticCount(fields, 23, 100000, "resources");
                    if (fields[11] == "none") summary += " root_present=false";
                    Amugram.Common.StartupDiagnostics.TraceImmediate(summary);
                    return;
                }
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.document.state ready=" + fields[0] + " viewport=" + width + "x" + height + " window_height=" + windowHeight + " telegram_viewport=" + telegramViewportHeight + " children=" + childCount + " text_chars=" + textLength + " visibility=" + fields[7] + " display=" + fields[8] + " canvas=" + canvasCount + " images=" + imageCount + " root=" + fields[11] + " root_display=" + fields[12] + " root_visibility=" + fields[13] + " root_size=" + rootWidth + "x" + rootHeight + " root_children=" + rootChildren + " body_height=" + bodyHeight + " body_scroll=" + bodyScrollHeight + " root_client_height=" + rootClientHeight + " scripts=" + scriptCount + " module_scripts=" + moduleScriptCount + " styles=" + styleSheetCount + " resources=" + resourceCount + " module_no_module=" + fields[24] + " module_support_api=" + fields[25]);
                if (moduleScriptCount > 0 && fields[24] == "no" && !_inlineModuleProbeStarted)
                {
                    _inlineModuleProbeStarted = true;
                    ProbeInlineModuleExecution();
                }
            }
            catch (Exception exception)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.document.state.failed type=" + exception.GetType().Name);
            }
        }

        private async void ProbeInlineModuleExecution()
        {
            var host = Content as Grid;
            if (host == null)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.module_probe=unavailable");
                return;
            }
            var probe = new WebView { Width = 1, Height = 1, Opacity = 0, IsHitTestVisible = false };
            Grid.SetRow(probe, 1);
            var loaded = new System.Threading.Tasks.TaskCompletionSource<bool>();
            Windows.Foundation.TypedEventHandler<WebView, WebViewNavigationCompletedEventArgs> handler = (sender, args) => loaded.TrySetResult(args.IsSuccess);
            probe.NavigationCompleted += handler;
            host.Children.Add(probe);
            try
            {
                probe.NavigateToString("<!doctype html><html><head></head><body></body></html>");
                var completed = await System.Threading.Tasks.Task.WhenAny(loaded.Task, System.Threading.Tasks.Task.Delay(5000));
                if (completed != loaded.Task || !loaded.Task.Result)
                {
                    Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.module_probe=unavailable");
                    return;
                }
                var feature = await probe.InvokeScriptAsync("eval", new[] { "(function(){var s=document.createElement('script');return 'feature='+('noModule' in s?'yes':'no');})()" });
                await probe.InvokeScriptAsync("eval", new[] { "(function(){var s=document.createElement('script');s.type='module';s.text='window.__amugramInlineModuleProbe=\"ran\"';document.head.appendChild(s);return 'started';})()" });
                await System.Threading.Tasks.Task.Delay(300);
                var result = await probe.InvokeScriptAsync("eval", new[] { "(window.__amugramInlineModuleProbe==='ran'?'marker=ran':'marker=not_run')" });
                if ((feature == "feature=yes" || feature == "feature=no") &&
                    (result == "marker=ran" || result == "marker=not_run"))
                    Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.module_probe " + feature + " " + result);
                else
                    Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.module_probe=unavailable");
            }
            catch (Exception exception)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.module_probe.failed type=" + exception.GetType().Name);
            }
            finally
            {
                probe.NavigationCompleted -= handler;
                host.Children.Remove(probe);
            }
        }

        private static bool IsSafeDiagnosticToken(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 24) return false;
            foreach (var character in value)
                if (!((character >= 'a' && character <= 'z') || (character >= 'A' && character <= 'Z') || character == '-')) return false;
            return true;
        }

        private static string SafeDiagnosticCount(string[] fields, int index, int maximum, string name)
        {
            if (fields == null || index < 0 || index >= fields.Length ||
                !int.TryParse(fields[index], out var value) || value < 0 || value > maximum) return string.Empty;
            return " " + name + "=" + value;
        }

        // Reload only on an explicit user action. A page may be working even
        // when it has not sent a bridge event, so never reload on a timer.
        private void RetryCurrentMiniApp()
        {
            var uri = _origin;
            if (uri == null || uri.Scheme != "https") return;
#if VENETIUM_MINIAPP
            if (_nativeView != null)
            {
                ResetCloseConfirmation();
                ++_navigationGeneration;
                CancelMiniAppPendingActions();
                _nativeReceivedEvent = false;
                _nativeView.Navigate(uri.AbsoluteUri, uri.Scheme + "://" + uri.Authority);
                if (_constrainedMiniApp) SampleManagedMiniAppMemory(uri);
                SendViewport(true);
                return;
            }
#endif
            RetryNavigation();
        }

        private void RetryNavigation()
        {
            if (_origin == null) return;
            ResetCloseConfirmation();
            _errorPanel.Visibility = Visibility.Collapsed;
            _errorText.Text = Strings.Resources.MiniAppLoadFailed;
            if (_nativeMemoryPressureFailure)
            {
                _nativeMemoryPressureFailure = false;
                ReclaimMemoryBeforeEngine();
                OpenMiniAppRenderer(_origin);
                return;
            }
            if (_web == null) { NavigateLegacy(_origin); return; }
            _web.Visibility = Visibility.Visible;
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigation.retry");
            _web.Navigate(_origin);
        }
        private void ScriptNotify(object sender, NotifyEventArgs e)
        {
            if (_origin == null || !Uri.TryCreate(e.CallingUri?.ToString(), UriKind.Absolute, out var caller) ||
                caller.Scheme != "https" || !string.Equals(caller.Authority, _origin.Authority, StringComparison.OrdinalIgnoreCase)) return;
            HandleBridgeEvent(e.Value);
        }

#if VENETIUM_MINIAPP
        private void NativeStartupFailed()
        {
            if (_nativeView == null || _origin == null) return;
            StopManagedMemorySamples();
            TraceBridge("lifecycle", null, "native_failed");
            ResetCloseConfirmation();
            var view = _nativeView;
            var memoryPressure = view.MemoryPressureFailure;
            _nativeView = null;
            // Invalidate permission replies before dismissing the failed document.
            ++_navigationGeneration;
            CancelMiniAppPendingActions();
            DetachNativePointerHandler(view.Root);
            view.StartupFailed -= NativeStartupFailed;
            view.WebEvent -= NativeWebEvent;
            if (view.Root is FrameworkElement root) root.Loaded -= NativeRootLoaded;
            if (view.Root != null) _layout.Children.Remove(view.Root);
            TraceBridge("lifecycle", null, "native_root_removed");
            try { view.Close(); }
            catch (Exception error)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.native.close.failed type=" + error.GetType().Name);
            }
            if (memoryPressure)
            {
                _nativeMemoryPressureFailure = true;
                _errorText.Text = Strings.Resources.MiniAppMemoryLimit;
                ShowErrorPanel();
                TraceBridge("lifecycle", null, "guard_shown");
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.native.memory_limit");
                // Starting another browser while the native engine retains its quota can terminate the app.
                return;
            }
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.native.startup_failed");
            NavigateLegacy(_origin);
        }

        private void NativeRootLoaded(object sender, RoutedEventArgs e)
        {
            if (_nativeView != null && ReferenceEquals(sender, _nativeView.Root)) SendViewport(true);
        }

        private void DetachNativePointerHandler(UIElement root)
        {
            if (root != null && _nativePointerHandler != null)
                root.RemoveHandler(UIElement.PointerPressedEvent, _nativePointerHandler);
            _nativePointerHandler = null;
        }

        private async void RequestLocalNetworkPermissionAsync(string origin, int id, int kind)
        {
#if VENETIUM_MINIAPP
            var view = _nativeView;
            var pageOrigin = _origin;
            var generation = _navigationGeneration;
            bool Current() => view != null && ReferenceEquals(view, _nativeView) &&
                ReferenceEquals(pageOrigin, _origin) && generation == _navigationGeneration;
            bool granted = false;
            bool ownsPrompt = false;
            try
            {
                if (!Current() || (kind != 5 && kind != 6) || _permissionPromptActive ||
                    _popupActive || _linkPromptActive || pageOrigin == null ||
                    !Uri.TryCreate(origin, UriKind.Absolute, out var caller) || caller.Scheme != "https" ||
                    !string.Equals(caller.Authority, pageOrigin.Authority, StringComparison.OrdinalIgnoreCase)) return;
                _permissionPromptActive = true;
                ownsPrompt = true;
                bool ru = Services.LocaleService.Current.Language?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true;
                _localNetworkPrompt = new ContentDialog
                {
                    Title = ru ? "Доступ к локальной сети?" : "Allow local network access?",
                    Content = (caller.Scheme + "://" + caller.Authority + "\n\n") + (kind == 6
                        ? (ru ? "Мини-приложение запрашивает доступ к службам на этом устройстве." : "This Mini App requests access to services on this device.")
                        : (ru ? "Мини-приложение запрашивает доступ к устройствам в локальной сети." : "This Mini App requests access to devices on your local network.")),
                    PrimaryButtonText = ru ? "Разрешить" : "Allow",
                    CloseButtonText = Strings.Resources.Cancel
                };
                var dialog = _localNetworkPrompt;
                var result = dialog.ShowAsync().AsTask();
                if (await System.Threading.Tasks.Task.WhenAny(result, System.Threading.Tasks.Task.Delay(50000)) != result)
                {
                    Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.permission.timeout");
                    dialog.Hide();
                }
                var choice = await result;
                granted = choice == ContentDialogResult.Primary && Current();
                Amugram.Common.StartupDiagnostics.TraceImmediate(granted
                    ? "miniapp.permission.allowed" : "miniapp.permission.declined_or_closed");
            }
            catch (Exception error)
            {
                granted = false;
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.permission.error type=" + error.GetType().Name);
            }
            finally
            {
                if (ownsPrompt) { _localNetworkPrompt = null; _permissionPromptActive = false; }
                if (view != null && ReferenceEquals(view, _nativeView))
                {
                    try { view.PermissionReply(id, granted && Current()); } catch (Exception) { }
                }
            }
#endif
        }

        private void NativeWebEvent(string origin, string type, string json)
        {
            if (type == "__native_permission")
            {
                var parts = (json ?? string.Empty).Split(':');
                if (parts.Length == 2 && int.TryParse(parts[0], out var id) &&
                    int.TryParse(parts[1], out var kind))
                    RequestLocalNetworkPermissionAsync(origin, id, kind);
                return;
            }
            if (_origin == null || string.IsNullOrEmpty(type) || type.Length > 96 ||
                (json != null && json.Length > 65536) || !Uri.TryCreate(origin, UriKind.Absolute, out var caller) ||
                caller.Scheme != "https" || !string.Equals(caller.Authority, _origin.Authority, StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                if (!_nativeReceivedEvent) { _nativeReceivedEvent = true; SendTheme(); SendViewport(true); }
                var envelope = new JsonObject();
                envelope.SetNamedValue("eventType", JsonValue.CreateStringValue(type));
                envelope.SetNamedValue("eventData", JsonValue.CreateStringValue(json ?? "null"));
                HandleBridgeEvent(envelope.Stringify());
            }
            catch (Exception error)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.native.event.failed type=" + error.GetType().Name);
            }
        }
#endif
        private async void HandleBridgeEvent(string message)
        {
            // Both native callbacks and WebView notifications are event boundaries.
            // Observe all asynchronous failures before they reach XAML's dispatcher.
            try { await HandleBridgeEventAsync(message); }
            catch (Exception error)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.bridge.failed type=" + error.GetType().Name);
            }
        }

        private async System.Threading.Tasks.Task HandleBridgeEventAsync(string message)
        {
            if (_origin == null) return;
            var origin = _origin;
            var bridgeGeneration = _navigationGeneration;
            if (string.IsNullOrEmpty(message) || message.Length > 65536) return;
            if (!JsonObject.TryParse(message, out var envelope) || !envelope.ContainsKey("eventType") ||
                envelope["eventType"].ValueType != JsonValueType.String) return;
            // Telegram's browser bridge can send eventData as an object, while
            // native transports may encode that same object as a JSON string.
            if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.Object)
                envelope.SetNamedValue("eventData", JsonValue.CreateStringValue(envelope["eventData"].Stringify()));
            var type = envelope.GetNamedString("eventType", string.Empty);
            if (string.IsNullOrEmpty(type) || type.Length > 96) return;
            foreach (var character in type)
                if (!(character == '_' || (character >= 'a' && character <= 'z') ||
                    (character >= 'A' && character <= 'Z') || (character >= '0' && character <= '9'))) return;
            TraceBridge("in", type, "received");
            // Correlate postEvent with quota changes without logging payloads.
            // Repeated frame notifications are already covered by TraceBridge.
#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (BridgeLogEvents.Contains(type) && _postEventMemoryTypes.Add(type))
            {
                try
                {
                    Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.bridge.post_event type=" + type +
                        " usage=" + Windows.System.MemoryManager.AppMemoryUsage +
                        " limit=" + Windows.System.MemoryManager.AppMemoryUsageLimit);
                }
                catch (Exception) { }
            }
#endif
            if (_biometry.TryHandle(type, SendEvent)) return;
            if (await HandleMiniAppEmojiStatusAsync(type, envelope)) return;
            if (bridgeGeneration != _navigationGeneration || !ReferenceEquals(origin, _origin)) return;
            // Immediate diagnostics write synchronously. Bound them per page so
            // frequently polling apps cannot keep the UI thread writing files.
#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (System.Threading.Interlocked.Increment(ref _bridgeTraceCount) <= 32)
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.bridge.event type=" + type);
#endif
            if (type == "web_app_device_storage_save_key" || type == "web_app_device_storage_get_key" ||
                type == "web_app_device_storage_clear")
            {
                await HandleDeviceStorageAsync(type, envelope);
                return;
            }
            if (type == "web_app_secure_storage_save_key" || type == "web_app_secure_storage_get_key" ||
                type == "web_app_secure_storage_clear" || type == "web_app_secure_storage_restore_key")
            {
                await HandleSecureStorageAsync(type, envelope);
                return;
            }
            if (type == "web_app_invoke_custom_method" || type == "web_app_setup_closing_behavior")
            {
                var ingress = type == "web_app_invoke_custom_method"
                    ? System.Threading.Interlocked.Increment(ref _customIngressTraceCount) : 0;
                if (ingress > 0 && ingress <= 8)
                    Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.custom_method.envelope_parse.before sequence=" + ingress);
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var data))
                {
                    if (ingress > 0 && ingress <= 8)
                        Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.custom_method.envelope_parse.after sequence=" + ingress);
                    if (type == "web_app_invoke_custom_method") await InvokeCustomMethodAsync(data);
                    else _needCloseConfirmation = data.ContainsKey("need_confirmation") &&
                        data["need_confirmation"].ValueType == JsonValueType.Boolean && data.GetNamedBoolean("need_confirmation");
                }
                return;
            }
            if (type == "web_app_open_popup")
            {
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var popup))
                    await ShowPopupAsync(popup);
                return;
            }
            if (type == "web_app_set_background_color")
            {
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var backgroundData) &&
                    TryGetMiniAppBackgroundColor(backgroundData, out var background, out _))
                {
                    _layout.Background = new SolidColorBrush(background);
                }
                return;
            }
            if (type == "web_app_set_header_color")
            {
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var headerData))
                {
                    if (!headerData.ContainsKey("color") && !headerData.ContainsKey("color_key"))
                        ApplyMiniAppHeaderColor(ToMiniAppColor(Amugram.Common.MiniAppTheme.Create().HeaderBackgroundColor));
                    else if ((!headerData.ContainsKey("color_key") ||
                        (headerData["color_key"].ValueType == JsonValueType.String &&
                         (headerData.GetNamedString("color_key") == "bg_color" || headerData.GetNamedString("color_key") == "secondary_bg_color"))) &&
                        !(headerData.ContainsKey("color") && headerData.ContainsKey("color_key")) &&
                        TryGetMiniAppBackgroundColor(headerData, out var header, out _))
                        ApplyMiniAppHeaderColor(header);
                }
                return;
            }
            if (type == "web_app_set_bottom_bar_color")
            {
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var bottomBarData) &&
                    TryGetMiniAppBackgroundColor(bottomBarData, out var bottomBar, out _))
                {
                    _buttonBar.Background = new SolidColorBrush(bottomBar);
                }
                return;
            }
            if (type == "web_app_read_text_from_clipboard")
            {
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var clipboardRequest) &&
                    clipboardRequest.ContainsKey("req_id") && clipboardRequest["req_id"].ValueType == JsonValueType.String)
                    await ReadClipboardAsync(clipboardRequest.GetNamedString("req_id"));
                return;
            }
            if (type == "web_app_share_to_story")
            {
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var story))
                    await OpenMiniAppStoryDraftAsync(story);
                return;
            }
            if (type == "web_app_send_prepared_message")
            {
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var preparedRequest) &&
                    preparedRequest.ContainsKey("id") && preparedRequest["id"].ValueType == JsonValueType.String)
                {
                    var id = preparedRequest.GetNamedString("id");
                    if (!string.IsNullOrWhiteSpace(id) && id.Length <= 256)
                        await SendPreparedMiniAppMessageAsync(id);
                }
                return;
            }
            if (type == "web_app_open_invoice")
            {
                if (_origin != null && envelope.ContainsKey("eventData") &&
                    envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var invoice) &&
                    invoice.ContainsKey("slug") && invoice["slug"].ValueType == JsonValueType.String)
                {
                    var slug = invoice.GetNamedString("slug");
                    if (!string.IsNullOrWhiteSpace(slug) && slug.Length <= 256)
                        await OpenMiniAppInvoiceAsync(slug);
                }
                return;
            }
            if (type == "web_app_request_file_download")
            {
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var downloadRequest))
                    await RequestFileDownloadAsync(downloadRequest);
                return;
            }
            if (type == "web_app_request_chat")
            {
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var requestedChat))
                    await RequestChatAsync(requestedChat);
                return;
            }
            if (type == "web_app_hide_keyboard")
            {
                try { InputPane.GetForCurrentView().TryHide(); }
                catch (Exception) { }
                return;
            }
            if (type == "web_app_toggle_orientation_lock")
            {
                var locked = false;
                if (envelope.ContainsKey("eventData"))
                {
                    if (envelope["eventData"].ValueType != JsonValueType.String ||
                        !JsonObject.TryParse(envelope.GetNamedString("eventData"), out var orientationData)) return;
                    if (orientationData.ContainsKey("locked"))
                    {
                        if (orientationData["locked"].ValueType != JsonValueType.Boolean) return;
                        locked = orientationData.GetNamedBoolean("locked");
                    }
                }
                _orientationLock.SetLocked(locked);
                return;
            }
            if (type == "web_app_trigger_haptic_feedback")
            {
                await TriggerHapticFeedbackAsync(envelope);
                return;
            }
            if (type == "web_app_start_accelerometer")
            {
                StartMiniAppAccelerometer(envelope);
                return;
            }
            if (type == "web_app_stop_accelerometer")
            {
                StopMiniAppAccelerometer(true);
                return;
            }
            if (type == "web_app_start_gyroscope")
            {
                StartMiniAppGyroscope(envelope);
                return;
            }
            if (type == "web_app_stop_gyroscope")
            {
                StopMiniAppGyroscope(true);
                return;
            }
            if (type == "web_app_start_device_orientation")
            {
                StartMiniAppOrientation(envelope);
                return;
            }
            if (type == "web_app_stop_device_orientation")
            {
                StopMiniAppOrientation(true);
                return;
            }
            if (type == "web_app_switch_inline_query")
            {
                await SwitchInlineQueryAsync(envelope);
                return;
            }
            if (type == "web_app_request_safe_area")
            {
                SendEvent("safe_area_changed", "{\"top\":0,\"right\":0,\"bottom\":0,\"left\":0}");
                return;
            }
            if (type == "web_app_request_content_safe_area")
            {
                SendEvent("content_safe_area_changed", "{\"top\":0,\"right\":0,\"bottom\":0,\"left\":0}");
                return;
            }
            if (type == "web_app_check_home_screen" || type == "web_app_add_to_home_screen")
            {
                await HandleMiniAppHomeScreenAsync(type == "web_app_add_to_home_screen");
                return;
            }
            if (type == "web_app_check_location")
            {
                SendEvent("location_checked", _location.Check());
                return;
            }
            if (type == "web_app_open_location_settings")
            {
                var age = DateTimeOffset.UtcNow - _lastMiniAppInteraction;
                if (_lastMiniAppInteraction != DateTimeOffset.MinValue && age >= TimeSpan.Zero && age <= TimeSpan.FromSeconds(10))
                {
                    var bot = _service?.GetUser(_botId);
                    await _location.OpenSettingsAsync(bot?.FirstName ?? "Mini App");
                }
                return;
            }
            if (type == "web_app_hide_keyboard")
            {
                try { InputPane.GetForCurrentView().TryHide(); } catch (Exception) { }
                return;
            }
            if (type == "web_app_request_location")
            {
                var generation = _navigationGeneration;
                var bot = _service?.GetUser(_botId);
                var result = await _location.RequestAsync(bot?.FirstName ?? "Mini App");
                if (generation == _navigationGeneration && _origin != null)
                    SendEvent("location_requested", result);
                return;
            }
            if (type == "web_app_close_scan_qr_popup")
            {
                CloseMiniAppQrScanner();
                return;
            }
            if (type == "web_app_open_scan_qr_popup")
            {
                if (_qrScanner != null) return;
                var generation = _navigationGeneration;
                string promptText = null;
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var scanOptions) &&
                    scanOptions.ContainsKey("text") && scanOptions["text"].ValueType == JsonValueType.String)
                {
                    var requestedText = scanOptions.GetNamedString("text", string.Empty);
                    if (requestedText.Length <= 64 && !string.IsNullOrWhiteSpace(requestedText)) promptText = requestedText;
                }
                var scanner = new MiniAppQrScanner(promptText, value =>
                {
                    if (generation != _navigationGeneration || _origin == null) return;
                    var data = new JsonObject();
                    data["data"] = JsonValue.CreateStringValue(value);
                    SendEvent("qr_text_received", data.Stringify());
                });
                _qrScanner = scanner;
                _qrClosedByApp = false;
                try
                {
                    await scanner.ShowAsync();
                }
                catch (Exception ex) { Amugram.Common.StartupDiagnostics.Failure(ex, "Mini App QR dialog"); }
                finally
                {
                    if (ReferenceEquals(_qrScanner, scanner))
                    {
                        _qrScanner = null;
                        if (!_qrClosedByApp && generation == _navigationGeneration && _origin != null)
                            SendEvent("scan_qr_popup_closed", "null");
                    }
                }
                return;
            }
            if (type == "web_app_request_phone")
            {
                await RequestPhoneAsync();
                return;
            }
            if (type == "web_app_request_write_access")
            {
                await RequestWriteAccessAsync();
                return;
            }
            if (type == "web_app_open_link")
            {
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var link))
                    await OpenLinkAsync(link);
                return;
            }
            if (type == "web_app_open_tg_link")
            {
                if (envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                    JsonObject.TryParse(envelope.GetNamedString("eventData"), out var telegramLink))
                    await OpenTelegramLinkAsync(telegramLink);
                return;
            }
            if (type == "web_app_ready" || type == "web_app_expand") { SendViewport(true); return; }
            if (type == "web_app_request_theme") { SendTheme(); return; }
            if (type == "web_app_request_viewport") { SendViewport(true); return; }
            if (type == "web_app_request_fullscreen") { EnterMiniAppFullscreen(); return; }
            if (type == "web_app_exit_fullscreen") { ExitMiniAppFullscreen(); return; }
            if (type == "web_app_setup_settings_button" && envelope.ContainsKey("eventData") &&
                envelope["eventData"].ValueType == JsonValueType.String &&
                JsonObject.TryParse(envelope.GetNamedString("eventData"), out var settingsButton))
            {
                _settingsBar.Visibility = settingsButton.ContainsKey("is_visible") &&
                    settingsButton["is_visible"].ValueType == JsonValueType.Boolean && settingsButton.GetNamedBoolean("is_visible")
                    ? Visibility.Visible : Visibility.Collapsed;
                return;
            }
            if ((type == "web_app_setup_back_button" || type == "web_app_setup_main_button" ||
                 type == "web_app_setup_secondary_button") &&
                envelope.ContainsKey("eventData") && envelope["eventData"].ValueType == JsonValueType.String &&
                JsonObject.TryParse(envelope.GetNamedString("eventData"), out var settings))
            {
                if (type == "web_app_setup_back_button")
                    _backEnabled = settings.ContainsKey("is_visible") && settings["is_visible"].ValueType == JsonValueType.Boolean && settings.GetNamedBoolean("is_visible");
                else
                {
                    bool secondary = type == "web_app_setup_secondary_button";
                    if (secondary)
                    {
                        var position = settings.ContainsKey("position") && settings["position"].ValueType == JsonValueType.String
                            ? settings.GetNamedString("position") : "left";
                        _secondaryPosition = position == "right" || position == "top" || position == "bottom" ? position : "left";
                    }
                    if (secondary) _secondaryButtonSettings = settings;
                    else _mainButtonSettings = settings;
                    ConfigureButton(secondary ? _secondaryButton : _mainButton, settings);
                    ArrangeButtons();
                }
                return;
            }
            if (type == "web_app_close")
            {
                await CloseAsync(false);
            }
            else if (type == "web_app_data_send" && _keyboard && _service != null && envelope.ContainsKey("eventData") &&
                envelope["eventData"].ValueType == JsonValueType.String)
            {
                var raw = envelope.GetNamedString("eventData", string.Empty);
                if (!JsonObject.TryParse(raw, out var payload) || !payload.ContainsKey("data") ||
                    payload["data"].ValueType != JsonValueType.String) return;
                var data = payload.GetNamedString("data", string.Empty);
                if (string.IsNullOrEmpty(data) || System.Text.Encoding.UTF8.GetByteCount(data) > 4096) return;
                var response = await _service.SendAsync(new SendWebAppData(_botId, _buttonText, data));
                if (response is Ok && Frame?.CanGoBack == true) Frame.GoBack();
            }
        }

        private sealed class PreparedSendReceipt : IDisposable, IHandle<UpdateMessageSendSucceeded>, IHandle<UpdateMessageSendFailed>
        {
            private readonly IEventAggregator _aggregator;
            private readonly long _chatId;
            private readonly object _gate = new object();
            private readonly Dictionary<long, bool> _early = new Dictionary<long, bool>();
            private readonly System.Threading.Tasks.TaskCompletionSource<bool> _completion =
                new System.Threading.Tasks.TaskCompletionSource<bool>(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
            private long _messageId;

            public PreparedSendReceipt(IEventAggregator aggregator, long chatId)
            {
                _aggregator = aggregator ?? throw new ArgumentNullException(nameof(aggregator));
                _chatId = chatId;
                _aggregator.Subscribe(this);
            }

            public System.Threading.Tasks.Task<bool> Bind(long messageId)
            {
                lock (_gate)
                {
                    _messageId = messageId;
                    if (_early.TryGetValue(messageId, out var success)) _completion.TrySetResult(success);
                    _early.Clear();
                    return _completion.Task;
                }
            }

            private void Record(long chatId, long oldId, bool success)
            {
                if (chatId != _chatId || oldId == 0) return;
                lock (_gate)
                {
                    if (_messageId == oldId) _completion.TrySetResult(success);
                    else if (_messageId == 0 && _early.Count < 32) _early[oldId] = success;
                }
            }

            public void Handle(UpdateMessageSendSucceeded update) =>
                Record(update.Message?.ChatId ?? 0, update.OldMessageId, true);
            public void Handle(UpdateMessageSendFailed update) =>
                Record(update.Message?.ChatId ?? 0, update.OldMessageId, false);
            public void Dispose() => _aggregator.Unsubscribe(this);
        }

        private async System.Threading.Tasks.Task HandleMiniAppHomeScreenAsync(bool add)
        {
            if (_homeRequestActive || _service == null || _origin == null) return;
            var gesture = _lastMiniAppInteraction;
            if (add && (gesture == DateTimeOffset.MinValue || gesture == _lastHomeGesture ||
                DateTimeOffset.UtcNow - gesture > TimeSpan.FromSeconds(10))) return;
            if (add) _lastHomeGesture = gesture;
            var service = _service;
            var origin = _origin;
            var link = _canonicalMiniAppLink;
            var bot = _botId;
            var generation = _navigationGeneration;
            bool Current() => generation == _navigationGeneration && ReferenceEquals(origin, _origin) &&
                ReferenceEquals(service, _service) && bot == _botId;
            _homeRequestActive = true;
            try
            {
                var status = await MiniAppHomeScreen.CheckAsync(service, bot, link, Current);
                if (!Current()) return;
                if (!add)
                {
                    var value = status == MiniAppHomeScreen.Status.Added ? "added" :
                        status == MiniAppHomeScreen.Status.Missing ? "missed" : "unsupported";
                    SendEvent("home_screen_checked", "{\"status\":\"" + value + "\"}");
                    return;
                }
                if (status == MiniAppHomeScreen.Status.Unsupported)
                {
                    SendEvent("home_screen_failed", "{\"error\":\"UNSUPPORTED\"}");
                    return;
                }
                var added = status == MiniAppHomeScreen.Status.Added ||
                    await MiniAppHomeScreen.AddAsync(service, bot, link, service.GetUser(bot)?.FirstName, gesture, Current);
                if (Current() && added) SendEvent("home_screen_added", "null");
            }
            finally { _homeRequestActive = false; }
        }

        private async System.Threading.Tasks.Task OpenMiniAppStoryDraftAsync(JsonObject request)
        {
            if (_storyDraftActive || _service == null || _origin == null || request == null ||
                _popupActive || _permissionPromptActive || _linkPromptActive || _invoiceActive || _preparedMessageActive ||
                !request.ContainsKey("media_url") || request["media_url"].ValueType != JsonValueType.String ||
                !Uri.TryCreate(request.GetNamedString("media_url"), UriKind.Absolute, out var uri)) return;
            if (request.ContainsKey("text") && request["text"].ValueType != JsonValueType.String) return;
            var caption = request.ContainsKey("text") ? request.GetNamedString("text") : string.Empty;
            if (caption.Length > 1024 || System.Text.Encoding.UTF8.GetByteCount(caption) > 4096) return;
            string widgetUrl = string.Empty;
            if (request.ContainsKey("widget_link"))
            {
                if (request["widget_link"].ValueType != JsonValueType.Object) return;
                var widget = request["widget_link"].GetObject();
                if (!widget.ContainsKey("url") || widget["url"].ValueType != JsonValueType.String ||
                    !Uri.TryCreate(widget.GetNamedString("url"), UriKind.Absolute, out var link) ||
                    link.Scheme != "https" || link.Port != 443 || link.UserInfo.Length != 0 ||
                    !Amugram.Common.PinnedHttpRules.IsDnsName(link.DnsSafeHost)) return;
                if (widget.ContainsKey("text") &&
                    (widget["text"].ValueType != JsonValueType.String || widget.GetNamedString("text").Length != 0)) return;
                widgetUrl = link.AbsoluteUri;
            }
            if (uri.Scheme != "https" || uri.Port != 443 || uri.UserInfo.Length != 0 ||
                uri.Fragment.Length != 0 || !Amugram.Common.PinnedHttpRules.IsDnsName(uri.DnsSafeHost)) return;

            _storyDraftActive = true;
            var origin = _origin;
            var service = _service;
            var generation = _navigationGeneration;
            bool Current() => generation == _navigationGeneration && ReferenceEquals(origin, _origin) &&
                ReferenceEquals(service, _service);
            var cancellation = new System.Threading.CancellationTokenSource();
            _storyCancellation = cancellation;
            StorageFile file = null;
            Amugram.Views.Popups.CreateStoryPopup editor = null;
            bool handedOff = false;
            try
            {
                var russian = (Services.LocaleService.Current.Language ?? string.Empty).StartsWith("ru", StringComparison.OrdinalIgnoreCase);
                var prompt = new ContentDialog
                {
                    Title = russian ? "Переслать историю" : "Share story",
                    Content = russian ? "Скачать медиа и открыть редактор истории? Публикацию нужно подтвердить в редакторе."
                        : "Download this media and open the story editor? You will review and confirm the post there.",
                    PrimaryButtonText = Amugram.Strings.Resources.Continue,
                    CloseButtonText = Amugram.Strings.Resources.Cancel
                };
                if (await prompt.ShowAsync() != ContentDialogResult.Primary || !Current()) return;
                cancellation.CancelAfter(TimeSpan.FromSeconds(30));
                var basename = "miniapp-story-" + Guid.NewGuid().ToString("N");
                file = await ApplicationData.Current.TemporaryFolder.CreateFileAsync(basename + ".tmp", CreationCollisionOption.ReplaceExisting);
                string mime;
                using (var output = (await file.OpenAsync(FileAccessMode.ReadWrite)).AsStreamForWrite())
                    mime = await Amugram.Common.PinnedHttpsDownloader.DownloadAsync(uri, output, cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                string extension = mime == "image/jpeg" ? ".jpg" : mime == "image/png" ? ".png" : ".mp4";
                var signature = new byte[16];
                int count = 0;
                using (var input = (await file.OpenAsync(FileAccessMode.Read)).AsStreamForRead())
                    while (count < signature.Length)
                    {
                        int n = await input.ReadAsync(signature, count, signature.Length - count, cancellation.Token);
                        if (n == 0) break;
                        count += n;
                    }
                bool valid = extension == ".jpg" ? count >= 3 && signature[0] == 0xff && signature[1] == 0xd8 && signature[2] == 0xff
                    : extension == ".png" ? count >= 8 && signature[0] == 0x89 && signature[1] == 0x50 &&
                        signature[2] == 0x4e && signature[3] == 0x47 && signature[4] == 0x0d &&
                        signature[5] == 0x0a && signature[6] == 0x1a && signature[7] == 0x0a
                    : count >= 8 && signature[4] == 'f' && signature[5] == 't' && signature[6] == 'y' && signature[7] == 'p';
                if (!valid) throw new InvalidDataException();
                await file.RenameAsync(basename + extension, NameCollisionOption.FailIfExists);
                if (extension != ".mp4")
                {
                    var dimensions = await file.Properties.GetImagePropertiesAsync();
                    if (dimensions.Width == 0 || dimensions.Height == 0 || dimensions.Width > 8192 ||
                        dimensions.Height > 8192 || (ulong)dimensions.Width * dimensions.Height > 32000000)
                        throw new InvalidDataException();
                }
                if (!Current()) return;
                editor = new Amugram.Views.Popups.CreateStoryPopup(service, caption, widgetUrl);
                if (!await editor.PrepareDraftAsync(file) || !Current() || cancellation.IsCancellationRequested) return;
                try { await file.DeleteAsync(Windows.Storage.StorageDeleteOption.PermanentDelete); } catch (Exception) { }
                file = null;
                var navigation = WindowContext.GetForCurrentView().NavigationServices.GetByFrameId("Main" + service.SessionId)
                    as Amugram.Navigation.Services.INavigationService;
                if (navigation == null || !Current() || cancellation.IsCancellationRequested) return;
                var editorTask = editor.ShowQueuedAsync(navigation);
                handedOff = true;
                await editorTask;
            }
            catch (Exception)
            {
                // Never expose the URL or network details.
                if (Current() && !cancellation.IsCancellationRequested && !handedOff)
                {
                    var error = new ContentDialog
                    {
                        Title = "Amugram",
                        Content = (Services.LocaleService.Current.Language ?? string.Empty).StartsWith("ru", StringComparison.OrdinalIgnoreCase)
                            ? "Не удалось безопасно загрузить медиа истории." : "Could not securely download the story media.",
                        CloseButtonText = Amugram.Strings.Resources.OK
                    };
                    try { await error.ShowAsync(); } catch (Exception) { }
                }
            }
            finally
            {
                if (ReferenceEquals(_storyCancellation, cancellation)) _storyCancellation = null;
                cancellation.Dispose();
                _storyDraftActive = false;
                if (file != null)
                    try { await file.DeleteAsync(Windows.Storage.StorageDeleteOption.PermanentDelete); } catch (Exception) { }
                if (editor != null && !handedOff)
                    try { await editor.DiscardDraftAsync(); } catch (Exception) { }
            }
        }

        private async System.Threading.Tasks.Task SendPreparedMiniAppMessageAsync(string id)
        {
            if (_preparedMessageActive || _service == null || _origin == null || _botId == 0) return;
            _preparedMessageActive = true;
            var origin = _origin;
            var service = _service;
            var botId = _botId;
            var generation = _navigationGeneration;
            var cancellation = new System.Threading.CancellationTokenSource();
            _preparedCancellation = cancellation;
            bool Current() => generation == _navigationGeneration && ReferenceEquals(origin, _origin) &&
                ReferenceEquals(service, _service) && botId == _botId;
            string error = "MESSAGE_SEND_FAILED";
            bool sent = false;
            try
            {
                var response = await service.SendAsync(new GetPreparedInlineMessage(botId, id));
                if (!Current()) return;
                if (response is Error rpcError)
                {
                    error = rpcError.Message;
                    return;
                }
                if (!(response is PreparedInlineMessage prepared) || prepared.ChatTypes == null) return;
                var resultId = prepared.Result?.GetId();
                if (string.IsNullOrEmpty(resultId)) return;

                // In TDLib 1.8.72 only_preview creates a fake message and returns
                // before sending or clearing the chat draft. Keep this option true.
                var previewOptions = new MessageSendOptions(null, false, false, false, false, 0, false, null, 0, 0, true);
                var preview = await service.SendAsync(new SendInlineQueryResultMessage(
                    service.Options.MyId, null, null, previewOptions, prepared.InlineQueryId, resultId, false)) as Message;
                if (!Current()) return;
                var formattedPreview = await BuildPreparedMiniAppPreviewAsync(preview, service, Current, cancellation.Token);
                if (formattedPreview == null || !Current() || cancellation.IsCancellationRequested) return;
                var confirmation = new ContentDialog
                {
                    Title = Strings.Resources.ShareSendTo,
                    Content = new ScrollViewer
                    {
                        MaxHeight = 300,
                        Content = formattedPreview
                    },
                    PrimaryButtonText = Strings.Resources.ShareSendTo,
                    CloseButtonText = Strings.Resources.Cancel
                };
                if (await confirmation.ShowAsync() != ContentDialogResult.Primary)
                {
                    error = "USER_DECLINED";
                    return;
                }
                if (!Current()) return;
                bool Eligible(Chat chat)
                {
                    if (chat == null || !service.CanPostMessages(chat)) return false;
                    var types = prepared.ChatTypes;
                    if (chat.Type is ChatTypePrivate peer)
                    {
                        var user = service.GetUser(peer.UserId);
                        return user?.Type is UserTypeBot ? types.AllowBotChats :
                            user?.Type is UserTypeRegular && types.AllowUserChats;
                    }
                    if (chat.Type is ChatTypeBasicGroup) return types.AllowGroupChats;
                    if (chat.Type is ChatTypeSupergroup group)
                        return group.IsChannel ? types.AllowChannelChats : types.AllowGroupChats;
                    return false;
                }
                var picker = Popups.SharePopup.GetForCurrentView();
                picker.ViewModel.Title = Strings.Resources.ShareSendTo;
                var choice = await picker.PickAsync(new long[0], Collections.SearchChatsType.All,
                    ListViewSelectionMode.Single, chatPredicate: Eligible);
                if (choice != ContentDialogResult.Primary)
                {
                    error = "USER_DECLINED";
                    return;
                }
                var selected = picker.ViewModel.SelectedItems.Count > 0 ? picker.ViewModel.SelectedItems[0] : null;
                if (!Current() || !Eligible(selected)) return;
                var aggregator = TLContainer.Current.Resolve<IEventAggregator>(service.SessionId);
                using (var receipt = new PreparedSendReceipt(aggregator, selected.Id))
                {
                    if (!Current() || cancellation.IsCancellationRequested) return;
                    var delivered = await service.SendAsync(new SendInlineQueryResultMessage(selected.Id, null, null,
                        Amugram.Common.TdExtensions.CreateLegacyMessageSendOptions(false, false, null),
                        prepared.InlineQueryId, resultId, false)) as Message;
                    if (delivered == null || delivered.SendingState is MessageSendingStateFailed) return;
                    if (delivered.SendingState == null) sent = true;
                    else if (delivered.SendingState is MessageSendingStatePending)
                    {
                        var confirmationTask = receipt.Bind(delivered.Id);
                        var deadline = System.Threading.Tasks.Task.Delay(15000, cancellation.Token);
                        if (await System.Threading.Tasks.Task.WhenAny(confirmationTask, deadline) == confirmationTask)
                            sent = await confirmationTask;
                        else error = "UNKNOWN_ERROR";
                    }
                }
            }
            catch (Exception) { }
            finally
            {
                if (ReferenceEquals(_preparedCancellation, cancellation)) _preparedCancellation = null;
                cancellation.Cancel();
                cancellation.Dispose();
                _preparedMessageActive = false;
                if (Current())
                {
                    if (sent) SendEvent("prepared_message_sent", "null");
                    else
                    {
                        var failure = new JsonObject();
                        failure["error"] = JsonValue.CreateStringValue(string.IsNullOrEmpty(error) ? "UNKNOWN_ERROR" : error);
                        SendEvent("prepared_message_failed", failure.Stringify());
                    }
                }
            }
        }

        private static async System.Threading.Tasks.Task<UIElement> BuildPreparedMiniAppPreviewAsync(
            Message message, IProtoService service, Func<bool> current, System.Threading.CancellationToken cancellation)
        {
            if (message?.Content == null || !current() || cancellation.IsCancellationRequested) return null;
            // The original inline result is sent by TDLib after confirmation. Show
            // its keyboard as inert text so previewing cannot invoke bot actions.
            UIElement keyboard = null;
            if (message.ReplyMarkup != null)
            {
                if (!(message.ReplyMarkup is ReplyMarkupInlineKeyboard inline)) return null;
                keyboard = BuildPreparedMiniAppKeyboard(inline);
                if (keyboard == null) return null;
            }
            var content = await BuildPreparedMiniAppContentAsync(message, service, current, cancellation);
            if (content == null || !current() || cancellation.IsCancellationRequested) return null;
            if (keyboard == null) return content;
            var panel = new StackPanel();
            panel.Children.Add(content);
            panel.Children.Add(keyboard);
            return panel;
        }

        private static UIElement BuildPreparedMiniAppKeyboard(ReplyMarkupInlineKeyboard markup)
        {
            if (markup.Rows == null || markup.Rows.Count > 8) return null;
            var panel = new StackPanel { IsHitTestVisible = false, Margin = new Thickness(0, 8, 0, 0) };
            int count = 0;
            foreach (var row in markup.Rows)
            {
                if (row == null || row.Count > 8 || count + row.Count > 32) return null;
                count += row.Count;
                var line = new Grid();
                foreach (var button in row)
                {
                    if (button == null || string.IsNullOrEmpty(button.Text) || button.Text.Length > 256) return null;
                    var label = button.Text;
                    string destination = null;
                    if (button.Type is InlineKeyboardButtonTypeUrl url) destination = url.Url;
                    else if (button.Type is InlineKeyboardButtonTypeLoginUrl login) destination = login.Url;
                    else if (button.Type is InlineKeyboardButtonTypeWebApp app) destination = app.Url;
                    if (destination != null)
                    {
                        if (destination.Length == 0 || destination.Length > 2048) return null;
                        label += "\n" + destination;
                    }
                    var column = line.ColumnDefinitions.Count;
                    line.ColumnDefinitions.Add(new ColumnDefinition());
                    var cell = new Border
                    {
                        BorderThickness = new Thickness(1),
                        BorderBrush = new SolidColorBrush(Color.FromArgb(96, 128, 128, 128)),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(6),
                        Margin = new Thickness(0, 0, 4, 4),
                        Child = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false }
                    };
                    Grid.SetColumn(cell, column);
                    line.Children.Add(cell);
                }
                panel.Children.Add(line);
            }
            return panel;
        }

        private static async System.Threading.Tasks.Task<UIElement> BuildPreparedMiniAppContentAsync(
            Message message, IProtoService service, Func<bool> current, System.Threading.CancellationToken cancellation)
        {
            if (message.Content is MessageText text && text.Text?.Text != null)
            {
                var block = new TextBlock { TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false };
                Amugram.Common.TextBlockHelper.SetFormattedText(block, text.Text);
                return block;
            }

            const long maxPreviewBytes = 1024 * 1024;
            // Inline results are sent by TDLib using the original result ID.
            // For non-visual media show a bounded, non-playing confirmation.
            if (message.Content is MessageAudio audio && audio.Audio != null)
                return BuildPreparedMediaLabel("Audio", audio.Caption);
            if (message.Content is MessageDocument document && document.Document != null)
                return BuildPreparedMediaLabel("File", document.Caption);
            if (message.Content is MessageSticker sticker && sticker.Sticker != null)
                return BuildPreparedMediaLabel("Sticker", null);
            if (message.Content is MessageVoiceNote voice && voice.VoiceNote != null)
                return BuildPreparedMediaLabel("Voice message", voice.Caption);
            if (message.Content is MessageVideoNote note && !note.IsSecret && note.VideoNote != null)
                return BuildPreparedMediaLabel("Video message", null);
            if (message.Content is MessageContact contact && contact.Contact != null)
            {
                var value = contact.Contact;
                return BuildPreparedDetails("Contact", string.Join(" ", new[] { value.FirstName, value.LastName }), value.PhoneNumber, value.Vcard);
            }
            if (message.Content is MessageLocation location && location.Location != null)
                return BuildPreparedDetails("Location", FormatPreparedCoordinates(location.Location));
            if (message.Content is MessageVenue venue && venue.Venue?.Location != null)
                return BuildPreparedDetails("Venue", venue.Venue.Title, venue.Venue.Address, FormatPreparedCoordinates(venue.Venue.Location));
            Telegram.Td.Api.File thumbnail = null;
            FormattedText caption = null;
            string kind = null;
            if (message.Content is MessagePhoto photo && !photo.HasSpoiler && !photo.IsSecret && photo.Photo?.Sizes != null)
            {
                long bestArea = long.MaxValue;
                foreach (var size in photo.Photo.Sizes)
                {
                    if (size?.Photo == null || size.Width < 128 || size.Height < 1 || size.Width > 2048 || size.Height > 2048) continue;
                    var area = (long)size.Width * size.Height;
                    var bytes = size.Photo.Size > 0 ? size.Photo.Size : size.Photo.ExpectedSize;
                    if (area < bestArea && bytes > 0 && bytes <= maxPreviewBytes)
                    {
                        bestArea = area;
                        thumbnail = size.Photo;
                    }
                }
                caption = photo.Caption;
            }
            else if (message.Content is MessageVideo video && !video.HasSpoiler && !video.IsSecret && IsPreparedThumbnailSizeSafe(video.Video?.Thumbnail))
            {
                thumbnail = video.Video.Thumbnail.File;
                caption = video.Caption;
                kind = (Services.LocaleService.Current.Language ?? string.Empty).StartsWith("ru", StringComparison.OrdinalIgnoreCase) ? "Видео" : "Video";
            }
            else if (message.Content is MessageAnimation animation && !animation.HasSpoiler && !animation.IsSecret && IsPreparedThumbnailSizeSafe(animation.Animation?.Thumbnail))
            {
                thumbnail = animation.Animation.Thumbnail.File;
                caption = animation.Caption;
                kind = "GIF";
            }
            if (thumbnail == null || thumbnail.Local == null) return null;
            var expected = thumbnail.Size > 0 ? thumbnail.Size : thumbnail.ExpectedSize;
            if (expected <= 0 || expected > maxPreviewBytes) return null;
            if (!thumbnail.Local.IsDownloadingCompleted)
            {
                var download = service.SendAsync(new DownloadFile(thumbnail.Id, 1, 0, maxPreviewBytes, true));
                var deadline = System.Threading.Tasks.Task.Delay(8000, cancellation);
                if (await System.Threading.Tasks.Task.WhenAny(download, deadline) != download) return null;
                thumbnail = await download as Telegram.Td.Api.File;
            }
            if (!current() || cancellation.IsCancellationRequested || thumbnail?.Local?.IsDownloadingCompleted != true ||
                string.IsNullOrEmpty(thumbnail.Local.Path)) return null;
            try
            {
                var file = await StorageFile.GetFileFromPathAsync(thumbnail.Local.Path);
                using (var stream = await file.OpenReadAsync())
                {
                    if (stream.Size == 0 || stream.Size > (ulong)maxPreviewBytes || !current() || cancellation.IsCancellationRequested) return null;
                    var bitmap = new Windows.UI.Xaml.Media.Imaging.BitmapImage { DecodePixelWidth = 256 };
                    await bitmap.SetSourceAsync(stream);
                    if (!current() || cancellation.IsCancellationRequested) return null;
                    var panel = new StackPanel();
                    if (kind != null) panel.Children.Add(new TextBlock { Text = kind });
                    panel.Children.Add(new Image { Source = bitmap, MaxWidth = 320, MaxHeight = 240, Stretch = Stretch.Uniform });
                    if (caption?.Text != null)
                    {
                        var block = new TextBlock { TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false };
                        Amugram.Common.TextBlockHelper.SetFormattedText(block, caption);
                        panel.Children.Add(block);
                    }
                    return panel;
                }
            }
            catch (Exception) { return null; }
        }

        private static string FormatPreparedCoordinates(Location location) =>
            location.Latitude.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ", " +
            location.Longitude.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        private static UIElement BuildPreparedDetails(string kind, params string[] details)
        {
            var panel = new StackPanel();
            panel.Children.Add(BuildPreparedMediaLabel(kind, null));
            foreach (var detail in details)
                if (!string.IsNullOrEmpty(detail))
                    panel.Children.Add(new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false });
            return panel;
        }

        private static UIElement BuildPreparedMediaLabel(string kind, FormattedText caption)
        {
            bool russian = (Services.LocaleService.Current.Language ?? string.Empty).StartsWith("ru", StringComparison.OrdinalIgnoreCase);
            string label = !russian ? kind : kind == "Audio" ? "Аудио" : kind == "File" ? "Файл" :
                kind == "Voice message" ? "Голосовое сообщение" : kind == "Video message" ? "Видеосообщение" :
                kind == "Contact" ? "Контакт" : kind == "Location" ? "Геопозиция" :
                kind == "Venue" ? "Место" : "Стикер";
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = label });
            if (caption?.Text != null)
            {
                var block = new TextBlock { TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false };
                Amugram.Common.TextBlockHelper.SetFormattedText(block, caption);
                panel.Children.Add(block);
            }
            return panel;
        }

        private static bool IsPreparedThumbnailSizeSafe(Thumbnail thumbnail) => thumbnail?.File != null &&
            thumbnail.Width > 0 && thumbnail.Height > 0 && thumbnail.Width <= 2048 && thumbnail.Height <= 2048;

        private async System.Threading.Tasks.Task OpenMiniAppInvoiceAsync(string slug)
        {
            if (_invoiceActive || _service == null || _origin == null) return;
            _invoiceActive = true;
            var origin = _origin;
            var generation = _navigationGeneration;
            var service = _service;
            var cancellation = new System.Threading.CancellationTokenSource();
            _invoiceCancellation = cancellation;
            string status = "failed";
            try
            {
                var result = await Amugram.Services.MiniAppStarsCheckout.ShowAsync(service, slug, cancellation.Token);
                if (result == "paid" || result == "cancelled") status = result;
            }
            catch (Exception) { }
            finally
            {
                if (ReferenceEquals(_invoiceCancellation, cancellation)) _invoiceCancellation = null;
                cancellation.Dispose();
                _invoiceActive = false;
                if (generation == _navigationGeneration && ReferenceEquals(origin, _origin) &&
                    ReferenceEquals(service, _service))
                {
                    var response = new JsonObject();
                    response["slug"] = JsonValue.CreateStringValue(slug);
                    response["status"] = JsonValue.CreateStringValue(status);
                    SendEvent("invoice_closed", response.Stringify());
                }
            }
        }

        private void CloseMiniAppQrScanner()
        {
            if (_qrScanner == null) return;
            _qrClosedByApp = true;
            _qrScanner.CloseScanner();
        }

        private void CancelMiniAppPendingActions()
        {
            try { _localNetworkPrompt?.Hide(); } catch (Exception) { }
            try { _storyCancellation?.Cancel(); } catch (Exception) { }
            CloseMiniAppQrScanner();
            try { _invoiceCancellation?.Cancel(); } catch (Exception) { }
            try { _preparedCancellation?.Cancel(); } catch (Exception) { }

        }

        private async System.Threading.Tasks.Task HandleDeviceStorageAsync(string eventType, JsonObject envelope)
        {
            if (_service == null || _origin == null || !envelope.ContainsKey("eventData") ||
                envelope["eventData"].ValueType != JsonValueType.String ||
                !JsonObject.TryParse(envelope.GetNamedString("eventData"), out var request)) return;
            if (!request.ContainsKey("req_id") || request["req_id"].ValueType != JsonValueType.String) return;
            var requestId = request.GetNamedString("req_id", string.Empty);
            if (string.IsNullOrEmpty(requestId) || requestId.Length > 256) return;

            var service = _service;
            var origin = _origin;
            var botId = _botId;
            bool IsCurrent() => ReferenceEquals(service, _service) && ReferenceEquals(origin, _origin) && botId == _botId;
            JsonObject response = new JsonObject();
            response.SetNamedValue("req_id", JsonValue.CreateStringValue(requestId));
            string responseType;
            try
            {
                if (eventType == "web_app_device_storage_save_key")
                {
                    if (!request.ContainsKey("key") || request["key"].ValueType != JsonValueType.String ||
                        !request.ContainsKey("value") || (request["value"].ValueType != JsonValueType.String && request["value"].ValueType != JsonValueType.Null))
                    {
                        responseType = "device_storage_failed";
                        response.SetNamedValue("error", JsonValue.CreateStringValue("INVALID_REQUEST"));
                    }
                    else
                    {
                        var value = request["value"].ValueType == JsonValueType.Null ? null : request.GetNamedString("value", string.Empty);
                        var saved = await Amugram.Common.MiniAppDeviceStorage.SaveAsync(service.Options.MyId, botId, origin,
                            request.GetNamedString("key", string.Empty), value);
                        if (!IsCurrent()) return;
                        responseType = saved ? "device_storage_key_saved" : "device_storage_failed";
                        if (!saved) response.SetNamedValue("error", JsonValue.CreateStringValue("STORAGE_ERROR"));
                    }
                }
                else if (eventType == "web_app_device_storage_get_key")
                {
                    if (!request.ContainsKey("key") || request["key"].ValueType != JsonValueType.String)
                    {
                        responseType = "device_storage_failed";
                        response.SetNamedValue("error", JsonValue.CreateStringValue("INVALID_REQUEST"));
                    }
                    else
                    {
                        var value = await Amugram.Common.MiniAppDeviceStorage.GetAsync(service.Options.MyId, botId, origin,
                            request.GetNamedString("key", string.Empty));
                        if (!IsCurrent()) return;
                        responseType = "device_storage_key_received";
                        response.SetNamedValue("value", value == null ? JsonValue.CreateNullValue() : JsonValue.CreateStringValue(value));
                    }
                }
                else
                {
                    var cleared = await Amugram.Common.MiniAppDeviceStorage.ClearAsync(service.Options.MyId, botId, origin);
                    if (!IsCurrent()) return;
                    responseType = cleared ? "device_storage_cleared" : "device_storage_failed";
                    if (!cleared) response.SetNamedValue("error", JsonValue.CreateStringValue("STORAGE_ERROR"));
                }
            }
            catch (Exception)
            {
                responseType = "device_storage_failed";
                response.SetNamedValue("error", JsonValue.CreateStringValue("STORAGE_ERROR"));
            }
            if (IsCurrent())
                SendEvent(responseType, response.Stringify());
        }

        private async System.Threading.Tasks.Task HandleSecureStorageAsync(string eventType, JsonObject envelope)
        {
            if (_service == null || _origin == null || !envelope.ContainsKey("eventData") ||
                envelope["eventData"].ValueType != JsonValueType.String ||
                !JsonObject.TryParse(envelope.GetNamedString("eventData"), out var request)) return;
            if (!request.ContainsKey("req_id") || request["req_id"].ValueType != JsonValueType.String) return;
            var requestId = request.GetNamedString("req_id", string.Empty);
            if (string.IsNullOrEmpty(requestId) || requestId.Length > 256) return;

            var service = _service;
            var origin = _origin;
            var botId = _botId;
            bool IsCurrent() => ReferenceEquals(service, _service) && ReferenceEquals(origin, _origin) && botId == _botId;
            var response = new JsonObject();
            response.SetNamedValue("req_id", JsonValue.CreateStringValue(requestId));
            string responseType;
            try
            {
                if (eventType == "web_app_secure_storage_restore_key")
                {
                    responseType = "secure_storage_failed";
                    response.SetNamedValue("error", JsonValue.CreateStringValue("UNSUPPORTED"));
                }
                else if (eventType == "web_app_secure_storage_save_key")
                {
                    if (!request.ContainsKey("key") || request["key"].ValueType != JsonValueType.String ||
                        !request.ContainsKey("value") || (request["value"].ValueType != JsonValueType.String && request["value"].ValueType != JsonValueType.Null))
                    {
                        responseType = "secure_storage_failed";
                        response.SetNamedValue("error", JsonValue.CreateStringValue("INVALID_REQUEST"));
                    }
                    else
                    {
                        var value = request["value"].ValueType == JsonValueType.Null ? null : request.GetNamedString("value", string.Empty);
                        var saved = await Amugram.Common.MiniAppSecureStorage.SaveAsync(service.Options.MyId, botId,
                            request.GetNamedString("key", string.Empty), value);
                        if (!IsCurrent()) return;
                        responseType = saved ? "secure_storage_key_saved" : "secure_storage_failed";
                        if (!saved) response.SetNamedValue("error", JsonValue.CreateStringValue("STORAGE_ERROR"));
                    }
                }
                else if (eventType == "web_app_secure_storage_get_key")
                {
                    if (!request.ContainsKey("key") || request["key"].ValueType != JsonValueType.String)
                    {
                        responseType = "secure_storage_failed";
                        response.SetNamedValue("error", JsonValue.CreateStringValue("INVALID_REQUEST"));
                    }
                    else
                    {
                        var value = await Amugram.Common.MiniAppSecureStorage.GetAsync(service.Options.MyId, botId,
                            request.GetNamedString("key", string.Empty));
                        if (!IsCurrent()) return;
                        responseType = "secure_storage_key_received";
                        response.SetNamedValue("value", value == null ? JsonValue.CreateNullValue() : JsonValue.CreateStringValue(value));
                        response.SetNamedValue("can_restore", JsonValue.CreateBooleanValue(false));
                    }
                }
                else
                {
                    var cleared = await Amugram.Common.MiniAppSecureStorage.ClearAsync(service.Options.MyId, botId);
                    if (!IsCurrent()) return;
                    responseType = cleared ? "secure_storage_cleared" : "secure_storage_failed";
                    if (!cleared) response.SetNamedValue("error", JsonValue.CreateStringValue("STORAGE_ERROR"));
                }
            }
            catch (Exception)
            {
                responseType = "secure_storage_failed";
                response.SetNamedValue("error", JsonValue.CreateStringValue("STORAGE_ERROR"));
            }
            if (IsCurrent())
                SendEvent(responseType, response.Stringify());
        }

        private static void ConfigureButton(Button button, JsonObject settings)
        {
            bool Flag(string key, bool fallback) => settings.ContainsKey(key) && settings[key].ValueType == JsonValueType.Boolean
                ? settings.GetNamedBoolean(key) : fallback;
            var text = settings.ContainsKey("text") && settings["text"].ValueType == JsonValueType.String
                ? settings.GetNamedString("text") : string.Empty;
            button.Visibility = Flag("is_visible", false) && !string.IsNullOrWhiteSpace(text)
                ? Visibility.Visible : Visibility.Collapsed;
            button.IsEnabled = Flag("is_active", true);
            ApplyMiniAppButtonColors(button, settings, Amugram.Common.MiniAppTheme.Create());
            if (Flag("is_progress_visible", false))
            {
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(new ProgressRing { IsActive = true, Width = 18, Height = 18, Margin = new Thickness(0, 0, 8, 0) });
                content.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
                button.Content = content;
            }
            else button.Content = text;
        }

        private static void ApplyMiniAppButtonColors(Button button, JsonObject settings, ThemeParameters theme)
        {
            if (settings == null) return;
            var background = TryColor(settings, "color", out var explicitBackground)
                ? explicitBackground : ToMiniAppColor(theme.ButtonColor);
            var foreground = TryColor(settings, "text_color", out var explicitForeground)
                ? explicitForeground : ToMiniAppColor(theme.ButtonTextColor);
            button.Background = new SolidColorBrush(background);
            button.Foreground = new SolidColorBrush(foreground);
        }

        private void ArrangeButtons()
        {
            _buttonBar.Children.Clear();
            _buttonBar.RowDefinitions.Clear();
            _buttonBar.ColumnDefinitions.Clear();
            bool main = _mainButton.Visibility == Visibility.Visible;
            bool secondary = _secondaryButton.Visibility == Visibility.Visible;
            if (!main && !secondary) return;
            if (!main || !secondary)
            {
                var only = main ? _mainButton : _secondaryButton;
                Grid.SetRow(only, 0); Grid.SetColumn(only, 0);
                _buttonBar.Children.Add(only);
                return;
            }
            bool vertical = _secondaryPosition == "top" || _secondaryPosition == "bottom";
            var first = _secondaryPosition == "left" || _secondaryPosition == "top" ? _secondaryButton : _mainButton;
            var second = ReferenceEquals(first, _mainButton) ? _secondaryButton : _mainButton;
            if (vertical)
            {
                _buttonBar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                _buttonBar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetRow(first, 0); Grid.SetColumn(first, 0);
                Grid.SetRow(second, 1); Grid.SetColumn(second, 0);
            }
            else
            {
                _buttonBar.ColumnDefinitions.Add(new ColumnDefinition());
                _buttonBar.ColumnDefinitions.Add(new ColumnDefinition());
                Grid.SetRow(first, 0); Grid.SetColumn(first, 0);
                Grid.SetRow(second, 0); Grid.SetColumn(second, 1);
            }
            _buttonBar.Children.Add(first);
            _buttonBar.Children.Add(second);
        }
        private async System.Threading.Tasks.Task InvokeCustomMethodAsync(JsonObject request)
        {
            var bridgeTimer = System.Diagnostics.Stopwatch.StartNew();
            TraceBridge("request", "web_app_invoke_custom_method", "start");
            // Detailed parse stages are bounded per page. Outcome records carry
            // only identifier-shaped method names, fixed states and numeric codes.
            var traceNumber = System.Threading.Interlocked.Increment(ref _customMethodTraceCount);
            var methodName = "other";
            var outcome = "invalid_envelope";
            var outcomeCode = 0;
            void TraceStage(string stage)
            {
                if (traceNumber <= 8)
                    Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.custom_method." + stage + " sequence=" + traceNumber);
            }
            TraceStage("enter");
            if (_service == null || _origin == null || !request.ContainsKey("req_id") ||
                request["req_id"].ValueType != JsonValueType.String)
            {
                TraceCustomMethodOutcome(methodName, outcome, outcomeCode, bridgeTimer.ElapsedMilliseconds);
                return;
            }
            var id = request.GetNamedString("req_id");
            if (id.Length > 256)
            {
                TraceCustomMethodOutcome(methodName, outcome, outcomeCode, bridgeTimer.ElapsedMilliseconds);
                return;
            }
            var service = _service;
            var origin = _origin;
            var botId = _botId;
            var response = new JsonObject();
            response.SetNamedValue("req_id", JsonValue.CreateStringValue(id));
            bool entered = false;
            try
            {
                TraceStage("parse.before");
                if (!request.ContainsKey("method") || request["method"].ValueType != JsonValueType.String ||
                    !request.ContainsKey("params") || request["params"].ValueType != JsonValueType.Object)
                {
                    outcome = "invalid_request";
                    response.SetNamedValue("error", JsonValue.CreateStringValue("INVALID_REQUEST"));
                }
                else
                {
                    var method = request.GetNamedString("method");
                    methodName = method;
                    var parameters = request["params"].Stringify();
                    TraceStage("parse.after");
                    if (string.IsNullOrWhiteSpace(method) || method.Length > 128 || parameters.Length > 16384)
                    {
                        outcome = "invalid_request";
                        response.SetNamedValue("error", JsonValue.CreateStringValue("INVALID_REQUEST"));
                    }
                    else if (!(entered = await _customRequests.WaitAsync(0)))
                    {
                        outcome = "rate_limited";
                        response.SetNamedValue("error", JsonValue.CreateStringValue("TOO_MANY_REQUESTS"));
                    }
                    else
                    {
                        TraceStage("request.create.before");
                        var function = new SendWebAppCustomRequest(botId, method, parameters);
                        TraceBridge("request", "web_app_invoke_custom_method", "dispatch", bridgeTimer.ElapsedMilliseconds);
                        TraceStage("request.create.after");
                        TraceStage("send.call.before");
                        var pending = service.SendAsync(function);
                        TraceStage("send.call.after");
                        var result = await pending;
                        TraceBridge("request", "web_app_invoke_custom_method",
                            result is CustomRequestResult ? "response" : result is Error ? "api_error" : "invalid_response",
                            bridgeTimer.ElapsedMilliseconds);
                        TraceStage("send.await.after");
                        TraceStage("response.parse.before");
                        if (result is CustomRequestResult custom &&
                            custom.Result != null && custom.Result.Length <= 65536 &&
                            JsonObject.TryParse("{\"result\":" + custom.Result + "}", out var parsed) && parsed.ContainsKey("result"))
                        {
                            outcome = "ok";
                            response.SetNamedValue("result", parsed["result"]);
                        }
                        else
                        {
                            outcome = result is Error ? "api_error" : "invalid_response";
                            if (result is Error apiError) outcomeCode = apiError.Code;
                            response.SetNamedValue("error", JsonValue.CreateStringValue(result is Error error ? error.Message : "INVALID_RESPONSE"));
                        }
                        TraceStage("response.parse.after");
                    }
                }
            }
            catch (Exception error)
            {
                outcome = "exception";
                TraceBridge("request", "web_app_invoke_custom_method", "exception", bridgeTimer.ElapsedMilliseconds);
                TraceStage("failed." + error.GetType().Name);
                response.SetNamedValue("error", JsonValue.CreateStringValue("REQUEST_FAILED"));
            }
            finally
            {
                TraceCustomMethodOutcome(methodName, outcome, outcomeCode, bridgeTimer.ElapsedMilliseconds);
                TraceBridge("request", "web_app_invoke_custom_method", "finish", bridgeTimer.ElapsedMilliseconds);
                if (entered) _customRequests.Release();
                if (ReferenceEquals(origin, _origin) && ReferenceEquals(service, _service))
                {
                    TraceStage("reply.stringify.before");
                    var reply = response.Stringify();
                    TraceStage("reply.send.before");
                    SendEvent("custom_method_invoked", reply);
                    TraceStage("reply.send.after");
                }
            }
        }
        private async System.Threading.Tasks.Task ReadClipboardAsync(string requestId)
        {
            if (_permissionPromptActive || string.IsNullOrEmpty(requestId) || requestId.Length > 128) return;
            _permissionPromptActive = true;
            var origin = _origin;
            var generation = _navigationGeneration;
            try
            {
                bool ru = Services.LocaleService.Current.Language?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true;
                var prompt = new ContentDialog
                {
                    Title = ru ? "Прочитать буфер обмена?" : "Read clipboard?",
                    Content = ru
                        ? "Мини-приложение запросило текст из буфера обмена."
                        : "This Mini App requested text from your clipboard.",
                    PrimaryButtonText = ru ? "Разрешить" : "Allow",
                    CloseButtonText = Strings.Resources.Cancel
                };
                if (await prompt.ShowAsync() != ContentDialogResult.Primary) return;
                var package = Clipboard.GetContent();
                if (package == null || !package.Contains(StandardDataFormats.Text)) return;
                var data = await package.GetTextAsync();
                if (data == null || data.Length > 16384) return;
                if (generation == _navigationGeneration && ReferenceEquals(origin, _origin))
                {
                    var response = new JsonObject();
                    response.SetNamedValue("req_id", JsonValue.CreateStringValue(requestId));
                    response.SetNamedValue("data", JsonValue.CreateStringValue(data));
                    SendEvent("clipboard_text_received", response.Stringify());
                }
            }
            catch (Exception) { }
            finally { _permissionPromptActive = false; }
        }
        private async System.Threading.Tasks.Task OpenLinkAsync(JsonObject link)
        {
            if (_linkPromptActive || _popupActive || _permissionPromptActive || _origin == null ||
                !link.ContainsKey("url") || link["url"].ValueType != JsonValueType.String) return;
            var now = DateTimeOffset.UtcNow;
            if (_openLinkUsedSinceInteraction || _lastMiniAppInteraction == DateTimeOffset.MinValue ||
                now - _lastMiniAppInteraction > TimeSpan.FromSeconds(1)) return;
            _openLinkUsedSinceInteraction = true;
            var text = link.GetNamedString("url");
            if (text.Length > 4096 || !Uri.TryCreate(text, UriKind.Absolute, out var target) ||
                !IsAllowedWebAppProtocol(target.Scheme) ||
                string.IsNullOrEmpty(target.Host) || !string.IsNullOrEmpty(target.UserInfo)) return;
            _linkPromptActive = true;
            var origin = _origin;
            try
            {
                var ru = Services.LocaleService.Current.Language?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true;
                var dialog = new ContentDialog
                {
                    Title = ru ? "Открыть ссылку?" : "Open link?",
                    Content = target.AbsoluteUri,
                    PrimaryButtonText = ru ? "Открыть" : "Open",
                    CloseButtonText = Amugram.Strings.Resources.Cancel
                };
                // Windows 10 Mobile has no dependable API to target the requested browser by identifier.
                // Keep the existing system-handler flow and do not claim try_browser support.
                if (await dialog.ShowAsync() == ContentDialogResult.Primary && ReferenceEquals(origin, _origin))
                    await Launcher.LaunchUriAsync(target);
            }
            catch (Exception) { }
            finally { _linkPromptActive = false; }
        }
        private void RegisterMiniAppInteraction()
        {
            _lastMiniAppInteraction = DateTimeOffset.UtcNow;
            _openLinkUsedSinceInteraction = false;
            RecordMiniAppEmojiGesture();
        }

        private async System.Threading.Tasks.Task SwitchInlineQueryAsync(JsonObject envelope)
        {
            if (_service == null || _origin == null || _botId == 0 ||
                _lastMiniAppInteraction == DateTimeOffset.MinValue ||
                (DateTimeOffset.UtcNow - _lastMiniAppInteraction).TotalSeconds > 10 ||
                !envelope.ContainsKey("eventData") || envelope["eventData"].ValueType != JsonValueType.String ||
                !JsonObject.TryParse(envelope.GetNamedString("eventData"), out var request) ||
                !request.ContainsKey("query") || request["query"].ValueType != JsonValueType.String)
                return;

            var query = request.GetNamedString("query", string.Empty);
            if (query.Length > 256 || System.Text.Encoding.UTF8.GetByteCount(query) > 1024) return;

            var chatTypes = new List<string>();
            if (request.ContainsKey("chat_types"))
            {
                if (request["chat_types"].ValueType != JsonValueType.Array) return;
                var values = request["chat_types"].GetArray();
                if (values.Count > 4) return;
                for (uint i = 0; i < values.Count; i++)
                {
                    if (values[(int)i].ValueType != JsonValueType.String) return;
                    var value = values.GetStringAt(i);
                    if (value != "users" && value != "bots" && value != "groups" && value != "channels") return;
                    if (!chatTypes.Contains(value)) chatTypes.Add(value);
                }
            }

            var origin = _origin;
            var generation = _navigationGeneration;
            var service = _service;
            var bot = service.GetUser(_botId);
            if (!(bot?.Type is UserTypeBot)) return;

            if (chatTypes.Count == 0)
            {
                if (_sourceChatId == 0) return;
                var response = await service.SendAsync(new GetChat(_sourceChatId));
                if (generation != _navigationGeneration || !ReferenceEquals(origin, _origin) ||
                    !ReferenceEquals(service, _service) || !(response is Chat chat)) return;

                var state = new Dictionary<string, object>
                {
                    ["switch_query"] = query,
                    ["switch_bot"] = _botId
                };
                var navigation = WindowContext.GetForCurrentView().NavigationServices.GetByFrameId("Main" + service.SessionId);
                navigation?.NavigateToChat(chat, state: state);
                return;
            }

            await Amugram.Views.Popups.SharePopup.GetForCurrentView().ShowAsync(query, bot, chatTypes,
                () => generation == _navigationGeneration && ReferenceEquals(origin, _origin) && ReferenceEquals(service, _service));
            if (generation != _navigationGeneration || !ReferenceEquals(origin, _origin) || !ReferenceEquals(service, _service)) return;
        }

        private async System.Threading.Tasks.Task TriggerHapticFeedbackAsync(JsonObject envelope)
        {
            // Telegram limits haptic feedback to a recent user interaction. This also
            // prevents a remote page from using timers to vibrate the phone repeatedly.
            if (_origin == null || _hapticFeedbackActive ||
                (DateTimeOffset.UtcNow - _lastMiniAppInteraction).TotalSeconds > 10 ||
                !envelope.ContainsKey("eventData") ||
                envelope["eventData"].ValueType != JsonValueType.String ||
                !JsonObject.TryParse(envelope.GetNamedString("eventData"), out var request) ||
                !request.ContainsKey("type") || request["type"].ValueType != JsonValueType.String)
                return;

            var feedbackType = request.GetNamedString("type", string.Empty);
            if (feedbackType != "impact" && feedbackType != "notification" && feedbackType != "selection_change")
                return;

            if (!SettingsService.Current.Notifications.InAppVibrate) return;
            var now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (_lastHapticTimestamp != 0 && now - _lastHapticTimestamp <
                MiniAppHapticCooldownMs * (double)System.Diagnostics.Stopwatch.Frequency / 1000) return;
            // Drop repeats instead of queuing delayed vibrations. The phone's
            // vibration service can return before its 200 ms pulse finishes.
            _lastHapticTimestamp = now;
            _hapticFeedbackActive = true;
            try
            {
                var service = TLContainer.Current.Resolve<Amugram.Services.IVibrationService>();
                await service.VibrateAsync();
            }
            catch (Exception exception)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.haptic_feedback.failed type=" + exception.GetType().Name);
            }
            finally
            {
                _hapticFeedbackActive = false;
            }
        }

        private bool IsAllowedWebAppProtocol(string scheme)
        {
            if (string.IsNullOrWhiteSpace(scheme) || _service?.Config == null) return false;
            var member = _service.Config.GetNamedValue("web_app_allowed_protocols");
            if (!(member?.Value is JsonValueArray protocols)) return false;
            foreach (var item in protocols.Values)
                if (item is JsonValueString value && string.Equals(value.Value, scheme, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
        private async System.Threading.Tasks.Task OpenTelegramLinkAsync(JsonObject link)
        {
            if (_linkPromptActive || _popupActive || _permissionPromptActive || _origin == null ||
                !link.ContainsKey("path_full") || link["path_full"].ValueType != JsonValueType.String) return;
            var path = link.GetNamedString("path_full");
            if (path.Length == 0 || path.Length > 4095) return;
            if (path[0] != '/') path = "/" + path;
            bool hasControl = false;
            for (int i = 0; i < path.Length; i++)
                if (char.IsControl(path[i])) { hasControl = true; break; }
            if (path.Length > 4096 || path.StartsWith("//", StringComparison.Ordinal) ||
                path.IndexOf('\\') >= 0 || hasControl ||
                !Uri.TryCreate("https://t.me" + path, UriKind.Absolute, out var target) ||
                target.Scheme != "https" || !target.Host.Equals("t.me", StringComparison.OrdinalIgnoreCase) ||
                !string.IsNullOrEmpty(target.UserInfo) || !string.IsNullOrEmpty(target.Fragment)) return;
            _linkPromptActive = true;
            var origin = _origin;
            var service = _service;
            var generation = _navigationGeneration;
            bool Current() => generation == _navigationGeneration && ReferenceEquals(origin, _origin) && ReferenceEquals(service, _service);
            bool forceRequest = link.ContainsKey("force_request") && link["force_request"].ValueType == JsonValueType.Boolean &&
                link.GetNamedBoolean("force_request");
            try
            {
                var ru = Services.LocaleService.Current.Language?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true;
                var dialog = new ContentDialog
                {
                    Title = ru ? "Открыть ссылку Telegram?" : "Open Telegram link?",
                    Content = "t.me" + target.AbsolutePath,
                    PrimaryButtonText = ru ? "Открыть" : "Open",
                    CloseButtonText = Amugram.Strings.Resources.Cancel
                };
                if (await dialog.ShowAsync() == ContentDialogResult.Primary && Current() && service != null)
                {
                    // Sticker links support an explicit cache bypass in TDLib.
                    // Show their popup without navigating away from the Mini App.
                    if (forceRequest)
                    {
                        var type = await service.SendAsync(new GetInternalLinkType(target.AbsoluteUri));
                        if (!Current()) return;
                        if (type is InternalLinkTypeStickerSet sticker && !string.IsNullOrEmpty(sticker.StickerSetName))
                        {
                            var result = await service.SendAsync(new SearchStickerSet(sticker.StickerSetName, true));
                            if (!Current()) return;
                            if (result is StickerSet set)
                                await Amugram.Views.Popups.StickerSetPopup.GetForCurrentView().ShowAsync(set.Id);
                            else
                                await Amugram.Controls.MessagePopup.ShowAsync(Amugram.Strings.Resources.LinkNotFound, Amugram.Strings.Resources.AppName, Amugram.Strings.Resources.OK);
                            return;
                        }
                    }
                    var navigation = Amugram.Navigation.BootStrapper.Current?.NavigationService;
                    if (navigation != null && Current())
                        Amugram.Common.MessageHelper.OpenTelegramUrl(service, navigation, target, _sourceChatId);
                }
            }
            catch (Exception) { }
            finally { _linkPromptActive = false; }
        }
        private async System.Threading.Tasks.Task ShowPopupAsync(JsonObject popup)
        {
            if (_popupActive || _permissionPromptActive || _linkPromptActive || _origin == null ||
                !popup.ContainsKey("message") || popup["message"].ValueType != JsonValueType.String ||
                !popup.ContainsKey("buttons") || popup["buttons"].ValueType != JsonValueType.Array) return;
            var message = popup.GetNamedString("message");
            var title = popup.ContainsKey("title") && popup["title"].ValueType == JsonValueType.String
                ? popup.GetNamedString("title") : string.Empty;
            var buttons = popup["buttons"].GetArray();
            if (string.IsNullOrWhiteSpace(message) || message.Length > 256 || title.Length > 64 ||
                buttons.Count < 1 || buttons.Count > 3) return;
            var ids = new HashSet<string>();
            var labels = new List<string>();
            var buttonIds = new List<string>();
            var destructive = new List<bool>();
            for (uint i = 0; i < buttons.Count; i++)
            {
                if (buttons[(int)i].ValueType != JsonValueType.Object) return;
                var button = buttons.GetObjectAt(i);
                if (!button.ContainsKey("type") || button["type"].ValueType != JsonValueType.String ||
                    !button.ContainsKey("id") || button["id"].ValueType != JsonValueType.String) return;
                var id = button.GetNamedString("id");
                var type = button.GetNamedString("type");
                if (!ids.Add(id) || id.Length > 64) return;
                string label;
                switch (type)
                {
                    case "ok": label = Amugram.Strings.Resources.OK; break;
                    case "close": label = Amugram.Strings.Resources.Close; break;
                    case "cancel": label = Amugram.Strings.Resources.Cancel; break;
                    case "default":
                    case "destructive":
                        if (!button.ContainsKey("text") || button["text"].ValueType != JsonValueType.String) return;
                        label = button.GetNamedString("text");
                        if (string.IsNullOrWhiteSpace(label) || label.Length > 64) return;
                        break;
                    default: return;
                }
                labels.Add(label);
                buttonIds.Add(id);
                destructive.Add(type == "destructive");
            }
            var now = DateTimeOffset.UtcNow;
            while (_popupTimes.Count > 0 && (now - _popupTimes.Peek()).TotalSeconds >= 3)
                _popupTimes.Dequeue();
            if (_popupTimes.Count >= 3) return;
            _popupTimes.Enqueue(now);
            _popupActive = true;
            var origin = _origin;
            string chosen = null;
            try
            {
                var body = new StackPanel();
                body.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) });
                bool horizontal = labels.Count == 2 && labels[0].Length + labels[1].Length <= 18;
                var actions = new StackPanel { Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical };
                var dialog = new ContentDialog { Title = title, Content = body };
                for (int i = 0; i < labels.Count; i++)
                {
                    var id = buttonIds[i];
                    var action = new Button { Content = labels[i], HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 8, 8) };
                    if (destructive[i])
                        action.Foreground = new SolidColorBrush(Windows.UI.Colors.Red);
                    action.Click += (sender, args) => { chosen = id; dialog.Hide(); };
                    actions.Children.Add(action);
                }
                body.Children.Add(actions);
                await dialog.ShowAsync();
            }
            catch (Exception) { }
            finally
            {
                if (ReferenceEquals(origin, _origin))
                {
                    var result = new JsonObject();
                    if (chosen != null) result.SetNamedValue("button_id", JsonValue.CreateStringValue(chosen));
                    SendEvent("popup_closed", result.Stringify());
                }
                _popupActive = false;
            }
        }
        private async System.Threading.Tasks.Task RequestFileDownloadAsync(JsonObject request)
        {
            if (_fileDownloadPromptActive || _service == null || _origin == null) return;
            var origin = _origin;
            var service = _service;
            var botId = _botId;
            var generation = _navigationGeneration;
            _fileDownloadPromptActive = true;
            var downloadStarted = false;
            try
            {
                if (request == null || !request.ContainsKey("url") || !request.ContainsKey("file_name") ||
                    request["url"].ValueType != JsonValueType.String || request["file_name"].ValueType != JsonValueType.String)
                    return;

                var address = request.GetNamedString("url");
                var fileName = request.GetNamedString("file_name");
                if (string.IsNullOrWhiteSpace(address) || address.Length > 8192 ||
                    !Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
                    !string.IsNullOrEmpty(uri.UserInfo) || !IsSafeMiniAppDownloadFileName(fileName))
                    return;

                var validation = await service.SendAsync(new CheckWebAppFileDownload(botId, fileName, address));
                if (!IsCurrentMiniAppRequest(origin, service, generation)) return;
                if (!(validation is Ok)) return;

                var bot = service.GetUser(botId);
                var botName = !string.IsNullOrWhiteSpace(bot?.FirstName) ? bot.FirstName : Strings.Resources.AppName;
                var prompt = new ContentDialog
                {
                    Title = Amugram.Strings.Resources.WebAppDownloadTitle,
                    Content = string.Format(Amugram.Strings.Resources.WebAppDownloadPrompt, fileName, botName),
                    PrimaryButtonText = Amugram.Strings.Resources.Save,
                    CloseButtonText = Amugram.Strings.Resources.Cancel
                };
                if (await prompt.ShowAsync() != ContentDialogResult.Primary ||
                    !IsCurrentMiniAppRequest(origin, service, generation)) return;

                var extension = System.IO.Path.GetExtension(fileName);
                if (string.IsNullOrEmpty(extension) || extension.Length > 16 || extension.IndexOfAny(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }) >= 0)
                    extension = ".dat";

                var picker = new FileSavePicker
                {
                    SuggestedStartLocation = PickerLocationId.Downloads,
                    SuggestedFileName = fileName
                };
                picker.FileTypeChoices.Add(Amugram.Strings.Resources.SaveToDownloads, new[] { extension });
                var destination = await picker.PickSaveFileAsync();
                if (destination == null || !IsCurrentMiniAppRequest(origin, service, generation)) return;

                var operation = new BackgroundDownloader().CreateDownload(uri, destination).StartAsync();
                downloadStarted = true;
                SendEvent("file_download_requested", "{\"status\":\"downloading\"}");
                await operation;
                ShowMiniAppFileDownloadToast(true);
            }
            catch (Exception exception)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.file_download.failed type=" + exception.GetType().Name);
                if (downloadStarted) ShowMiniAppFileDownloadToast(false);
            }
            finally
            {
                _fileDownloadPromptActive = false;
                if (!downloadStarted && IsCurrentMiniAppRequest(origin, service, generation))
                    SendEvent("file_download_requested", "{\"status\":\"cancelled\"}");
            }
        }

        private async System.Threading.Tasks.Task RequestChatAsync(JsonObject request)
        {
            if (_requestChatPromptActive || _service == null || _origin == null) return;
            var origin = _origin;
            var service = _service;
            var botId = _botId;
            var generation = _navigationGeneration;
            string requestId = null;
            _requestChatPromptActive = true;
            try
            {
                if (request == null || !request.ContainsKey("req_id") || request["req_id"].ValueType != JsonValueType.String)
                    return;
                requestId = request.GetNamedString("req_id");
                if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 256 || !IsCurrentMiniAppRequest(origin, service, generation))
                    return;

                var prepared = await service.SendAsync(new GetPreparedKeyboardButton(botId, requestId));
                if (!IsCurrentMiniAppRequest(origin, service, generation)) return;
                var button = prepared as KeyboardButton;
                var peerRequest = button?.Type as KeyboardButtonTypeRequestChat;
                if (peerRequest == null)
                {
                    SendRequestChatResult("requested_chat_failed", requestId, "REQUEST_FAILED");
                    return;
                }

                var bot = service.GetUser(botId);
                var botName = !string.IsNullOrWhiteSpace(bot?.FirstName) ? bot.FirstName : Strings.Resources.AppName;
                var selected = await Popups.SharePopup.PickRequestChatAsync(service, botId, requestId, peerRequest, Strings.Resources.SelectChat);
                if (!IsCurrentMiniAppRequest(origin, service, generation)) return;
                if (selected == null)
                {
                    SendRequestChatResult("requested_chat_failed", requestId, null);
                    return;
                }

                var chatName = !string.IsNullOrWhiteSpace(selected.Title) ? selected.Title : selected.Id.ToString();
                var english = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en";
                var rights = GetRequestedChatRights(peerRequest, english);
                var body = english
                    ? "Share \"" + chatName + "\" with " + botName + "?" +
                      (peerRequest.BotIsMember ? string.Empty : "\n\nTelegram may add the bot to this chat.") +
                      (rights.Count == 0 ? string.Empty : "\n\nRequested administrator rights for the bot:\n• " + string.Join("\n• ", rights))
                    : "Передать чат «" + chatName + "» боту «" + botName + "»?" +
                      (peerRequest.BotIsMember ? string.Empty : "\n\nTelegram может добавить бота в этот чат.") +
                      (rights.Count == 0 ? string.Empty : "\n\nЗапрошенные права администратора для бота:\n• " + string.Join("\n• ", rights));
                var prompt = new ContentDialog
                {
                    Title = english ? "Share chat with bot?" : "Передать чат боту?",
                    Content = body,
                    PrimaryButtonText = english ? "Share chat" : "Передать чат",
                    CloseButtonText = Strings.Resources.Cancel
                };
                var confirmation = await prompt.ShowAsync();
                if (!IsCurrentMiniAppRequest(origin, service, generation)) return;
                if (confirmation != ContentDialogResult.Primary)
                {
                    SendRequestChatResult("requested_chat_failed", requestId, null);
                    return;
                }

                // The picker performed onlyCheck:true before this explicit confirmation. Recheck
                // origin/navigation immediately before the side-effecting call as well.
                var shared = await service.SendAsync(new ShareChatWithBot(
                    new KeyboardButtonSourceWebApp(botId, requestId), peerRequest.Id, selected.Id, false));
                if (!IsCurrentMiniAppRequest(origin, service, generation)) return;
                if (shared is Ok)
                {
                    SendRequestChatResult("requested_chat_sent", requestId, null);
                }
                else
                {
                    SendRequestChatResult("requested_chat_failed", requestId, "REQUEST_FAILED");
                }
            }
            catch (Exception exception)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.request_chat.failed type=" + exception.GetType().Name);
                if (requestId != null && IsCurrentMiniAppRequest(origin, service, generation))
                    SendRequestChatResult("requested_chat_failed", requestId, "REQUEST_FAILED");
            }
            finally
            {
                _requestChatPromptActive = false;
            }
        }

        private static System.Collections.Generic.List<string> GetRequestedChatRights(KeyboardButtonTypeRequestChat request, bool english)
        {
            var rights = new System.Collections.Generic.List<string>();
            var value = request.BotAdministratorRights;
            if (value == null) return rights;
            if (value.CanManageChat) rights.Add(english ? "Manage chat" : "Управление чатом");
            if (value.CanChangeInfo) rights.Add(english ? "Change chat info" : "Изменение информации о чате");
            if (value.CanPostMessages) rights.Add(english ? "Post messages" : "Публикация сообщений");
            if (value.CanEditMessages) rights.Add(english ? "Edit messages" : "Изменение сообщений");
            if (value.CanDeleteMessages) rights.Add(english ? "Delete messages" : "Удаление сообщений");
            if (value.CanInviteUsers) rights.Add(english ? "Invite users" : "Приглашение пользователей");
            if (value.CanRestrictMembers) rights.Add(english ? "Restrict members" : "Ограничение участников");
            if (value.CanPinMessages) rights.Add(english ? "Pin messages" : "Закрепление сообщений");
            if (value.CanManageTopics) rights.Add(english ? "Manage topics" : "Управление темами");
            if (value.CanPromoteMembers) rights.Add(english ? "Promote administrators" : "Назначение администраторов");
            if (value.CanManageVideoChats) rights.Add(english ? "Manage video chats" : "Управление видеочатами");
            if (value.CanPostStories) rights.Add(english ? "Post stories" : "Публикация историй");
            if (value.CanEditStories) rights.Add(english ? "Edit stories" : "Изменение историй");
            if (value.CanDeleteStories) rights.Add(english ? "Delete stories" : "Удаление историй");
            if (value.CanManageDirectMessages) rights.Add(english ? "Manage direct messages" : "Управление личными сообщениями");
            if (value.CanManageTags) rights.Add(english ? "Manage tags" : "Управление метками");
            if (value.CanSendWelcomeMessages) rights.Add(english ? "Send welcome messages" : "Отправка приветственных сообщений");
            if (value.IsAnonymous) rights.Add(english ? "Remain anonymous" : "Анонимность");
            return rights;
        }

        private void SendRequestChatResult(string eventName, string requestId, string error)
        {
            var data = new JsonObject();
            data["req_id"] = JsonValue.CreateStringValue(requestId);
            if (error != null) data["error"] = JsonValue.CreateStringValue(error);
            SendEvent(eventName, data.Stringify());
        }

        private static void ShowMiniAppFileDownloadToast(bool succeeded)
        {
            try
            {
                var content = ToastNotificationManager.GetTemplateContent(ToastTemplateType.ToastText02);
                var textNodes = content.GetElementsByTagName("text");
                textNodes[0].AppendChild(content.CreateTextNode(succeeded
                    ? Amugram.Strings.Resources.WebAppDownloadCompleteTitle
                    : Amugram.Strings.Resources.WebAppDownloadFailedTitle));
                textNodes[1].AppendChild(content.CreateTextNode(succeeded
                    ? Amugram.Strings.Resources.WebAppDownloadCompletePrompt
                    : Amugram.Strings.Resources.WebAppDownloadFailedPrompt));
                ToastNotificationManager.CreateToastNotifier("App").Show(new ToastNotification(content));
            }
            catch (Exception exception)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.file_download.toast_failed type=" + exception.GetType().Name);
            }
        }

        private bool IsCurrentMiniAppRequest(Uri origin, IProtoService service, int generation)
        {
            return generation == _navigationGeneration && ReferenceEquals(origin, _origin) && ReferenceEquals(service, _service);
        }

        private static bool IsSafeMiniAppDownloadFileName(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 255 || fileName == "." || fileName == "..") return false;
            for (var index = 0; index < fileName.Length; index++)
            {
                var character = fileName[index];
                if (character < 32 || character == 127 || character == '/' || character == '\\' || character == ':' ||
                    character == '*' || character == '?' || character == '"' || character == '<' || character == '>' || character == '|') return false;
            }
            return true;
        }

        private async System.Threading.Tasks.Task RequestWriteAccessAsync()
        {
            if (_permissionPromptActive || _popupActive || _linkPromptActive || _service == null || _origin == null) return;
            _permissionPromptActive = true;
            var service = _service;
            var origin = _origin;
            var botId = _botId;
            var allowed = false;
            try
            {
                var access = await service.SendAsync(new CanBotSendMessages(botId));
                if (!ReferenceEquals(origin, _origin) || !ReferenceEquals(service, _service)) return;
                if (access is Ok) allowed = true;
                else if (access is Error error && error.Code == 404)
                {
                    var ru = Services.LocaleService.Current.Language?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true;
                    var prompt = new ContentDialog
                    {
                        Title = ru ? "Разрешить сообщения?" : "Allow messages?",
                        Content = ru ? "Разрешить боту этого приложения (" + origin.Host + ") отправлять вам сообщения?" : "Allow the bot for this app (" + origin.Host + ") to send you messages?",
                        PrimaryButtonText = Amugram.Strings.Resources.OK,
                        CloseButtonText = Amugram.Strings.Resources.Cancel
                    };
                    if (await prompt.ShowAsync() == ContentDialogResult.Primary &&
                        ReferenceEquals(origin, _origin) && ReferenceEquals(service, _service))
                        allowed = await service.SendAsync(new AllowBotToSendMessages(botId)) is Ok;
                }
            }
            catch (Exception) { }
            finally
            {
                _permissionPromptActive = false;
                if (ReferenceEquals(origin, _origin) && ReferenceEquals(service, _service))
                    SendEvent("write_access_requested", allowed ? "{\"status\":\"allowed\"}" : "{\"status\":\"cancelled\"}");
            }
        }
        private async System.Threading.Tasks.Task RequestPhoneAsync()
        {
            if (_permissionPromptActive || _popupActive || _linkPromptActive || _service == null || _origin == null) return;
            _permissionPromptActive = true;
            var service = _service;
            var origin = _origin;
            var botId = _botId;
            var sent = false;
            try
            {
                var ru = Services.LocaleService.Current.Language?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true;
                var prompt = new ContentDialog
                {
                    Title = ru ? "Поделиться номером?" : "Share phone number?",
                    Content = ru ? "Отправить ваш номер телефона боту этого приложения (" + origin.Host + ")?" : "Send your phone number to the bot for this app (" + origin.Host + ")?",
                    PrimaryButtonText = ru ? "Поделиться" : "Share",
                    CloseButtonText = Amugram.Strings.Resources.Cancel
                };
                if (await prompt.ShowAsync() == ContentDialogResult.Primary &&
                    ReferenceEquals(origin, _origin) && ReferenceEquals(service, _service))
                {
                    var me = await service.SendAsync(new GetMe()) as Telegram.Td.Api.User;
                    var chat = await service.SendAsync(new CreatePrivateChat(botId, false)) as Chat;
                    if (me != null && !string.IsNullOrEmpty(me.PhoneNumber) && chat != null &&
                        ReferenceEquals(origin, _origin) && ReferenceEquals(service, _service))
                    {
                        var contact = new Contact(me.PhoneNumber, me.FirstName, me.LastName, string.Empty, me.Id);
                        var result = await service.SendAsync(new SendMessage(chat.Id, null, null,
                            Amugram.Common.TdExtensions.CreateLegacyMessageSendOptions(false, false, null),
                            null, new InputMessageContact(contact)));
                        sent = result is Message;
                    }
                }
            }
            catch (Exception) { }
            finally
            {
                _permissionPromptActive = false;
                if (ReferenceEquals(origin, _origin) && ReferenceEquals(service, _service))
                    SendEvent("phone_requested", sent ? "{\"status\":\"sent\"}" : "{\"status\":\"cancelled\"}");
            }
        }

        private static bool TryColor(JsonObject obj, string key, out Color color)
        {
            color = default(Color);
            if (!obj.ContainsKey(key) || obj[key].ValueType != JsonValueType.String) return false;
            var value = obj.GetNamedString(key);
            if (value.Length != 7 || value[0] != '#' ||
                !byte.TryParse(value.Substring(1, 2), System.Globalization.NumberStyles.HexNumber, null, out var r) ||
                !byte.TryParse(value.Substring(3, 2), System.Globalization.NumberStyles.HexNumber, null, out var g) ||
                !byte.TryParse(value.Substring(5, 2), System.Globalization.NumberStyles.HexNumber, null, out var b)) return false;
            color = Color.FromArgb(255, r, g, b);
            return true;
        }

        private void BootBackRequested(object sender, HandledRoutedEventArgs args)
        {
            if (_origin == null || args.Handled) return;
            // BootStrapper raises this before any frame handles Back. Its own
            // SystemNavigationManager handler is registered before this page.
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.back.dispatch");
            OnBackRequested(args);
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.back.result handled=" +
                (args.Handled ? "1" : "0"));
        }

        public void OnBackRequested(HandledRoutedEventArgs args)
        {
            if (_origin == null) return;
            if (_dismissClosePrompt != null)
            {
                args.Handled = true;
                _dismissClosePrompt();
                return;
            }
            if (_backEnabled && HasLiveMiniAppTransport())
            {
                args.Handled = true;
                SendEvent("back_button_pressed", "null");
                return;
            }
            if (!_needCloseConfirmation)
            {
                if (_nativeMemoryPressureFailure) TraceBridge("lifecycle", null, "back_after_guard");
                return;
            }
            args.Handled = true;
            var ignored = CloseAsync(true);
        }

        private bool HasLiveMiniAppTransport()
        {
#if VENETIUM_MINIAPP
            if (_nativeView != null) return true;
#endif
            return _web != null && _web.Visibility == Visibility.Visible;
        }

        private void ResetCloseConfirmation()
        {
            // A failed or replaced document no longer owns unsaved state.
            _needCloseConfirmation = false;
            _backEnabled = false;
            _dismissClosePrompt?.Invoke();
        }

        private async System.Threading.Tasks.Task CloseAsync(bool confirm)
        {
            if (_origin == null || Frame?.CanGoBack != true) return;
            if (!confirm || !_needCloseConfirmation)
            {
                Frame.GoBack();
                return;
            }
            if (_closePromptActive || _popupActive || _permissionPromptActive || _linkPromptActive) return;
            _closePromptActive = true;
            var origin = _origin;
            var generation = _navigationGeneration;
            try
            {
                if (await ShowClosePromptAsync() &&
                    generation == _navigationGeneration &&
                    ReferenceEquals(origin, _origin) && Frame?.CanGoBack == true)
                    Frame.GoBack();
            }
            catch (Exception) { }
            finally { _closePromptActive = false; }
        }
        private async System.Threading.Tasks.Task<bool> ShowClosePromptAsync()
        {
            var window = Window.Current;
            if (window == null) return false;
            var result = new System.Threading.Tasks.TaskCompletionSource<bool>();
            var overlay = new Grid
            {
                Background = new SolidColorBrush(Color.FromArgb(153, 0, 0, 0)),
                Width = window.Bounds.Width,
                Height = window.Bounds.Height
            };
            var card = new Border
            {
                Style = (Style)Resources["MiniAppCloseCardStyle"],
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 340,
                Margin = new Thickness(16),
                Padding = new Thickness(20),
                CornerRadius = new CornerRadius(16)
            };
            var content = new StackPanel();
            content.Children.Add(new TextBlock
            {
                Text = Services.LocaleService.Current.GetString("Additional.MiniAppCloseTitle"),
                Style = (Style)Resources["MiniAppCloseTextStyle"],
                FontSize = 18,
                TextWrapping = TextWrapping.Wrap
            });
            content.Children.Add(new TextBlock
            {
                Text = Services.LocaleService.Current.GetString("Additional.MiniAppResetChanges"),
                Style = (Style)Resources["MiniAppCloseTextStyle"],
                Margin = new Thickness(0, 8, 0, 12),
                TextWrapping = TextWrapping.Wrap
            });
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new Button { Content = Amugram.Strings.Resources.Cancel, MinWidth = 80, MinHeight = 40, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 8, 0) };
            var close = new Button { Content = Amugram.Strings.Resources.Close, MinWidth = 80, MinHeight = 40, Padding = new Thickness(12, 4, 12, 4) };
            cancel.Click += (sender, args) => result.TrySetResult(false);
            close.Click += (sender, args) => result.TrySetResult(true);
            buttons.Children.Add(close);
            buttons.Children.Add(cancel);
            content.Children.Add(buttons);
            card.Child = content;
            overlay.Children.Add(card);
            var popup = new Windows.UI.Xaml.Controls.Primitives.Popup { Child = overlay, IsLightDismissEnabled = false };
            void Resize(object sender, WindowSizeChangedEventArgs args)
            {
                overlay.Width = args.Size.Width;
                overlay.Height = args.Size.Height;
            }
            void Dismiss() => result.TrySetResult(false);
            void Closed(object sender, object args) => Dismiss();
            _dismissClosePrompt = Dismiss;
            window.SizeChanged += Resize;
            popup.Closed += Closed;
            try
            {
                popup.IsOpen = true;
                cancel.Focus(FocusState.Programmatic);
                return await result.Task;
            }
            finally
            {
                _dismissClosePrompt = null;
                window.SizeChanged -= Resize;
                popup.Closed -= Closed;
                popup.IsOpen = false;
                popup.Child = null;
            }
        }
        private void SendTheme()
        {
            var colors = Amugram.Common.MiniAppTheme.Create();
            ApplyMiniAppButtonColors(_mainButton, _mainButtonSettings, colors);
            ApplyMiniAppButtonColors(_secondaryButton, _secondaryButtonSettings, colors);
            string Hex(int color) => "#" + (color & 0xFFFFFF).ToString("x6");
            var theme = new JsonObject();
            void SetColor(string key, int color) => theme.SetNamedValue(key, JsonValue.CreateStringValue(Hex(color)));
            SetColor("bg_color", colors.BackgroundColor);
            SetColor("secondary_bg_color", colors.SecondaryBackgroundColor);
            SetColor("header_bg_color", colors.HeaderBackgroundColor);
            SetColor("bottom_bar_bg_color", colors.BottomBarBackgroundColor);
            SetColor("section_bg_color", colors.SectionBackgroundColor);
            SetColor("section_separator_color", colors.SectionSeparatorColor);
            SetColor("section_header_text_color", colors.SectionHeaderTextColor);
            SetColor("subtitle_text_color", colors.SubtitleTextColor);
            SetColor("destructive_text_color", colors.DestructiveTextColor);
            SetColor("accent_text_color", colors.AccentTextColor);
            SetColor("text_color", colors.TextColor);
            SetColor("hint_color", colors.HintColor);
            SetColor("link_color", colors.LinkColor);
            SetColor("button_color", colors.ButtonColor);
            SetColor("button_text_color", colors.ButtonTextColor);
            var payload = new JsonObject();
            payload.SetNamedValue("theme_params", theme);
            SendEvent("theme_changed", payload.Stringify());
        }

        private static bool TryGetMiniAppBackgroundColor(JsonObject data, out Color color, out string colorKey)
        {
            color = default(Color);
            colorKey = null;
            if (data == null) return false;

            if (data.ContainsKey("color"))
            {
                if (data["color"].ValueType != JsonValueType.String) return false;
                var value = data.GetNamedString("color", string.Empty);
                if (value.Length != 7 || value[0] != '#') return false;
                if (!TryParseHexByte(value, 1, out var red) || !TryParseHexByte(value, 3, out var green) ||
                    !TryParseHexByte(value, 5, out var blue)) return false;
                color = Color.FromArgb(255, red, green, blue);
                return true;
            }

            if (!data.ContainsKey("color_key") || data["color_key"].ValueType != JsonValueType.String) return false;
            colorKey = data.GetNamedString("color_key", string.Empty);
            var theme = Amugram.Common.MiniAppTheme.Create();
            int rgb;
            switch (colorKey)
            {
                case "bg_color": rgb = theme.BackgroundColor; break;
                case "secondary_bg_color": rgb = theme.SecondaryBackgroundColor; break;
                case "bottom_bar_bg_color": rgb = theme.BottomBarBackgroundColor; break;
                default: rgb = -1; break;
            }
            if (rgb < 0)
            {
                colorKey = null;
                return false;
            }
            color = Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            return true;
        }

        private static Color ToMiniAppColor(int rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

        private void ApplyMiniAppHeaderColor(Color color)
        {
            if (_miniAppHeader == null) return;
            _miniAppHeader.Background = new SolidColorBrush(color);
            // Keep the title and back control readable against the requested color.
            var foreground = (299 * color.R + 587 * color.G + 114 * color.B) >= 145000 ? Colors.Black : Colors.White;
            var brush = new SolidColorBrush(foreground);
            if (_headerTitle != null) _headerTitle.Foreground = brush;
            if (_miniAppHeaderBack != null) _miniAppHeaderBack.Foreground = brush;
            if (_miniAppRefreshIcon != null) _miniAppRefreshIcon.Foreground = brush;
        }

        private void ResetMiniAppHeaderColor()
        {
            if (_miniAppHeader == null) return;
            _miniAppHeader.ClearValue(Panel.BackgroundProperty);
            _headerTitle?.ClearValue(TextBlock.ForegroundProperty);
            _miniAppHeaderBack?.ClearValue(Control.ForegroundProperty);
            _miniAppRefreshIcon?.ClearValue(IconElement.ForegroundProperty);
        }

        private static bool TryParseHexByte(string value, int start, out byte result)
        {
            result = 0;
            int high = HexValue(value[start]);
            int low = HexValue(value[start + 1]);
            if (high < 0 || low < 0) return false;
            result = (byte)((high << 4) | low);
            return true;
        }

        private static int HexValue(char value)
        {
            if (value >= '0' && value <= '9') return value - '0';
            if (value >= 'a' && value <= 'f') return value - 'a' + 10;
            if (value >= 'A' && value <= 'F') return value - 'A' + 10;
            return -1;
        }

        private void EnterMiniAppFullscreen()
        {
            try
            {
                var view = ApplicationView.GetForCurrentView();
                if (view.IsFullScreenMode)
                {
                    SendEvent("fullscreen_failed", "{\"error\":\"ALREADY_FULLSCREEN\"}");
                    return;
                }
                if (view.TryEnterFullScreenMode() && view.IsFullScreenMode)
                {
                    _miniAppEnteredFullscreen = true;
                    // This host uses the entire window, with no background surface to blur.
                    SendEvent("fullscreen_changed", "{\"is_fullscreen\":true,\"blur_enabled\":false}");
                    return;
                }
            }
            catch (Exception)
            {
            }
            SendEvent("fullscreen_failed", "{\"error\":\"UNSUPPORTED\"}");
        }

        private void ExitMiniAppFullscreen()
        {
            try
            {
                var view = ApplicationView.GetForCurrentView();
                // Never exit a fullscreen mode that this Mini App did not enter.
                if (_miniAppEnteredFullscreen && view.IsFullScreenMode) view.ExitFullScreenMode();
                if (_miniAppEnteredFullscreen && view.IsFullScreenMode)
                {
                    SendEvent("fullscreen_failed", "{\"error\":\"UNSUPPORTED\"}");
                    return;
                }
                _miniAppEnteredFullscreen = false;
                SendEvent("fullscreen_changed", "{\"is_fullscreen\":false}");
            }
            catch (Exception)
            {
                SendEvent("fullscreen_failed", "{\"error\":\"UNSUPPORTED\"}");
            }
        }

        private void RestoreMiniAppFullscreen()
        {
            if (!_miniAppEnteredFullscreen) return;
            try
            {
                var view = ApplicationView.GetForCurrentView();
                if (view.IsFullScreenMode)
                    view.ExitFullScreenMode();
                if (!view.IsFullScreenMode)
                    _miniAppEnteredFullscreen = false;
            }
            catch (Exception)
            {
            }
        }
        private void SendViewport(bool force = false)
        {
            var viewportHeight = _web?.ActualHeight ?? 0;
#if VENETIUM_MINIAPP
            if (_nativeView != null) viewportHeight = (_nativeView.Root as FrameworkElement)?.ActualHeight ?? 0;
#endif
            if (viewportHeight <= 0)
            {
                if (System.Threading.Interlocked.Increment(ref _viewportTraceCount) <= 8)
                    Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.viewport.skipped height=" + (int)viewportHeight);
                return;
            }
            if (!force && Math.Abs(_lastHeight - viewportHeight) < 1) return;
            _lastHeight = viewportHeight;
            if (System.Threading.Interlocked.Increment(ref _viewportTraceCount) <= 8)
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.viewport.sent height=" + (int)_lastHeight);
            SendEvent("viewport_changed", "{\"height\":" + (int)_lastHeight + ",\"is_state_stable\":true,\"is_expanded\":true}");
        }

        private void AttachWindowVisibility()
        {
            var window = Window.Current;
            if (window == null) return;
            if (_visibilityHandlerAttached)
                window.VisibilityChanged -= WindowVisibilityChanged;
            _miniAppWindowVisible = window.Visible;
            window.VisibilityChanged += WindowVisibilityChanged;
            _visibilityHandlerAttached = true;
        }

        private void WindowVisibilityChanged(object sender, VisibilityChangedEventArgs e)
        {
            if (!_visibilityHandlerAttached || _origin == null || e.Visible == _miniAppWindowVisible) return;
            _miniAppWindowVisible = e.Visible;
            Amugram.Common.StartupDiagnostics.TraceImmediate(e.Visible
                ? "miniapp.lifecycle.activated"
                : "miniapp.lifecycle.deactivated");
            SendEvent(e.Visible ? "activated" : "deactivated", "null");
        }

        private async void SendEvent(string name, string json)
        {
            if (_origin == null) return;
            TraceBridge("out", name, "send");
            try
            {
#if VENETIUM_MINIAPP
                if (_nativeView != null) { _nativeView.SendEvent(name, json); return; }
#endif
                if (_web == null) return;
                await _web.InvokeScriptAsync("eval", new[] { "window.Telegram && window.Telegram.WebView && window.Telegram.WebView.receiveEvent('" + name + "'," + json + ");" });
            }
            catch (Exception error)
            {
                TraceBridge("out", name, "failed");
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.bridge.send.failed type=" + error.GetType().Name);
            }
        }

        private void NavigationStarting(WebView sender, WebViewNavigationStartingEventArgs e)
        {
            if (!ReferenceEquals(sender, _web)) { e.Cancel = true; return; }
            Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigation_starting.enter");
            try
            {
                if (!IsSameHttpsOrigin(e.Uri, _origin))
                {
                    e.Cancel = true;
                    var reason = e.Uri == null ? "missing_uri" : _origin == null ? "missing_origin" :
                        !string.Equals(e.Uri.Scheme, "https", StringComparison.OrdinalIgnoreCase) ? "scheme" : "authority";
                    Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigation_starting.cancelled reason=" + reason);
                    // Cancellation may not produce NavigationCompleted on Mobile.
                    _web.Visibility = Visibility.Collapsed;
                    ShowErrorPanel();
                    return;
                }
                CancelMiniAppPendingActions();
                StopMiniAppAccelerometer(false);
                StopMiniAppGyroscope(false);
                StopMiniAppOrientation(false);
                _orientationLock.SetLocked(false);
                var generation = ++_navigationGeneration;
                _longScriptReported = false;
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigation_starting.proxy_register");
                sender.AddWebAllowedObject("TelegramWebviewProxy", new TelegramMiniAppProxy((name, data) =>
                {
                    if (System.Threading.Interlocked.Exchange(ref _proxyCallbackEntryReported, 1) == 0)
                        Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.proxy_callback.enter");
                    try
                    {
                        var envelope = new JsonObject();
                        envelope.SetNamedValue("eventType", JsonValue.CreateStringValue(name));
                        envelope.SetNamedValue("eventData", JsonValue.CreateStringValue(data));
                        var message = envelope.Stringify();
                        var expectedOrigin = _origin;
                        var ignored = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                        {
                            try
                            {
                                if (generation == _navigationGeneration && expectedOrigin != null && ReferenceEquals(expectedOrigin, _origin))
                                {
                                    Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.proxy_callback.dispatch");
                                    HandleBridgeEvent(message);
                                }
                            }
                            catch (Exception)
                            {
                                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.proxy_callback.dispatch_failed");
                            }
                        });
                    }
                    catch (Exception)
                    {
                        Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.proxy_callback.failed");
                    }
                }));
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigation_starting.proxy_registered");
            }
            catch (Exception)
            {
                Amugram.Common.StartupDiagnostics.TraceImmediate("miniapp.navigation_starting.failed");
                try { e.Cancel = true; } catch (Exception) { }
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            TraceBridge("lifecycle", null, "close");
            try { CloseMiniAppPage(); }
            finally
            {
                _constrainedMiniApp = false;
                ReleaseMiniAppMemoryScope();
                DetachPageHandlers();
                Content = null;
                Header = null;
                SchedulePostCloseMemorySamples();
            }
        }

        private void CloseMiniAppPage()
        {
#if VENETIUM_MINIAPP
            StopManagedMemorySamples();
#endif
            _lastHapticTimestamp = 0;
            CancelMiniAppPendingActions();
            StopMiniAppAccelerometer(false);
            StopMiniAppGyroscope(false);
            StopMiniAppOrientation(false);
            _orientationLock.SetLocked(false);
            RestoreMiniAppFullscreen();
            if (_visibilityHandlerAttached && Window.Current != null)
                Window.Current.VisibilityChanged -= WindowVisibilityChanged;
            _visibilityHandlerAttached = false;
            _dismissClosePrompt?.Invoke();
            ++_navigationGeneration;
            _origin = null;
            _location.Reset();
            _lastMiniAppInteraction = DateTimeOffset.MinValue;
            _canonicalMiniAppLink = null;
            ClearMiniAppEmojiStatus();
            _layout.ClearValue(Panel.BackgroundProperty);
            _settingsBar.ClearValue(Panel.BackgroundProperty);
            _buttonBar.ClearValue(Panel.BackgroundProperty);
            ResetMiniAppHeaderColor();
            _mainButtonSettings = null;
            _secondaryButtonSettings = null;
            BootStrapper.BackRequested -= BootBackRequested;
#if VENETIUM_MINIAPP
            if (_nativeView != null) { DetachNativePointerHandler(_nativeView.Root); _nativeView.StartupFailed -= NativeStartupFailed; _nativeView.WebEvent -= NativeWebEvent; if (_nativeView.Root is FrameworkElement root) root.Loaded -= NativeRootLoaded; _layout.Children.Remove(_nativeView.Root); _nativeView.Close(); _nativeView = null; }
#endif
            ReleaseLegacyWebView();
            if (_service != null && _launchId != 0)
                _service.Send(new CloseWebApp(_launchId));
            _service = null;
            _launchId = 0;
        }

        private void StartMiniAppOrientation(JsonObject envelope)
        {
            JsonObject request = null;
            if (envelope.ContainsKey("eventData") &&
                (envelope["eventData"].ValueType != JsonValueType.String ||
                 !JsonObject.TryParse(envelope.GetNamedString("eventData"), out request))) return;
            StopMiniAppOrientation(false);
            uint interval = 1000;
            if (request != null && request.ContainsKey("refresh_rate") &&
                request["refresh_rate"].ValueType == JsonValueType.Number)
            {
                var rate = request.GetNamedNumber("refresh_rate");
                if (!double.IsNaN(rate) && !double.IsInfinity(rate) && rate == Math.Truncate(rate))
                    interval = (uint)Math.Max(20, Math.Min(1000, rate));
            }
            try
            {
                bool needAbsolute = request != null && request.ContainsKey("need_absolute") &&
                    request["need_absolute"].ValueType == JsonValueType.Boolean && request.GetNamedBoolean("need_absolute");
                Inclinometer sensor = null;
                bool absolute = false;
                if (needAbsolute)
                {
                    try { sensor = Inclinometer.GetDefault(SensorReadingType.Absolute); } catch (Exception) { }
                    absolute = sensor != null;
                }
                if (sensor == null) sensor = Inclinometer.GetDefault(SensorReadingType.Relative);
                if (sensor == null || _origin == null)
                {
                    if (_origin != null) SendEvent("device_orientation_failed", "{\"error\":\"UNSUPPORTED\"}");
                    return;
                }
                var generation = ++_orientationGeneration;
                var navigation = _navigationGeneration;
                var origin = _origin;
                long lastReading = 0;
                _orientationSensor = sensor;
                _orientationReading = (sender, args) =>
                {
                    var reading = args.Reading;
                    if (reading == null) return;
                    var alpha = reading.YawDegrees;
                    var beta = reading.PitchDegrees;
                    var gamma = reading.RollDegrees;
                    if (double.IsNaN(alpha) || double.IsInfinity(alpha) ||
                        double.IsNaN(beta) || double.IsInfinity(beta) ||
                        double.IsNaN(gamma) || double.IsInfinity(gamma)) return;
                    try
                    {
                        var ignored = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                        {
                            if (generation != _orientationGeneration || navigation != _navigationGeneration ||
                                !ReferenceEquals(origin, _origin) || !ReferenceEquals(sender, _orientationSensor)) return;
                            var now = System.Diagnostics.Stopwatch.GetTimestamp();
                            if (lastReading != 0 && now - lastReading < interval * (double)System.Diagnostics.Stopwatch.Frequency / 1000) return;
                            lastReading = now;
                            var payload = new JsonObject();
                            payload["absolute"] = JsonValue.CreateBooleanValue(absolute);
                            payload["alpha"] = JsonValue.CreateNumberValue(alpha * Math.PI / 180);
                            payload["beta"] = JsonValue.CreateNumberValue(beta * Math.PI / 180);
                            payload["gamma"] = JsonValue.CreateNumberValue(gamma * Math.PI / 180);
                            SendEvent("device_orientation_changed", payload.Stringify());
                        });
                    }
                    catch (Exception) { }
                };
                sensor.ReportInterval = Math.Max(interval, sensor.MinimumReportInterval);
                sensor.ReadingChanged += _orientationReading;
                SendEvent("device_orientation_started", "{}");
            }
            catch (Exception)
            {
                StopMiniAppOrientation(false);
                if (_origin != null) SendEvent("device_orientation_failed", "{\"error\":\"UNSUPPORTED\"}");
            }
        }

        private void StopMiniAppOrientation(bool sendStopped)
        {
            ++_orientationGeneration;
            var sensor = _orientationSensor;
            var handler = _orientationReading;
            _orientationSensor = null;
            _orientationReading = null;
            if (sensor != null)
            {
                try { if (handler != null) sensor.ReadingChanged -= handler; } catch (Exception) { }
                try { sensor.ReportInterval = 0; } catch (Exception) { }
            }
            if (sendStopped && _origin != null)
                SendEvent(sensor != null ? "device_orientation_stopped" : "device_orientation_failed",
                    sensor != null ? "{}" : "{\"error\":\"UNSUPPORTED\"}");
        }

        private void StartMiniAppAccelerometer(JsonObject envelope)
        {
            var refreshRate = 1000;
            if (envelope.ContainsKey("eventData"))
            {
                if (envelope["eventData"].ValueType != JsonValueType.String ||
                    !JsonObject.TryParse(envelope.GetNamedString("eventData"), out var request)) return;
                if (request.ContainsKey("refresh_rate"))
                {
                    if (request["refresh_rate"].ValueType != JsonValueType.Number) return;
                    var value = request.GetNamedNumber("refresh_rate");
                    if (double.IsNaN(value) || double.IsInfinity(value) || Math.Truncate(value) != value) return;
                    refreshRate = (int)Math.Max(20, Math.Min(1000, value));
                }
            }

            StopMiniAppAccelerometer(false);
            var generation = _navigationGeneration;
            var accelerometerGeneration = _accelerometerGeneration;
            var origin = _origin;
            if (origin == null) return;
            _accelerometerBridge = new Amugram.Common.MiniAppAccelerometerBridge((name, json) =>
            {
                Action deliver = () =>
                {
                    if (generation == _navigationGeneration && accelerometerGeneration == _accelerometerGeneration &&
                        ReferenceEquals(origin, _origin))
                        SendEvent(name, json);
                };
                if (Dispatcher.HasThreadAccess)
                {
                    deliver();
                    return;
                }
                try { var ignored = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => deliver()); }
                catch (Exception) { }
            });
            _accelerometerBridge.Start(refreshRate);
        }

        private void StopMiniAppAccelerometer(bool sendStopped)
        {
            var bridge = _accelerometerBridge;
            if (bridge == null)
            {
                if (sendStopped && _origin != null)
                    SendEvent("accelerometer_stopped", "{}");
                return;
            }
            if (sendStopped) bridge.Stop();
            ++_accelerometerGeneration;
            _accelerometerBridge = null;
            bridge.Dispose();
        }

        private void StartMiniAppGyroscope(JsonObject envelope)
        {
            JsonObject request = null;
            if (envelope.ContainsKey("eventData"))
            {
                if (envelope["eventData"].ValueType != JsonValueType.String ||
                    !JsonObject.TryParse(envelope.GetNamedString("eventData"), out request)) return;
            }

            StopMiniAppGyroscope(false);
            var generation = _navigationGeneration;
            var gyroscopeGeneration = _gyroscopeGeneration;
            var origin = _origin;
            if (origin == null) return;
            _gyroscopeBridge = new Amugram.Common.MiniAppGyroscopeBridge();
            _gyroscopeBridge.Start(request, (name, json) =>
            {
                Action deliver = () =>
                {
                    if (generation == _navigationGeneration && gyroscopeGeneration == _gyroscopeGeneration &&
                        ReferenceEquals(origin, _origin))
                        SendEvent(name, json);
                };
                if (Dispatcher.HasThreadAccess)
                {
                    deliver();
                    return;
                }
                try { var ignored = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => deliver()); }
                catch (Exception) { }
            });
        }

        private void StopMiniAppGyroscope(bool sendStopped)
        {
            var bridge = _gyroscopeBridge;
            if (bridge == null)
            {
                if (sendStopped && _origin != null)
                    SendEvent("gyroscope_stopped", "{}");
                return;
            }
            if (sendStopped)
            {
                var generation = _navigationGeneration;
                var gyroscopeGeneration = _gyroscopeGeneration;
                var origin = _origin;
                bridge.Stop((name, json) =>
                {
                    if (generation == _navigationGeneration && gyroscopeGeneration == _gyroscopeGeneration &&
                        ReferenceEquals(origin, _origin))
                        SendEvent(name, json);
                });
            }
            ++_gyroscopeGeneration;
            _gyroscopeBridge = null;
            bridge.Dispose();
        }
    }
}
