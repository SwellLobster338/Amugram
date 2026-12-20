using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;
using Windows.UI.Text;

namespace Amugram.Views.Popups
{
    // Uses the existing ARM32 TDLib rather than a desktop-only translation SDK.
    public sealed class TranslateMessagePopup : ContentPopup
    {
        private readonly IProtoService _service;
        private readonly long _chatId;
        private readonly long _messageId;
        private readonly ComboBox _language = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly TranslationTextView _result;
        private readonly ProgressRing _progress = new ProgressRing { Width = 24, Height = 24 };
        private readonly Button _retry = new Button();
        private int _request;
        private bool _closed;
        private const string SettingKey = "MessageTranslationLanguage";

        public static string Label(string key, string russian, string english)
        {
            var localized = LocaleService.Current.GetString(key);
            return string.IsNullOrEmpty(localized)
                ? (LocaleService.Current.Language?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true ? russian : english)
                : localized;
        }

        public TranslateMessagePopup(IProtoService service, long chatId, long messageId, bool contentProtected)
        {
            _service = service;
            _chatId = chatId;
            _messageId = messageId;
            _language.Style = Application.Current.Resources["PlainComboBoxStyle"] as Style;
            var translationTitle = Label("TranslateMessage", Amugram.Services.LocaleService.Current.GetString("Additional.BackportText377"), "Translate");
            Title = translationTitle;
            PrimaryButtonText = Strings.Resources.Close;
            _result = new TranslationTextView { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = !contentProtected };
            _retry.Content = Strings.Resources.Retry;
            _retry.Style = Application.Current.Resources["AccentButtonStyle"] as Style;
            _retry.MinHeight = 48; _retry.MinWidth = 72; _retry.Margin = new Thickness(12, 8, 12, 8);
            _retry.HorizontalAlignment = HorizontalAlignment.Stretch;
            _retry.Visibility = Visibility.Collapsed;
            _retry.Click += async (s, e) => await TranslateAsync();
            AutomationProperties.SetName(_retry, Strings.Resources.Retry);

            var closeButtonStyle = new Style(typeof(Button))
            {
                BasedOn = Application.Current.Resources["AccentButtonStyle"] as Style
            };
            closeButtonStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 48d));
            closeButtonStyle.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 72d));
            PrimaryButtonStyle = closeButtonStyle;

            var codes = TranslationLanguages.Codes;
            var selected = ApplicationData.Current.LocalSettings.Values[SettingKey] as string
                ?? (LocaleService.Current.Language ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName).Split('-', '_')[0];
            foreach (var code in codes)
            {
                var item = new ComboBoxItem { Content = TranslationLanguages.Name(code), Tag = code };
                _language.Items.Add(item);
                if (code == selected) _language.SelectedItem = item;
            }
            if (_language.SelectedItem == null) _language.SelectedIndex = Array.IndexOf(codes, "en");
            _language.SelectionChanged += async (s, e) => await TranslateAsync();
            // Adapted from Unigram Views/Popups/TranslatePopup.xaml: language row
            // followed by a scrollable message, presented through ContentPopup.
            var layout = new Grid
            {
                MaxWidth = 520,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition());
            var languageLabel = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText378");
            _language.Header = languageLabel;
            _language.MinWidth = 0;
            _language.MinHeight = 48;
            _language.FontSize = (double)Application.Current.Resources["AmugramMobileTypeBody"];
            _language.Margin = new Thickness(12, 4, 12, 8);
            AutomationProperties.SetName(_language, languageLabel);
            layout.Children.Add(_language);
            var body = new StackPanel();
            _progress.HorizontalAlignment = HorizontalAlignment.Center;
            _progress.Margin = new Thickness(0, 12, 0, 8);
            _result.FontSize = (double)Application.Current.Resources["AmugramMobileTypeBody"];
            _result.Foreground = Application.Current.Resources["AmugramMobileTextPrimaryBrush"] as Brush;
            _result.HorizontalAlignment = HorizontalAlignment.Stretch;
            _result.TextWrapping = TextWrapping.Wrap;
            AutomationProperties.SetName(_result, translationTitle);
            var resultCard = new Border
            {
                Style = Application.Current.Resources["AmugramMobileSurfaceCardStyle"] as Style,
                Padding = new Thickness(16),
                Margin = new Thickness(12, 4, 12, 4),
                MinHeight = 112,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Child = _result
            };
            body.Children.Add(_progress);
            body.Children.Add(resultCard);
            body.Children.Add(_retry);
            var scrolling = new ScrollViewer
            {
                Content = body,
                HorizontalScrollMode = ScrollMode.Disabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollMode = ScrollMode.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                IsVerticalRailEnabled = true,
                MinHeight = 0,
                MaxHeight = Math.Max(160, Window.Current.Bounds.Height - 244)
            };
            Grid.SetRow(scrolling, 1); layout.Children.Add(scrolling);
            Content = layout;
            Opened += async (s, e) => { _closed = false; await TranslateAsync(); };
            Closed += (s, e) => { _closed = true; ++_request; };
        }

        public Task ShowQueuedAsync(Amugram.Navigation.Services.INavigationService navigation = null)
            => MessageDialogExtensions.ShowQueuedAsync(this);

        private async Task TranslateAsync()
        {
            if (_closed || !(_language.SelectedItem is ComboBoxItem item)) return;
            var request = ++_request;
            var code = (string)item.Tag;
            ApplicationData.Current.LocalSettings.Values[SettingKey] = code;
            _result.Text = string.Empty;
            _retry.Visibility = Visibility.Collapsed;
            _progress.Visibility = Visibility.Visible;
            _progress.IsActive = true;
            try
            {
                var response = await _service.SendAsync(new TranslateMessageText(_chatId, _messageId, code, string.Empty));
                // A previous language request may finish after the new one or after closing.
                if (_closed || request != _request) return;
                if (response is FormattedText text)
                {
                    RenderTranslation(text, false);
                }
                else
                {
                    var error = response as Error;
                    ShowError(error?.Code == 429, error == null ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText380") : error.Code + ": " + error.Message);
                }
            }
            catch (Exception ex)
            {
                if (!_closed && request == _request) ShowError(false, ex.Message);
            }
            finally
            {
                if (!_closed && request == _request)
                {
                    _progress.IsActive = false;
                    _progress.Visibility = Visibility.Collapsed;
                }
            }
        }

        private void RenderTranslation(FormattedText formatted, bool revealSpoilers)
        {
            var text = formatted.Text ?? string.Empty;
            // Copy valid UTF-16 ranges: GetRuns may shorten an entity in place.
            var entities = new List<TextEntity>();
            if (formatted.Entities != null)
            {
                foreach (var entity in formatted.Entities)
                {
                    if (entity == null || entity.Type == null || entity.Offset < 0 || entity.Length <= 0
                        || entity.Offset > text.Length || entity.Length > text.Length - entity.Offset) continue;
                    var end = entity.Offset + entity.Length;
                    if ((entity.Offset > 0 && entity.Offset < text.Length && char.IsLowSurrogate(text[entity.Offset]))
                        || (end < text.Length && char.IsLowSurrogate(text[end]))) continue;
                    entities.Add(new TextEntity(entity.Offset, entity.Length, entity.Type));
                }
            }
            _result.Inlines.Clear();
            var targets = new Dictionary<long, List<ContentControl>>();
            var quote = false;
            var previous = 0;
            foreach (var segment in TextStyleRun.GetRuns(text, entities))
            {
                if (segment.Offset > previous) _result.Inlines.Add(new Run { Text = text.Substring(previous, segment.Offset - previous) });
                var value = text.Substring(segment.Offset, segment.Length);
                var run = new Run { Text = value };
                if (segment.HasFlag(TextStyle.Quote) && !quote) _result.Inlines.Add(new Run { Text = (segment.Offset > 0 ? "\n" : "") + "│ " });
                if (!segment.HasFlag(TextStyle.Quote) && quote) _result.Inlines.Add(new Run { Text = "\n" });
                quote = segment.HasFlag(TextStyle.Quote);
                if (segment.HasFlag(TextStyle.Bold)) run.FontWeight = FontWeights.SemiBold;
                if (segment.HasFlag(TextStyle.Italic)) run.FontStyle = FontStyle.Italic;
                if (segment.HasFlag(TextStyle.Monospace)) run.FontFamily = new FontFamily("Consolas");
                Span container = null;
                if (segment.HasFlag(TextStyle.Spoiler) && !revealSpoilers)
                {
                    run.Text = "••••••";
                    var spoiler = new Hyperlink();
                    spoiler.Click += (s, e) => RenderTranslation(formatted, true);
                    container = spoiler;
                }
                else
                {
                    var url = (segment.Type as TextEntityTypeTextUrl)?.Url;
                    if (segment.Type is TextEntityTypeUrl) url = value.Contains("://") ? value : "https://" + value;
                    if (Uri.TryCreate(url, UriKind.Absolute, out Uri uri)
                        && (uri.Scheme == "https" || uri.Scheme == "http" || uri.Scheme == "mailto" || uri.Scheme == "tg"))
                        container = new Hyperlink { NavigateUri = uri };
                }
                Inline inline = run;
                var emoji = entities.Find(x => x.Offset == segment.Offset && x.Length == segment.Length && x.Type is TextEntityTypeCustomEmoji)?.Type as TextEntityTypeCustomEmoji;
                if (emoji != null && (!segment.HasFlag(TextStyle.Spoiler) || revealSpoilers))
                {
                    var holder = CustomEmojiInlineHelper.CreateInlinePlaceholder(20);
                    inline = new InlineUIContainer { Child = holder };
                    if (!targets.TryGetValue(emoji.CustomEmojiId, out var holders)) targets[emoji.CustomEmojiId] = holders = new List<ContentControl>();
                    holders.Add(holder);
                }
                if (segment.HasFlag(TextStyle.Underline))
                {
                    var underline = new Underline();
                    underline.Inlines.Add(inline);
                    inline = underline;
                }
                // TextDecorations is absent on older Mobile builds.
                if (segment.HasFlag(TextStyle.Strikethrough)
                    && Windows.Foundation.Metadata.ApiInformation.IsPropertyPresent("Windows.UI.Xaml.Documents.TextElement", "TextDecorations"))
                    run.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
                if (container != null) { container.Inlines.Add(inline); inline = container; }
                _result.Inlines.Add(inline);
                previous = segment.End;
            }
            if (previous < text.Length) _result.Inlines.Add(new Run { Text = text.Substring(previous) });
            if (targets.Count > 0) CustomEmojiInlineHelper.LoadAsync(_service, targets, 20);
        }

        private void ShowError(bool rateLimited, string detail)
        {
            _result.Text = rateLimited
                ? Label("TranslationFailedAlert1", Amugram.Services.LocaleService.Current.GetString("Additional.BackportText381"), "Too many requests. Try again later.")
                : Label("TranslationFailedAlert2", Amugram.Services.LocaleService.Current.GetString("Additional.BackportText382"), "Could not translate this message. Try again.");
            _retry.Visibility = Visibility.Visible;
            if (!string.IsNullOrEmpty(detail)) _result.Text += "\n" + detail;
        }
    }

    // Keep the plain-text error path while allowing phone-safe InlineUIContainer emoji.
    internal sealed class TranslationTextView : UserControl
    {
        private readonly Paragraph _paragraph = new Paragraph();
        private readonly RichTextBlock _text = new RichTextBlock();
        public TranslationTextView() { _text.Blocks.Add(_paragraph); Content = _text; }
        public double FontSize { get => _text.FontSize; set => _text.FontSize = value; }
        public Brush Foreground { get => _text.Foreground; set => _text.Foreground = value; }
        public bool IsTextSelectionEnabled { get => _text.IsTextSelectionEnabled; set => _text.IsTextSelectionEnabled = value; }
        public TextWrapping TextWrapping { get => _text.TextWrapping; set => _text.TextWrapping = value; }
        public InlineCollection Inlines => _paragraph.Inlines;
        public string Text
        {
            get => Read(Inlines);
            set { Inlines.Clear(); Inlines.Add(new Run { Text = value ?? "" }); }
        }
        private static string Read(InlineCollection inlines)
        {
            var text = new System.Text.StringBuilder();
            foreach (var inline in inlines)
                if (inline is Run run) text.Append(run.Text); else if (inline is Span span) text.Append(Read(span.Inlines));
            return text.ToString();
        }
    }
}
