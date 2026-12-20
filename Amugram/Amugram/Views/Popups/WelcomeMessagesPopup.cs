using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Services.Factories;
using Amugram.ViewModels;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.ViewManagement;

namespace Amugram.Views.Popups
{
    public sealed class WelcomeMessagesPopup : ModernFeaturePopup, IHandle<UpdateChatWelcomeMessages>, IHandle<UpdateFile>
    {
        private readonly IEventAggregator _aggregator;
        private readonly Chat _chat;
        private readonly StackPanel _messagesPanel;
        private readonly TextBlock _empty;
        private readonly HeaderedControl _editorPanel;
        private readonly TextBlock _editorTitle;
        private readonly FormattedTextBox _editor;
        private readonly Grid _attachmentRow;
        private readonly TextBlock _attachmentName;
        private readonly Button _attachButton;
        private readonly Button _addButton;
        private readonly Button _refreshButton;
        private readonly Button _saveButton;
        private readonly Button _cancelButton;
        private readonly HeaderedControl _deletePanel;
        private readonly TextBlock _deleteText;
        private readonly Button _confirmDeleteButton;
        private readonly Button _cancelDeleteButton;
        private readonly List<WelcomeMessage> _messages = new List<WelcomeMessage>();
        private readonly Dictionary<int, Image> _previewImages = new Dictionary<int, Image>();

        private StorageFile _attachment;
        private bool _attachmentAsDocument;
        private int _editingId;
        private int _deletingId;
        private bool _isLoading;
        private bool _isWorking;

        public WelcomeMessagesPopup(IProtoService service, IEventAggregator aggregator, Chat chat)
            : base(service, LocaleService.Current.GetString("WelcomeMessagesTitle"))
        {
            _aggregator = aggregator ?? throw new ArgumentNullException(nameof(aggregator));
            _chat = chat ?? throw new ArgumentNullException(nameof(chat));
            KeyDown += OnKeyDown;

            if (ScrollViewer != null)
            {
                ScrollViewer.VerticalScrollMode = ScrollMode.Auto;
                ScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                ScrollViewer.IsVerticalRailEnabled = true;
                ScrollViewer.HorizontalScrollMode = ScrollMode.Disabled;
                ScrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            }

            var section = new HeaderedControl
            {
                Header = LocaleService.Current.GetString("WelcomeMessagesTitle"),
                Footer = LocaleService.Current.GetString("WelcomeMessagesDescription") + " " + LocaleService.Current.GetString("WelcomeMessagesTextOnly"),
                Padding = new Thickness(0, 8, 0, 0)
            };

            _empty = new TextBlock
            {
                Text = LocaleService.Current.GetString("WelcomeMessagesEmpty"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(20, 12, 20, 12),
                Foreground = Application.Current.Resources["SystemControlDisabledChromeDisabledLowBrush"] as Brush
            };
            _messagesPanel = new MobileStackPanel { ItemSpacing = 6, Margin = new Thickness(8, 8, 8, 8) };

            var listBody = new StackPanel();
            listBody.Children.Add(_empty);
            listBody.Children.Add(_messagesPanel);
            section.Items.Add(listBody);

            _refreshButton = Action(Symbol.Refresh, LocaleService.Current.GetString("WelcomeMessagesRefresh"), async () =>
            {
                if (!_isLoading)
                {
                    _messages.Clear();
                    await LoadAsync();
                }
            });
            _addButton = Action(Symbol.Add, LocaleService.Current.GetString("WelcomeMessagesAdd"), async () =>
            {
                if (!_isWorking)
                {
                    BeginAdd();
                }
                await Task.CompletedTask;
            });
            Panel.Children.Remove(_refreshButton);
            Panel.Children.Remove(_addButton);
            section.Items.Add(_refreshButton);
            section.Items.Add(_addButton);
            Panel.Children.Add(section);

            _editorTitle = new TextBlock
            {
                Text = LocaleService.Current.GetString("WelcomeMessagesNewTitle"),
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(14, 8, 14, 4)
            };
            _editor = new FormattedTextBox
            {
                PlaceholderText = LocaleService.Current.GetString("WelcomeMessagesTextHint"),
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 96,
                MaxHeight = 180,
                Margin = new Thickness(14, 4, 14, 8)
            };
            _attachmentName = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 8, 0)
            };

