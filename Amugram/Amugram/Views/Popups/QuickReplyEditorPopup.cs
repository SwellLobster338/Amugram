using System;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Amugram.Services.Factories;
using TdExtensions = Amugram.Common.TdExtensions;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Input;

namespace Amugram.Views.Popups
{
    public sealed class QuickReplyEditorPopup : ModernFeaturePopup
    {
        private readonly StackPanel _messages = new Amugram.Controls.MobileStackPanel { ItemSpacing = 12 };
        private readonly Grid _attachmentPreview = new Grid { Visibility = Visibility.Collapsed };
        private readonly Border _attachmentCard = new Border { Visibility = Visibility.Collapsed, Padding = new Thickness(12), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10) };
        private readonly Image _attachmentImage = new Image { Width = 60, Height = 60, Stretch = Stretch.UniformToFill, Visibility = Visibility.Collapsed };
        private readonly TextBlock _attachmentLabel = new TextBlock { TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, FontSize = 14 };
        private readonly StackPanel _messagesLoading = new Amugram.Controls.MobileStackPanel { Orientation = Orientation.Horizontal, ItemSpacing = 10, Margin = new Thickness(12, 16, 12, 16) };
        private readonly TextBlock _messagesEmpty = new TextBlock { Text = Strings.Resources.NoMessages, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 16, 12, 16), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center };
        private StorageFile _attachment;
        private QuickReplyAttachmentKind _attachmentKind;
        private int _attachmentPreviewGeneration;
        private bool _busy;
        private bool _savingMessage;
        private bool _messageBusy;

        private enum QuickReplyAttachmentKind { Photo, Video, Document }

        public QuickReplyEditorPopup(IProtoService service, QuickReplyShortcut shortcut = null, long destinationChatId = 0, string reservedName = null) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText251"))
        {
            Closed += (s, e) => ClearAttachment(true);
            Status.Visibility = Visibility.Visible;
            Status.FontSize = 13;
            Status.Margin = new Thickness(16, 4, 16, 4);
            _attachmentCard.Background = ThemeBrush("ApplicationPageBackgroundThemeBrush");
            _attachmentCard.BorderBrush = ThemeBrush("SystemControlForegroundBaseLowBrush");
            _attachmentCard.SetBinding(UIElement.VisibilityProperty, new Binding
            {
                Source = _attachmentPreview,
                Path = new PropertyPath(nameof(UIElement.Visibility)),
                Mode = BindingMode.OneWay
            });
            _attachmentPreview.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _attachmentPreview.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _attachmentPreview.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _attachmentLabel.Margin = new Thickness(12, 0, 8, 0);
            _messagesLoading.Children.Add(new ProgressRing { Width = 20, Height = 20, IsActive = true, VerticalAlignment = VerticalAlignment.Center });
            _messagesLoading.Children.Add(new TextBlock { Text = Strings.Resources.Loading, VerticalAlignment = VerticalAlignment.Center, FontSize = 14 });

            var section = Panel.Children.Count;
            var name = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText252"), shortcut?.Name ?? reservedName ?? "");
            name.IsReadOnly = reservedName != null;
            name.MinHeight = 48;
            name.FontSize = 16;
            var text = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText253"), "", true);
            text.MinHeight = 112;
            text.FontSize = 16;
            text.VerticalContentAlignment = VerticalAlignment.Top;
            DesignSection(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText254"));

            section = Panel.Children.Count;
            Action(Symbol.Attach, Strings.Resources.AttachPhoto, () => PickAttachmentAsync(QuickReplyAttachmentKind.Photo));
            Action(Symbol.Attach, Strings.Resources.AttachVideo, () => PickAttachmentAsync(QuickReplyAttachmentKind.Video));
            Action(Symbol.Attach, Strings.Resources.AttachDocument, () => PickAttachmentAsync(QuickReplyAttachmentKind.Document));
            _attachmentPreview.Children.Add(_attachmentImage);
            Grid.SetColumn(_attachmentLabel, 1);
            _attachmentPreview.Children.Add(_attachmentLabel);
            var clearAttachment = new Amugram.Controls.BadgeButton();
            Compact(clearAttachment, Symbol.Delete);
            AutomationProperties.SetName(clearAttachment, Amugram.Services.LocaleService.Current.GetString("Additional.QuickReplyAttachmentRemove"));
            clearAttachment.Click += (s, e) => ClearAttachment();
            Grid.SetColumn(clearAttachment, 2);
            _attachmentPreview.Children.Add(clearAttachment);
            _attachmentCard.Child = _attachmentPreview;
            Panel.Children.Add(_attachmentCard);
            DesignSection(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText269"));

            var create = Action(shortcut == null ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText255") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText256"), async () =>
            {
                var value = name.Text.Trim().TrimStart('/');
                if (_busy) return;
                if (value.Length == 0 || (_attachment == null && string.IsNullOrWhiteSpace(text.Text))) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText257"));
                _busy = true;
                _savingMessage = true;
                try
                {
                    await AddShortcutMessageAsync(shortcut?.Name ?? value, text.Text);
                    if (IsClosed) return;
                    text.Text = string.Empty;
                    ClearAttachment(true);
                    Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText018");
                    if (shortcut != null && !IsClosed) await LoadMessages(shortcut);
                }
                finally { _savingMessage = false; _busy = false; }
            });
            Primary(create, Symbol.Add);
            if (shortcut == null) return;
            section = Panel.Children.Count;
            Panel.Children.Add(_messages);
            DesignSection(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText258"));

            section = Panel.Children.Count;
            Action(Symbol.Edit, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText259"), async () =>
            {
                if (IsClosed) return;
                await Request(new SetQuickReplyShortcutName(shortcut.Id, name.Text.Trim().TrimStart('/')));
                if (IsClosed) return;
                shortcut.Name = name.Text.Trim().TrimStart('/');
                Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText018");
            });
            if (destinationChatId != 0)
                Action(Symbol.Send, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText260"), async () =>
                {
                    if (PaidMessageHelper.Price(Service, Service.GetChat(destinationChatId)) > 0)
                        throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText261"));
                    if (IsClosed) return;
                    await Request(new SendQuickReplyShortcutMessages(destinationChatId, shortcut.Id, 0));
                    if (IsClosed) return;
                    Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText262");
                });

            DesignSection(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText268"));
            section = Panel.Children.Count;
            Action(Symbol.Delete, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText263"), async () =>
            {
                // A second explicit click avoids removing a reusable reply accidentally.
                text.Text = "";
                var confirmation = Panel.Children.Count;
                var confirm = new CheckBox
                {
                    Content = new TextBlock
                    {
                        Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText264") + shortcut.Name + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText265"),
                        TextWrapping = TextWrapping.Wrap,
                        VerticalAlignment = VerticalAlignment.Center
                    },
                    MinHeight = 52,
                    Margin = new Thickness(8, 4, 8, 4)
                };
                Panel.Children.Add(confirm);
                var confirmDelete = Action(Symbol.Delete, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText266"), async () =>
                {
                    if (confirm.IsChecked != true || IsClosed) return;
                    await Request(new DeleteQuickReplyShortcut(shortcut.Id));
                    if (IsClosed) return;
                    Hide();
                });
                confirmDelete.Foreground = ThemeBrush("SystemControlErrorTextForegroundBrush");
                DesignSection(confirmation, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText267"));
            });
            DesignSection(section, Strings.Resources.Delete);
            Opened += async (s, e) =>
            {
                try
                {
                    Status.Text = Strings.Resources.Loading;
                    await LoadMessages(shortcut);
                    if (!IsClosed) Status.Text = string.Empty;
                }
                catch (Exception ex)
                {
                    if (!IsClosed)
                    {
                        Status.Text = ex.Message;
                        ShowMessagesError(ex.Message);
                    }
                }
            };
        }

        private async Task LoadMessages(QuickReplyShortcut shortcut)
        {
            if (IsClosed) return;
            if (_messages.Children.Count == 0)
            {
                _messages.Children.Add(_messagesLoading);
            }
            await Request(new LoadQuickReplyShortcutMessages(shortcut.Id));
            if (IsClosed) return;
            _messages.Children.Clear();
            if (!Service.ModernFeatures.QuickReplyMessages.TryGetValue(shortcut.Id, out var messages) || messages == null || messages.Count == 0)
            {
                _messages.Children.Add(_messagesEmpty);
                return;
            }
            foreach (var message in messages)
            {
                var caption = message.Content.GetCaption();
                var summary = caption?.Text ?? ModernMessageHelper.Summary(message.Content) ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText269");
                var mediaLabel = GetMediaLabel(message.Content);
                var box = new TextBox { Text = string.IsNullOrEmpty(mediaLabel) ? summary : mediaLabel + ": " + summary, AcceptsReturn = true,
                    TextWrapping = TextWrapping.Wrap, IsReadOnly = !message.CanBeEdited || !(message.Content is MessageText),
                    MinHeight = 56, FontSize = 14, VerticalContentAlignment = VerticalAlignment.Top };
                var content = new Amugram.Controls.MobileStackPanel { ItemSpacing = 8 };
                var thumbnail = GetThumbnailFile(message.Content);
                if (thumbnail?.Local?.IsDownloadingCompleted == true && !string.IsNullOrEmpty(thumbnail.Local.Path))
                {
                    var mediaRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
                    mediaRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    mediaRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    mediaRow.Children.Add(new Image { Width = 64, Height = 64, Margin = new Thickness(0, 0, 12, 0), Stretch = Stretch.UniformToFill,
                        Source = new BitmapImage(UriEx.GetLocal(thumbnail.Local.Path)) { DecodePixelWidth = 160 } });
                    Grid.SetColumn(box, 1);
                    mediaRow.Children.Add(box);
                    content.Children.Add(mediaRow);
                }
                else
                {
                    content.Children.Add(box);
                }

                Amugram.Controls.BadgeButton save = null;
                if (message.CanBeEdited && message.Content is MessageText)
                {
                    save = new Amugram.Controls.BadgeButton { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText270"), Glyph = ((char)Symbol.Save).ToString(), Style = Application.Current.Resources["TextGlyphButtonStyle"] as Style, MinHeight = 48 };
                    save.Click += async (s, e) =>
                    {
                        save.IsEnabled = false;
                        try { await EditTextMessageAsync(shortcut, message, box.Text); }
                        catch (Exception ex) { if (!IsClosed) Status.Text = ex.Message; }
                        finally { if (!IsClosed) save.IsEnabled = true; }
                    };
                }
                var remove = new Amugram.Controls.BadgeButton { Content = Strings.Resources.Delete, Glyph = ((char)Symbol.Delete).ToString(), Style = Application.Current.Resources["TextGlyphButtonStyle"] as Style, MinHeight = 48 };
                remove.Click += async (s, e) => await RemoveMessageAsync(shortcut, message, remove);

                var actions = new Grid { Margin = new Thickness(0, 4, 0, 0) };
                if (save != null)
                {
                    actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    save.Margin = new Thickness(0, 0, 4, 0);
                    save.HorizontalAlignment = HorizontalAlignment.Stretch;
                    save.HorizontalContentAlignment = HorizontalAlignment.Center;
                    Grid.SetColumn(save, 0);
                    actions.Children.Add(save);
                    remove.Margin = new Thickness(4, 0, 0, 0);
                    Grid.SetColumn(remove, 1);
                }
                else
                {
                    actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                }
                remove.HorizontalAlignment = HorizontalAlignment.Stretch;
                remove.HorizontalContentAlignment = HorizontalAlignment.Center;
                actions.Children.Add(remove);
                content.Children.Add(actions);

                _messages.Children.Add(new Border
                {
                    Background = ThemeBrush("ApplicationPageBackgroundThemeBrush"),
                    BorderBrush = ThemeBrush("SystemControlForegroundBaseLowBrush"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12),
                    Child = content
                });
            }
        }

        private async Task PickAttachmentAsync(QuickReplyAttachmentKind kind)
        {
            if (_busy || IsClosed) return;
            _busy = true;
            try
            {
                var picker = new FileOpenPicker
                {
                    ViewMode = PickerViewMode.Thumbnail,
                    SuggestedStartLocation = kind == QuickReplyAttachmentKind.Video ? PickerLocationId.VideosLibrary : PickerLocationId.PicturesLibrary
                };
                if (kind == QuickReplyAttachmentKind.Photo)
                    foreach (var extension in new[] { ".jpg", ".jpeg", ".png" }) picker.FileTypeFilter.Add(extension);
                else if (kind == QuickReplyAttachmentKind.Video)
                    picker.FileTypeFilter.Add(".mp4");
                else
                    picker.FileTypeFilter.Add("*");

                var selected = await picker.PickSingleFileAsync();
                if (selected == null || IsClosed) return;
                _attachment = selected;
                _attachmentKind = kind;
                await RefreshAttachmentPreviewAsync();
            }
            finally { _busy = false; }
        }

        private async Task RefreshAttachmentPreviewAsync()
        {
            var attachment = _attachment;
            if (IsClosed || attachment == null) return;

            var kind = _attachmentKind;
            var generation = ++_attachmentPreviewGeneration;
            var label = kind == QuickReplyAttachmentKind.Photo ? Strings.Resources.AttachPhoto
                : kind == QuickReplyAttachmentKind.Video ? Strings.Resources.AttachVideo : Strings.Resources.AttachDocument;
            _attachmentLabel.Text = label + ": " + attachment.Name;
            _attachmentPreview.Visibility = Visibility.Visible;
            _attachmentImage.Source = null;
            _attachmentImage.Visibility = Visibility.Collapsed;
            try
            {
                BitmapImage bitmap = new BitmapImage { DecodePixelWidth = 160 };
                if (kind == QuickReplyAttachmentKind.Photo)
                {
                    using (var stream = await attachment.OpenReadAsync())
                    {
                        if (IsClosed || generation != _attachmentPreviewGeneration || !ReferenceEquals(_attachment, attachment)) return;
                        await bitmap.SetSourceAsync(stream);
                    }
                }
                else
                {
                    var mode = kind == QuickReplyAttachmentKind.Video ? ThumbnailMode.VideosView : ThumbnailMode.SingleItem;
                    using (var thumbnail = await attachment.GetThumbnailAsync(mode, 160, ThumbnailOptions.UseCurrentScale))
                    {
                        if (thumbnail != null)
                        {
                            if (IsClosed || generation != _attachmentPreviewGeneration || !ReferenceEquals(_attachment, attachment)) return;
                            await bitmap.SetSourceAsync(thumbnail);
                        }
                        else bitmap = null;
                    }
                }
                if (!IsClosed && generation == _attachmentPreviewGeneration && ReferenceEquals(_attachment, attachment) && bitmap != null)
                {
                    _attachmentImage.Source = bitmap;
                    _attachmentImage.Visibility = Visibility.Visible;
                }
            }
            catch
            {
                // Keep the selected file and its name visible when a thumbnail cannot be decoded.
            }
        }

        private void ClearAttachment(bool force = false)
        {
            if (_savingMessage && !force) return;
            _attachmentPreviewGeneration++;
            _attachment = null;
            _attachmentImage.Source = null;
            _attachmentImage.Visibility = Visibility.Collapsed;
            _attachmentLabel.Text = string.Empty;
            _attachmentPreview.Visibility = Visibility.Collapsed;
        }

        public override bool TryGoBack()
        {
            if (InputPane.GetForCurrentView().OccludedRect.Height > 0 && FocusManager.GetFocusedElement() is TextBox)
            {
                return InputPane.GetForCurrentView().TryHide();
            }

            return false;
        }

        private void DesignSection(int start, string title)
        {
            Section(start, title);
            var section = Panel.Children.LastOrDefault() as Amugram.Controls.HeaderedControl;
            if (section != null)
            {
                section.Radius = new CornerRadius(12);
                section.Padding = new Thickness(0, 12, 0, 0);
                section.Margin = new Thickness(0, 0, 0, 8);
            }
        }

        private void ShowMessagesError(string message)
        {
            if (IsClosed) return;
            _messages.Children.Clear();
            _messages.Children.Add(new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
                Foreground = ThemeBrush("SystemControlErrorTextForegroundBrush"),
                Margin = new Thickness(12, 16, 12, 16)
            });
        }

        private static Brush ThemeBrush(string key)
        {
            return Application.Current.Resources.TryGetValue(key, out var value) ? value as Brush : null;
        }

        private async Task<InputMessageContent> CreateTemplateContentAsync(string text)
        {
            var caption = ModernMessageHelper.Text(text ?? string.Empty);
            if (_attachment == null) return TdExtensions.CreateLegacyInputMessageText(caption, false, false);

            var factory = TLContainer.Current.Resolve<IMessageFactory>(Service.SessionId);
            InputMessageFactory prepared;
            switch (_attachmentKind)
            {
                case QuickReplyAttachmentKind.Photo:
                    prepared = await factory.CreatePhotoAsync(_attachment, false);
                    break;
                case QuickReplyAttachmentKind.Video:
                    prepared = await factory.CreateVideoAsync(_attachment, false, false);
                    break;
                default:
                    prepared = await factory.CreateDocumentAsync(_attachment, true);
                    break;
            }
            if (prepared?.InputFile == null || prepared.Delegate == null)
                throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.QuickReplyMediaPrepareFailed"));
            var content = prepared.Delegate(prepared.InputFile, caption);
            if (content == null) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.QuickReplyMediaPrepareFailed"));
            return content;
        }

        private async Task AddShortcutMessageAsync(string shortcutName, string text)
        {
            if (IsClosed) return;
            var content = await CreateTemplateContentAsync(text);
            if (IsClosed) return;
            await Request(new AddQuickReplyShortcutMessage(shortcutName, 0, content));
        }

        private async Task EditTextMessageAsync(QuickReplyShortcut shortcut, QuickReplyMessage message, string text)
        {
            if (IsClosed) return;
            await Request(new EditQuickReplyMessage(shortcut.Id, message.Id,
                TdExtensions.CreateLegacyInputMessageText(ModernMessageHelper.Text(text), false, false)));
            if (IsClosed) return;
            Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText018");
        }

        private async Task RemoveMessageAsync(QuickReplyShortcut shortcut, QuickReplyMessage message, Button button)
        {
            if (_messageBusy || IsClosed) return;
            if (await Amugram.Controls.MessagePopup.ShowAsync(Amugram.Services.LocaleService.Current.GetString("Additional.QuickReplyMessageRemoveConfirm"),
                Title, Strings.Resources.Delete, Strings.Resources.Cancel) != ContentDialogResult.Primary || _messageBusy || IsClosed) return;
            _messageBusy = true;
            button.IsEnabled = false;
            try
            {
                var result = await Request(new DeleteQuickReplyShortcutMessages(shortcut.Id, new long[] { message.Id }));
                if (IsClosed) return;
                if (!(result is Ok)) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.QuickReplyMessageRemoveFailed"));
                if (!IsClosed) await LoadMessages(shortcut);
            }
            catch (Exception ex) { if (!IsClosed) Status.Text = ex.Message; }
            finally { _messageBusy = false; if (!IsClosed) button.IsEnabled = true; }
        }

        private static string GetMediaLabel(MessageContent content)
        {
            if (content is MessagePhoto) return Strings.Resources.AttachPhoto;
            if (content is MessageVideo) return Strings.Resources.AttachVideo;
            if (content is MessageDocument) return Strings.Resources.AttachDocument;
            return string.Empty;
        }

        private static File GetThumbnailFile(MessageContent content)
        {
            if (content is MessagePhoto photo) return photo.Photo?.Sizes?.OrderByDescending(x => (long)x.Width * x.Height).FirstOrDefault()?.Photo;
            if (content is MessageVideo video) return video.Video?.Thumbnail?.File;
            if (content is MessageDocument document) return document.Document?.Thumbnail?.File;
            return null;
        }
    }
}
