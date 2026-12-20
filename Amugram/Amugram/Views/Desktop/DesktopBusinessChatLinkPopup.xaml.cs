// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// BusinessChatLinkPopup/ViewModel, Unigram 2738a528; Mobile modal/emoji adapters.
using System;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Controls.Drawers;
using Amugram.Services;
using Amugram.ViewModels.Drawers;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopBusinessChatLinkPopup : ContentPopup
    {
        private readonly IProtoService _service;
        private BusinessChatLink _link;
        private bool _busy;
        private Flyout _emoji;
        private bool _rename, _delete;
        public bool Deleted { get; private set; }
        public BusinessChatLink Updated { get; private set; }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        public DesktopBusinessChatLinkPopup(IProtoService service, BusinessChatLink link)
        {
            InitializeComponent(); _service = service; _link = link;
            Title = Label("BusinessLinks"); SecondaryButtonText = Strings.Resources.Close;
            LinkButton.Text = link.Link; Subtitle.Text = string.IsNullOrEmpty(link.Title) ? Label("BusinessLinksEnter") : link.Title;
            CaptionInput.SetText(link.Text);
            Loaded += (s, e) => BackgroundControl.Update(service.SessionId, service, TLContainer.Current.Resolve<IEventAggregator>(service.SessionId));
            Closed += (s, e) => { _emoji?.Hide(); BackgroundControl.Detach(); };
        }
        public async Task EditAsync()
        {
            while (true)
            {
                await MessageDialogExtensions.ShowQueuedAsync(this);
                if (_rename) { _rename = false; await RenameAsync(); continue; }
                if (_delete) { _delete = false; await DeleteAsync(); if (!Deleted) continue; }
                return;
            }
        }
        private void Link_Click(object sender, RoutedEventArgs e) => Copy();
        private void Copy() { var data = new DataPackage(); data.SetText(_link.Link); Clipboard.SetContent(data); }
        private void More_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var menu = new MenuFlyout();
            var copy = new MenuFlyoutItem { Text = Strings.Resources.Copy }; copy.Click += (s, a) => Copy(); menu.Items.Add(copy);
            var rename = new MenuFlyoutItem { Text = LocaleService.Current.GetString("Rename") }; rename.Click += (s, a) => { _rename = true; Hide(); }; menu.Items.Add(rename);
            var remove = new MenuFlyoutItem { Text = Strings.Resources.Delete }; remove.Click += (s, a) => { _delete = true; Hide(); }; menu.Items.Add(remove);
            menu.ShowAt(sender as FrameworkElement);
        }
        private async Task RenameAsync()
        {
            var input = new TextBox { Text = _link.Title, MaxLength = 32, PlaceholderText = Label("BusinessLinksNamePlaceholder") };
            var panel = new StackPanel(); panel.Children.Add(new TextBlock { Text = Label("BusinessLinksRenameMessage"), TextWrapping = TextWrapping.Wrap }); panel.Children.Add(input);
            var popup = new ContentPopup { Title = Label("BusinessLinksRenameTitle"), Content = panel, PrimaryButtonText = Strings.Resources.Done, SecondaryButtonText = Strings.Resources.Cancel };
            popup.PrimaryButtonClick += (s, e) => e.Cancel = string.IsNullOrWhiteSpace(input.Text);
            if (await MessageDialogExtensions.ShowQueuedAsync(popup) == ContentDialogResult.Primary)
            {
                var result = await _service.SendAsync(new EditBusinessChatLink(_link.Link, new InputBusinessChatLink(_link.Text, input.Text.Trim())));
                if (result is BusinessChatLink link) Updated = _link = link;
                else await MessagePopup.ShowAsync((result as Error)?.Message ?? Label("ErrorOccurred"), Title?.ToString(), Strings.Resources.OK);
            }
        }
        private async Task DeleteAsync()
        {
            if (await MessagePopup.ShowAsync(Label("BusinessLinksDeleteMessage"), Label("BusinessLinksDeleteTitle"), Label("Remove"), Strings.Resources.Cancel) != ContentDialogResult.Primary) return;
            var result = await _service.SendAsync(new DeleteBusinessChatLink(_link.Link));
            if (result is Ok) Deleted = true;
            else await MessagePopup.ShowAsync((result as Error)?.Message ?? Label("ErrorOccurred"), Title?.ToString(), Strings.Resources.OK);
        }
        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return; _busy = true; Save.IsEnabled = false;
            try
            {
                var result = await _service.SendAsync(new EditBusinessChatLink(_link.Link, new InputBusinessChatLink(CaptionInput.GetFormattedText(), _link.Title)));
                if (result is BusinessChatLink link) { Updated = _link = link; Hide(); }
                else await ShowErrorAsync(result);
            }
            catch (Exception ex) { Subtitle.Text = ex.Message; }
            finally { _busy = false; Save.IsEnabled = true; }
        }
        private void Emoji_Click(object sender, RoutedEventArgs e)
        {
            if (_emoji == null)
            {
                var drawer = new EmojiDrawer { Width = 300, Height = 360, DataContext = StickerDrawerViewModel.GetForCurrentView(_service.SessionId) };
                drawer.ItemClick += (s, args) =>
                {
                    if (args.ClickedItem is EmojiData skin) CaptionInput.InsertText(skin.Value);
                    else if (args.ClickedItem is string emoji) CaptionInput.InsertText(emoji);
                };
                drawer.CustomEmojiClick += (id, emoji) => CaptionInput.InsertText(emoji, new[] { new TextEntity(0, emoji.Length, new TextEntityTypeCustomEmoji(id)) });
                _emoji = new Flyout { Content = drawer, Placement = FlyoutPlacementMode.Top };
            }
            _emoji.ShowAt(EmojiButton);
        }
        private Task ShowErrorAsync(BaseObject result)
        { Subtitle.Text = (result as Error)?.Message ?? Label("ErrorOccurred"); return Task.CompletedTask; }
    }
}