            _attachButton = CreateButton(LocaleService.Current.GetString("WelcomeMessagesAttach"), Symbol.Attach, (s, e) => { });
            var attachMenu = new MenuFlyout();
            var mediaItem = new MenuFlyoutItem
            {
                Text = LocaleService.Current.GetString("WelcomeMessagesChooseMedia"),
                Icon = new SymbolIcon(Symbol.Pictures)
            };
            mediaItem.Click += async (s, e) => await PickAttachmentAsync(false);
            var documentItem = new MenuFlyoutItem
            {
                Text = LocaleService.Current.GetString("WelcomeMessagesChooseFile"),
                Icon = new SymbolIcon(Symbol.Document)
            };
            documentItem.Click += async (s, e) => await PickAttachmentAsync(true);
            attachMenu.Items.Add(mediaItem);
            attachMenu.Items.Add(documentItem);
            _attachButton.Flyout = attachMenu;
            _saveButton = CreateButton(Strings.Resources.Save, Symbol.Save, Save_Click);
            _cancelButton = CreateButton(Strings.Resources.Cancel, Symbol.Cancel, (s, e) => CancelEditor());

            _attachmentRow = new Grid { Margin = new Thickness(8, 0, 8, 0) };
            _attachmentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _attachmentRow.ColumnDefinitions.Add(new ColumnDefinition());
            _attachmentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(_attachButton, 0);
            Grid.SetColumn(_attachmentName, 1);
            var removeAttachment = CreateButton("×", Symbol.Cancel, (s, e) => ClearAttachment());
            removeAttachment.MinWidth = 48;
            AutomationProperties.SetName(removeAttachment, Strings.Resources.Delete);
            Grid.SetColumn(removeAttachment, 2);
            _attachmentRow.Children.Add(_attachButton);
            _attachmentRow.Children.Add(_attachmentName);
            _attachmentRow.Children.Add(removeAttachment);

            var editorActions = CreateActionGrid(_cancelButton, _saveButton);

