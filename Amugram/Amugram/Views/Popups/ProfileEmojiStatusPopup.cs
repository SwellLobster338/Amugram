using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Controls;
using Amugram.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    /// <summary>
    /// Small touch-first picker for Telegram's account emoji status. The server
    /// supplies both the default/free statuses and recently used statuses; no
    /// locally invented emoji IDs are sent to TDLib.
    /// </summary>
    public sealed class ProfileEmojiStatusPopup : ContentDialog
    {
        private readonly SettingsViewModel _viewModel;
        private readonly StackPanel _content;
        private readonly Grid _statusGrid;
        private readonly ProgressRing _progress;
        private readonly TextBlock _error;
        private readonly Button _clear;
        private readonly List<Button> _statusButtons = new List<Button>();
        private bool _busy;

        public bool WasApplied { get; private set; }

        public ProfileEmojiStatusPopup(SettingsViewModel viewModel)
        {
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));

            Title = Strings.Resources.Emoji;
            PrimaryButtonText = Strings.Resources.Cancel;
            DefaultButton = ContentDialogButton.Primary;
            MaxWidth = 480;

            // StackPanel.Spacing was added after the Windows 10 Mobile 15063
            // baseline. Use the project's phone-compatible spacing shim.
            _content = new MobileStackPanel { ItemSpacing = 8 };

            _clear = new Button
            {
                Content = Strings.Resources.Delete,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MinHeight = 44,
                IsEnabled = false
            };
            AutomationProperties.SetName(_clear, Strings.Resources.Delete);
            _clear.Click += Clear_Click;
            _content.Children.Add(_clear);

            _error = new TextBlock
            {
                Visibility = Visibility.Collapsed,
                TextWrapping = TextWrapping.Wrap
            };
            _content.Children.Add(_error);

            _progress = new ProgressRing
            {
                IsActive = true,
                IsEnabled = true,
                Width = 36,
                Height = 36,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 8, 0, 8)
            };
            _content.Children.Add(_progress);

            _statusGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
            var scroll = new ScrollViewer
            {
                Content = _statusGrid,
                MaxHeight = 360,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollMode = ScrollMode.Disabled,
                VerticalScrollMode = ScrollMode.Auto
            };
            _content.Children.Add(scroll);
            Content = _content;

            Loaded += OnLoaded;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            Loaded -= OnLoaded;
            await LoadStatusesAsync();
        }

        private async Task LoadStatusesAsync()
        {
            var statuses = new List<EmojiStatus>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            try
            {
                var defaults = await _viewModel.ProtoService.SendAsync(new GetDefaultEmojiStatuses()) as EmojiStatuses;
                AddStatuses(defaults?.EmojiStatusesValue, statuses, seen, now);
            }
            catch
            {
                // Continue with the recent list; an unavailable defaults query
                // should not prevent using statuses already known to the account.
            }

            try
            {
                var recent = await _viewModel.ProtoService.SendAsync(new GetRecentEmojiStatuses()) as EmojiStatuses;
                AddStatuses(recent?.EmojiStatusesValue, statuses, seen, now);
            }
            catch
            {
                // The default server-provided statuses remain usable offline or
                // when the recent-status request is rejected.
            }

            _progress.IsActive = false;
            _progress.Visibility = Visibility.Collapsed;
            _clear.IsEnabled = true;

            if (statuses.Count == 0)
            {
                _error.Text = Strings.Resources.NoEmojiFound;
                _error.Visibility = Visibility.Visible;
                return;
            }

            PopulateGrid(statuses);
        }

        private static void AddStatuses(
            IList<EmojiStatus> source,
            IList<EmojiStatus> target,
            ISet<string> seen,
            long now)
        {
            if (source == null)
            {
                return;
            }

            foreach (var status in source)
            {
                if (status?.Type == null || (status.ExpirationDate != 0 && status.ExpirationDate <= now))
                {
                    continue;
                }

                var customEmojiId = CustomEmojiInlineHelper.GetEmojiStatusCustomEmojiId(new StatusOwner(status));
                if (customEmojiId == 0 || !seen.Add(customEmojiId.ToString()))
                {
                    continue;
                }

                target.Add(status);
            }
        }

        private void PopulateGrid(IList<EmojiStatus> statuses)
        {
            const int columns = 5;
            const double cellSize = 52;
            var rowCount = (statuses.Count + columns - 1) / columns;

            for (var column = 0; column < columns; column++)
            {
                _statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cellSize) });
            }

            for (var row = 0; row < rowCount; row++)
            {
                _statusGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(cellSize) });
            }

            for (var index = 0; index < statuses.Count; index++)
            {
                var status = statuses[index];
                var icon = new ContentControl
                {
                    Width = 28,
                    Height = 28,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                CustomEmojiInlineHelper.UpdateEmojiStatus(
                    _viewModel.ProtoService,
                    new StatusOwner(status),
                    icon,
                    28);

                var button = new Button
                {
                    Width = 48,
                    Height = 48,
                    Padding = new Thickness(0),
                    Margin = new Thickness(2),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Content = icon
                };
                AutomationProperties.SetName(button, Strings.Resources.Emoji);
                button.Click += async (sender, args) => await ApplyStatusAsync(status);
                _statusButtons.Add(button);
                _statusGrid.Children.Add(button);
                Grid.SetColumn(button, index % columns);
                Grid.SetRow(button, index / columns);
            }
        }

        private async void Clear_Click(object sender, RoutedEventArgs e)
        {
            await ApplyStatusAsync(null);
        }

        private async Task ApplyStatusAsync(EmojiStatus status)
        {
            if (_busy)
            {
                return;
            }

            _busy = true;
            SetSelectionEnabled(false);
            _error.Visibility = Visibility.Collapsed;
            _progress.Visibility = Visibility.Visible;
            _progress.IsActive = true;

            try
            {
                var response = await _viewModel.SetEmojiStatusAsync(status);
                if (response is Ok)
                {
                    WasApplied = true;
                    Hide();
                    return;
                }

                _error.Text = response is Error error
                    ? error.Message
                    : Strings.Resources.UnknownError;
                _error.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                _error.Text = ex.Message;
                _error.Visibility = Visibility.Visible;
            }
            finally
            {
                _progress.IsActive = false;
                _progress.Visibility = Visibility.Collapsed;
                SetSelectionEnabled(true);
                _busy = false;
            }
        }

        private void SetSelectionEnabled(bool enabled)
        {
            _clear.IsEnabled = enabled;
            foreach (var button in _statusButtons)
            {
                button.IsEnabled = enabled;
            }
        }

        private sealed class StatusOwner
        {
            public StatusOwner(EmojiStatus emojiStatus)
            {
                EmojiStatus = emojiStatus;
            }

            public EmojiStatus EmojiStatus { get; }
        }
    }
}
