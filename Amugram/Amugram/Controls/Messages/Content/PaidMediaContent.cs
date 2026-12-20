using System;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.ViewModels;
using Amugram.Views.Popups;
using Windows.Storage;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Controls.Messages.Content
{
    public sealed class PaidMediaContent : Amugram.Controls.MobileStackPanel, IContent
    {
        public MessageViewModel Message { get; private set; }
        private int _version;
        public PaidMediaContent(MessageViewModel message) { ItemSpacing = 8; MaxWidth = 260; Margin = new Thickness(10); UpdateMessage(message); }
        public bool IsValid(MessageContent content, bool primary) => content is MessagePaidMedia;
        public void UpdateMessage(MessageViewModel message)
        {
            Message = message; ++_version; Children.Clear();
            if (!(message.Content is MessagePaidMedia paid)) return;
            var locked = false;
            foreach (var media in paid.Media)
            {
                if (media is PaidMediaPreview preview)
                {
                    locked = true;
                    Children.Add(new TextBlock { Text = "🔒 " + (preview.Duration > 0 ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText513") + preview.Duration + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText514") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText493")), TextWrapping = TextWrapping.Wrap });
                }
                else if (media is PaidMediaPhoto || media is PaidMediaVideo)
                {
                    var button = new Button { Content = media is PaidMediaPhoto ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText515") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText516") };
                    button.Click += async (s, e) =>
                    {
                        button.IsEnabled = false;
                        var version = _version;
                        try
                        {
                            var file = media is PaidMediaPhoto image ? image.Photo.GetBig()?.Photo : (media as PaidMediaVideo)?.Video?.VideoValue;
                            if (file == null) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText517"));
                            await ViewAsync(message, file, media is PaidMediaVideo, () => version == _version);
                        }
                        catch (Exception ex) { if (version == _version) Children.Add(new TextBlock { Text = ex.Message, TextWrapping = TextWrapping.Wrap }); }
                        finally { if (version == _version) button.IsEnabled = true; }
                    };
                    Children.Add(button);
                }
                else Children.Add(new TextBlock { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText518") });
            }
            if (locked)
            {
                var buy = new Button { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText519") + paid.StarCount + " Stars" };
                buy.Click += async (s, e) =>
                {
                    buy.IsEnabled = false;
                    var version = _version;
                    try
                    {
                        await new StarsPaymentPopup(message.ProtoService, message.ChatId, message.Id).ShowQueuedAsync();
                        var updated = await message.ProtoService.SendAsync(new GetMessage(message.ChatId, message.Id)) as Message;
                        if (updated != null && version == _version) { message.UpdateWith(updated); UpdateMessage(message); }
                    }
                    catch (Exception ex) { if (version == _version) Children.Add(new TextBlock { Text = ex.Message, TextWrapping = TextWrapping.Wrap }); }
                    finally { if (version == _version) buy.IsEnabled = true; }
                };
                Children.Add(buy);
            }
        }

        private static async Task ViewAsync(MessageViewModel message, File file, bool video, Func<bool> stillCurrent)
        {
            if (!file.Local.IsDownloadingCompleted)
            {
                var result = await message.ProtoService.SendAsync(new DownloadFile(file.Id, 32, 0, 0, true));
                if (result is Error error) throw new InvalidOperationException(error.Message);
                file = result as File ?? file;
            }
            if (!stillCurrent()) return;
            if (!file.Local.IsDownloadingCompleted) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText520"));
            var storage = await StorageFile.GetFileFromPathAsync(file.Local.Path);
            var stream = await storage.OpenAsync(FileAccessMode.Read);
            if (!stillCurrent()) { stream.Dispose(); return; }
            var popup = new Popup();
            var root = new Grid { Width = Window.Current.Bounds.Width, Height = Window.Current.Bounds.Height, Background = new SolidColorBrush(Colors.Black) };
            MediaElement player = null;
            if (video)
            {
                player = new MediaElement { AreTransportControlsEnabled = true, AutoPlay = true, Stretch = Stretch.Uniform };
                player.SetSource(stream, "video/mp4"); root.Children.Add(player);
            }
            else
            {
                var bitmap = new BitmapImage(); await bitmap.SetSourceAsync(stream);
                root.Children.Add(new Image { Source = bitmap, Stretch = Stretch.Uniform });
            }
            var close = new Button { Content = Strings.Resources.Close, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Right };
            root.Children.Add(close); popup.Child = root; close.Click += (s, e) => popup.IsOpen = false;
            var completion = new TaskCompletionSource<bool>();
            System.EventHandler<Windows.UI.Core.BackRequestedEventArgs> back = (s, e) => { if (!e.Handled) { e.Handled = true; popup.IsOpen = false; } };
            Windows.UI.Core.SystemNavigationManager.GetForCurrentView().BackRequested += back;
            popup.Closed += (s, e) => { Windows.UI.Core.SystemNavigationManager.GetForCurrentView().BackRequested -= back; player?.Stop(); stream.Dispose(); popup.Child = null; completion.TrySetResult(true); };
            popup.IsOpen = true; await completion.Task;
        }
    }
}