            _editorPanel = new HeaderedControl
            {
                Radius = new CornerRadius(12),
                Padding = new Thickness(0, 8, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _editorPanel.Items.Add(_editorTitle);
            _editorPanel.Items.Add(_editor);
            _editorPanel.Items.Add(_attachmentRow);
            _editorPanel.Items.Add(editorActions);
            Panel.Children.Add(_editorPanel);

            _deleteText = new TextBlock
            {
                Text = LocaleService.Current.GetString("WelcomeMessagesDeleteConfirmText"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(14, 8, 14, 4)
            };
            _confirmDeleteButton = CreateButton(Strings.Resources.Delete, Symbol.Delete, ConfirmDelete_Click);
            _cancelDeleteButton = CreateButton(Strings.Resources.Cancel, Symbol.Cancel, (s, e) => CancelDelete());
            var deleteActions = CreateActionGrid(_cancelDeleteButton, _confirmDeleteButton);

            _deletePanel = new HeaderedControl
            {
                Header = LocaleService.Current.GetString("WelcomeMessagesDeleteConfirmTitle"),
                Radius = new CornerRadius(12),
                Padding = new Thickness(0, 8, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _deletePanel.Items.Add(_deleteText);
            _deletePanel.Items.Add(deleteActions);
            Panel.Children.Add(_deletePanel);

            Opened += OnOpened;
            Closed += OnClosed;
            RefreshMessages();
        }

        public void Handle(UpdateChatWelcomeMessages update)
        {
            if (update.ChatId != _chat.Id)
            {
                return;
            }

            if (Dispatcher.HasThreadAccess)
            {
                ApplyMessages(update.Messages);
            }
            else
            {
                _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => ApplyMessages(update.Messages));
            }
        }

        private void OnOpened(object sender, EventArgs e)
        {
            _aggregator.Unsubscribe(this);
            _aggregator.Subscribe(this);
            _ = LoadAsync();
        }

        private void OnClosed(object sender, EventArgs e)
        {
            _aggregator.Unsubscribe(this);
            _attachment = null;
            _attachmentAsDocument = false;
            _isLoading = false;
            _previewImages.Clear();
        }

        private void OnKeyDown(object sender, Windows.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Escape && TryGoBack())
            {
                e.Handled = true;
            }
        }

        public override bool TryGoBack()
        {
            var inputPane = InputPane.GetForCurrentView();
            if (inputPane.OccludedRect.Height > 0 && inputPane.TryHide())
            {
                return true;
            }

            if (_deletingId > 0)
            {
                CancelDelete();
                return true;
            }

            if (_editingId != 0)
            {
                CancelEditor();
                return true;
            }

            return false;
        }

        private async Task LoadAsync()
        {
            if (_isLoading || IsClosed)
            {
                return;
            }

            _isLoading = true;
            SetStatus(LocaleService.Current.GetString("WelcomeMessagesLoading"));
            RefreshMessages();

            try
            {
                var response = await Service.SendAsync(new LoadChatWelcomeMessages(_chat.Id));
                if (IsClosed)
                {
                    return;
                }

                if (response is Error error)
                {
                    _isLoading = false;
                    SetStatus(error.Message);
                    RefreshMessages();
                }
            }
            catch (Exception exception)
            {
                if (!IsClosed)
                {
                    _isLoading = false;
                    SetStatus(LocaleService.Current.GetString("WelcomeMessagesLoadError") + " " + exception.Message);
                    RefreshMessages();
                }
            }
        }

        private void ApplyMessages(IList<WelcomeMessage> messages)
        {
            if (IsClosed)
            {
                return;
            }

            _messages.Clear();
            if (messages != null)
            {
                foreach (var message in messages)
                {
                    if (message != null)
                    {
                        _messages.Add(message);
                    }
                }
            }

            _isLoading = false;
            SetStatus(string.Empty);

            if (_editingId > 0 && !_messages.Any(x => x.Id == _editingId))
            {
                CancelEditor();
            }

            if (_deletingId != 0 && !_messages.Any(x => x.Id == _deletingId))
            {
                CancelDelete();
            }

            RefreshMessages();
        }

        private void RefreshMessages()
        {
            _previewImages.Clear();
            _messagesPanel.Children.Clear();
            _empty.Visibility = !_isLoading && _messages.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            foreach (var message in _messages)
            {
                var row = CreateRow(message);
                _messagesPanel.Children.Add(row);
            }

            _editorPanel.Visibility = _editingId != -1 ? Visibility.Collapsed : Visibility.Visible;
            _deletePanel.Visibility = _deletingId > 0 ? Visibility.Visible : Visibility.Collapsed;
            var editing = _editingId != 0;
            if (editing)
            {
                _editorPanel.Visibility = Visibility.Visible;
            }

            SetWorking(_isWorking);
        }

        private Border CreateRow(WelcomeMessage message)
        {
            var entry = new WelcomeMessageRow(message);
            var body = new StackPanel();
            var thumbnailFile = GetThumbnailFile(message.Content);
            if (thumbnailFile != null)
            {
                var preview = new Image
                {
                    MaxWidth = 360,
                    MaxHeight = 180,
                    Height = 180,
                    Stretch = Stretch.UniformToFill,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                _previewImages[thumbnailFile.Id] = preview;
                SetPreview(preview, thumbnailFile);
                body.Children.Add(preview);
            }

            var text = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 5,
                FontFamily = ModernFeaturePopup.TextFont
            };
            TextBlockHelper.SetFormattedText(text, entry.Preview);
            body.Children.Add(text);

            var footer = new TextBlock
            {
                Text = entry.Type,
                FontSize = 12,
                Margin = new Thickness(0, 6, 0, 0),
                Foreground = Application.Current.Resources["SystemControlDisabledChromeDisabledLowBrush"] as Brush
            };
            body.Children.Add(footer);

            var rowActions = new List<Button>();
            if (entry.CanEdit)
            {
                rowActions.Add(CreateButton(Strings.Resources.Edit, Symbol.Edit, (s, e) => BeginEdit(message)));
            }

            rowActions.Add(CreateButton(Strings.Resources.Delete, Symbol.Delete, (s, e) => BeginDelete(message)));
            body.Children.Add(CreateActionGrid(rowActions.ToArray(), new Thickness(0, 6, 0, 0)));

            return new Border
            {
                Background = Application.Current.Resources["ApplicationPageBackgroundThemeBrush"] as Brush,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12),
                Child = body
            };
        }

        private Button CreateButton(string label, Symbol symbol, RoutedEventHandler click)
        {
            var button = new BadgeButton
            {
                Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, FontFamily = ModernFeaturePopup.TextFont },
                Glyph = ((char)symbol).ToString(),
                Style = Application.Current.Resources["TextGlyphButtonStyle"] as Style,
                MinHeight = 48,
                MinWidth = 0,
                Margin = new Thickness(3, 0, 3, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            AutomationProperties.SetName(button, label);
            button.Click += click;
            return button;
        }

        private static Grid CreateActionGrid(Button first, Button second)
        {
            return CreateActionGrid(new[] { first, second }, new Thickness(8, 4, 8, 8));
        }

        private static Grid CreateActionGrid(Button[] buttons, Thickness margin)
        {
            var grid = new Grid { Margin = margin };
            foreach (var button in buttons)
            {
                grid.Children.Add(button);
            }

            grid.SizeChanged += (sender, args) => ConfigureActionGrid(grid, args.NewSize.Width);
            grid.Loaded += (sender, args) => ConfigureActionGrid(grid, grid.ActualWidth);
            return grid;
        }

        private static void ConfigureActionGrid(Grid grid, double availableWidth)
        {
            var columns = GetActionColumnCount(availableWidth);
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            for (var index = 0; index < columns; index++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            if (columns == 1)
            {
                for (var index = 0; index < grid.Children.Count; index++)
                {
                    grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                }
            }

            for (var index = 0; index < grid.Children.Count; index++)
            {
                var child = (FrameworkElement)grid.Children[index];
                Grid.SetColumn(child, index % columns);
                Grid.SetRow(child, index / columns);
            }
        }

        internal static int GetActionColumnCount(double availableWidth)
        {
            return availableWidth < 240 ? 1 : 2;
        }

        private void BeginAdd()
        {
            if (_isWorking)
            {
                return;
            }

            _editingId = -1;
            _deletingId = 0;
            _attachment = null;
            _attachmentAsDocument = false;
            _attachmentRow.Visibility = Visibility.Visible;
            _editor.SetText(new FormattedText(string.Empty, new List<TextEntity>()));
            _editorTitle.Text = LocaleService.Current.GetString("WelcomeMessagesNewTitle");
            _attachmentName.Text = string.Empty;
            _deletePanel.Visibility = Visibility.Collapsed;
            RefreshMessages();
            _editor.Focus(FocusState.Programmatic);
        }

        private void BeginEdit(WelcomeMessage message)
        {
            if (_isWorking || !(message?.Content is MessageText text))
            {
                return;
            }

            _editingId = message.Id;
            _deletingId = 0;
            _attachment = null;
            _attachmentAsDocument = false;
            _attachmentRow.Visibility = Visibility.Collapsed;
            _editor.SetText(text.Text);
            _editorTitle.Text = LocaleService.Current.GetString("WelcomeMessagesEditTitle");
            _attachmentName.Text = string.Empty;
            _deletePanel.Visibility = Visibility.Collapsed;
            RefreshMessages();
            _editor.Focus(FocusState.Programmatic);
        }

        private void CancelEditor()
        {
            _editingId = 0;
            _attachment = null;
            _attachmentAsDocument = false;
            _attachmentRow.Visibility = Visibility.Visible;
            _attachmentName.Text = string.Empty;
            _editor.SetText(new FormattedText(string.Empty, new List<TextEntity>()));
            RefreshMessages();
        }

        private async Task PickAttachmentAsync(bool asDocument)
        {
            if (_isWorking || IsClosed)
            {
                return;
            }

            try
            {
                var picker = new FileOpenPicker
                {
                    ViewMode = PickerViewMode.Thumbnail,
                    SuggestedStartLocation = PickerLocationId.PicturesLibrary
                };
                if (asDocument)
                {
                    picker.FileTypeFilter.Add("*");
                }
                else
                {
                    picker.FileTypeFilter.AddRange(new[] { ".jpg", ".jpeg", ".png", ".mp4" });
                }
                var file = await picker.PickSingleFileAsync();
                if (file != null && !IsClosed)
                {
                    _attachment = file;
                    _attachmentAsDocument = asDocument;
                    _attachmentName.Text = file.Name;
                    SetStatus(string.Empty);
                }
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
        }

        private void ClearAttachment()
        {
            if (_isWorking)
            {
                return;
            }

            _attachment = null;
            _attachmentAsDocument = false;
            _attachmentName.Text = string.Empty;
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (_isWorking || _editingId == 0)
            {
                return;
            }

            var text = _editor.GetFormattedText();
            if (_editingId > 0 && _attachment != null)
            {
                SetStatus(LocaleService.Current.GetString("WelcomeMessagesTextOnly"));
                return;
            }

            if (_attachment == null && string.IsNullOrWhiteSpace(text?.Text))
            {
                SetStatus(LocaleService.Current.GetString("WelcomeMessagesTextRequired"));
                return;
            }

            SetWorking(true);
            SetStatus(string.Empty);
            try
            {
                var content = await CreateInputContentAsync(text);
                if (IsClosed)
                {
                    return;
                }

                BaseObject response = _editingId > 0
                    ? await Service.SendAsync(new EditChatWelcomeMessage(_chat.Id, _editingId, content))
                    : await Service.SendAsync(new AddChatWelcomeMessage(_chat.Id, content));
                if (response is Error error)
                {
                    throw new InvalidOperationException(error.Message);
                }

                _editingId = 0;
                _attachment = null;
                _attachmentAsDocument = false;
                _attachmentName.Text = string.Empty;
                _editor.SetText(new FormattedText(string.Empty, new List<TextEntity>()));
                SetStatus(LocaleService.Current.GetString("WelcomeMessagesLoading"));
                await LoadAsync();
            }
            catch (Exception exception)
            {
                if (!IsClosed)
                {
                    SetStatus(exception.Message);
                }
            }
            finally
            {
                if (!IsClosed)
                {
                    SetWorking(false);
                    RefreshMessages();
                }
            }
        }

        private async Task<InputMessageContent> CreateInputContentAsync(FormattedText caption)
        {
            caption = caption ?? new FormattedText(string.Empty, new List<TextEntity>());
            if (_attachment == null)
            {
                return Amugram.Common.TdExtensions.CreateLegacyInputMessageText(caption, false, false);
            }

            var factory = TLContainer.Current.Resolve<IMessageFactory>(Service.SessionId);
            InputMessageFactory prepared;
            var extension = _attachment.FileType ?? string.Empty;
            if (_attachmentAsDocument)
            {
                prepared = await factory.CreateDocumentAsync(_attachment, true);
            }
            else if (string.Equals(extension, ".mp4", StringComparison.OrdinalIgnoreCase))
            {
                prepared = await factory.CreateVideoAsync(_attachment, false, false);
            }
            else if (new[] { ".jpg", ".jpeg", ".png" }
                .Contains(extension, StringComparer.OrdinalIgnoreCase))
            {
                prepared = await factory.CreatePhotoAsync(_attachment, false);
            }
            else
            {
                prepared = await factory.CreateDocumentAsync(_attachment, true);
            }

            if (prepared?.Delegate == null || prepared.InputFile == null)
            {
                throw new InvalidOperationException(LocaleService.Current.GetString("WelcomeMessagesLoadError"));
            }

            return prepared.Delegate(prepared.InputFile, caption);
        }

        private void BeginDelete(WelcomeMessage message)
        {
            if (_isWorking || message == null)
            {
                return;
            }

            if (_editingId != 0)
            {
                CancelEditor();
            }

            _deletingId = message.Id;
            _deletePanel.Visibility = Visibility.Visible;
            _editorPanel.Visibility = Visibility.Collapsed;
            SetStatus(string.Empty);
        }

        private void CancelDelete()
        {
            _deletingId = 0;
            _deletePanel.Visibility = Visibility.Collapsed;
            RefreshMessages();
        }

        private async void ConfirmDelete_Click(object sender, RoutedEventArgs e)
        {
            if (_isWorking || _deletingId <= 0)
            {
                return;
            }

            SetWorking(true);
            SetStatus(string.Empty);
            try
            {
                var response = await Service.SendAsync(new DeleteChatWelcomeMessage(_chat.Id, _deletingId));
                if (response is Error error)
                {
                    throw new InvalidOperationException(error.Message);
                }

                _deletingId = 0;
                SetStatus(LocaleService.Current.GetString("WelcomeMessagesLoading"));
                await LoadAsync();
            }
            catch (Exception exception)
            {
                if (!IsClosed)
                {
                    SetStatus(exception.Message);
                }
            }
            finally
            {
                if (!IsClosed)
                {
                    SetWorking(false);
                    RefreshMessages();
                }
            }
        }

        private void SetWorking(bool value)
        {
            _isWorking = value;
            _addButton.IsEnabled = !value;
            _refreshButton.IsEnabled = !value;
            _editor.IsEnabled = !value;
            _attachButton.IsEnabled = !value;
            _saveButton.IsEnabled = !value;
            _cancelButton.IsEnabled = !value;
            _confirmDeleteButton.IsEnabled = !value;
            _cancelDeleteButton.IsEnabled = !value;
        }

        private File GetThumbnailFile(MessageContent content)
        {
            if (content is MessagePhoto photo)
            {
                var size = photo.Photo?.Sizes?.OrderBy(x => Math.Abs(x.Width - 360)).FirstOrDefault();
                return size?.Photo;
            }
            if (content is MessageVideo video) return video.Video?.Thumbnail?.File;
            if (content is MessageAnimation animation) return animation.Animation?.Thumbnail?.File;
            if (content is MessageVideoNote videoNote) return videoNote.VideoNote?.Thumbnail?.File;
            if (content is MessageDocument document) return document.Document?.Thumbnail?.File;
            if (content is MessageAudio audio) return audio.Audio?.AlbumCoverThumbnail?.File;
            if (content is MessageSticker sticker) return sticker.Sticker?.Thumbnail?.File;
            return null;
        }

        private void SetPreview(Image image, File file)
        {
            if (file.Local?.IsDownloadingCompleted == true && !string.IsNullOrEmpty(file.Local.Path))
            {
                image.Source = new BitmapImage(UriEx.GetLocal(file.Local.Path)) { DecodePixelWidth = 480 };
            }
            else if (file.Local?.CanBeDownloaded == true && !file.Local.IsDownloadingActive)
            {
                Service.DownloadFile(file.Id, 16);
            }
        }

        public void Handle(UpdateFile update)
        {
            var file = update?.File;
            if (file?.Local?.IsDownloadingCompleted != true || string.IsNullOrEmpty(file.Local.Path))
            {
                return;
            }

            DispatchedHandler apply = () =>
            {
                if (!IsClosed && _previewImages.TryGetValue(file.Id, out var image))
                {
                    image.Source = new BitmapImage(UriEx.GetLocal(file.Local.Path)) { DecodePixelWidth = 480 };
                }
            };

            if (Dispatcher.HasThreadAccess) apply();
            else _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, apply);
        }

        private void SetStatus(string value)
        {
            Status.Text = value ?? string.Empty;
            Status.Visibility = string.IsNullOrWhiteSpace(value) ? Visibility.Collapsed : Visibility.Visible;
        }

        private sealed class WelcomeMessageRow
        {
            public WelcomeMessageRow(WelcomeMessage message)
            {
                Message = message;
                CanEdit = message?.Content is MessageText;
                Type = GetTypeLabel(message?.Content);

                Preview = CreatePreview(message?.Content);
            }

            public WelcomeMessage Message { get; }
            public FormattedText Preview { get; }
            public string Type { get; }
            public bool CanEdit { get; }

            private static string GetTypeLabel(MessageContent content)
            {
                if (content is MessageText) return LocaleService.Current.GetString("WelcomeMessagesTypeText");
                if (content is MessagePhoto) return LocaleService.Current.GetString("WelcomeMessagesTypePhoto");
                if (content is MessageVideo) return LocaleService.Current.GetString("WelcomeMessagesTypeVideo");
                if (content is MessageAnimation) return LocaleService.Current.GetString("WelcomeMessagesTypeAnimation");
                if (content is MessageAudio) return LocaleService.Current.GetString("WelcomeMessagesTypeAudio");
                if (content is MessageVoiceNote) return LocaleService.Current.GetString("WelcomeMessagesTypeVoice");
                if (content is MessageVideoNote) return LocaleService.Current.GetString("WelcomeMessagesTypeVideoNote");
                if (content is MessageDocument) return LocaleService.Current.GetString("WelcomeMessagesTypeDocument");
                if (content is MessageSticker) return LocaleService.Current.GetString("WelcomeMessagesTypeSticker");
                if (content is MessageLocation) return LocaleService.Current.GetString("WelcomeMessagesTypeLocation");
                if (content is MessageVenue) return LocaleService.Current.GetString("WelcomeMessagesTypeVenue");
                if (content is MessageContact) return LocaleService.Current.GetString("WelcomeMessagesTypeContact");
                return LocaleService.Current.GetString("WelcomeMessagesTypeOther");
            }

            private static FormattedText CreatePreview(MessageContent content)
            {
                if (content is MessageText text)
                {
                    return text.Text;
                }

                var caption = content?.GetCaption();
                if (caption != null && !string.IsNullOrWhiteSpace(caption.Text))
                {
                    return caption;
                }

                if (content is MessageDocument document && !string.IsNullOrWhiteSpace(document.Document?.FileName))
                {
                    return ModernMessageHelper.Text(document.Document.FileName);
                }
                if (content is MessageAudio audio)
                {
                    var description = string.Join(" — ", new[] { audio.Audio?.Performer, audio.Audio?.Title }.Where(x => !string.IsNullOrWhiteSpace(x)));
                    if (!string.IsNullOrWhiteSpace(description)) return ModernMessageHelper.Text(description);
                }
                if (content is MessageLocation location)
                {
                    return ModernMessageHelper.Text(string.Format("{0}, {1}", location.Location.Latitude, location.Location.Longitude));
                }
                if (content is MessageVenue venue)
                {
                    var value = venue.Venue?.Title ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(venue.Venue?.Address)) value += "\n" + venue.Venue.Address;
                    return ModernMessageHelper.Text(value);
                }
                if (content is MessageContact contact)
                {
                    var value = string.Join(" ", new[] { contact.Contact?.FirstName, contact.Contact?.LastName }.Where(x => !string.IsNullOrWhiteSpace(x)));
                    if (!string.IsNullOrWhiteSpace(contact.Contact?.PhoneNumber)) value += "\n" + contact.Contact.PhoneNumber;
                    return ModernMessageHelper.Text(value);
                }

                return ModernMessageHelper.Text(GetTypeLabel(content));
            }
        }
    }
}
