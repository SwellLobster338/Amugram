using System;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Controls.Messages.Content
{
    public sealed partial class WebPageSmallPhotoContent : WebPageContentBase, IContentWithFile
    {
        private MessageViewModel _message;
        public MessageViewModel Message => _message;

        public WebPageSmallPhotoContent(MessageViewModel message)
        {
            InitializeComponent();
            UpdateMessage(message);
        }

        public void UpdateMessage(MessageViewModel message)
        {
            _message = message;

            var text = message.Content as MessageText;
            if (text == null)
            {
                return;
            }

            var LinkPreview = text.LinkPreview;
            if (LinkPreview == null)
            {
                return;
            }

            Texture.Source = null;

            var small = LinkPreview.GetPhoto()?.GetSmall();
            if (small != null)
            {
                UpdateFile(message, small.Photo);
            }

            UpdateWebPage(LinkPreview, Label, TitleLabel, SubtitleLabel, ContentLabel);
            UpdateInstantView(LinkPreview, Button, Run1, Run2, Run3);
        }

        public void UpdateMessageContentOpened(MessageViewModel message) { }

        public void UpdateFile(MessageViewModel message, File file)
        {
            var text = message.Content as MessageText;
            if (text == null)
            {
                return;
            }

            var LinkPreview = text.LinkPreview;
            if (LinkPreview == null)
            {
                return;
            }

            var small = LinkPreview.GetPhoto()?.GetSmall();
            if (small == null)
            {
                return;
            }

            if (small.Photo.Id != file.Id)
            {
                return;
            }

            if (file.Local.IsDownloadingCompleted)
            {
                double ratioX = (double)48 / small.Width;
                double ratioY = (double)48 / small.Height;
                double ratio = Math.Max(ratioX, ratioY);

                var width = (int)(small.Width * ratio);
                var height = (int)(small.Height * ratio);

                Texture.Source = new BitmapImage(new Uri("file:///" + file.Local.Path)) { DecodePixelWidth = width, DecodePixelHeight = height, DecodePixelType = DecodePixelType.Logical };
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
            {
                message.ProtoService.DownloadFile(file.Id, 1);
            }
        }

        public bool IsValid(MessageContent content, bool primary)
        {
            return content is MessageText text && text.LinkPreview != null && text.LinkPreview.IsSmallPhoto();
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            var text = _message.Content as MessageText;
            if (text == null)
            {
                return;
            }

            var LinkPreview = text.LinkPreview;
            if (LinkPreview == null)
            {
                return;
            }

            _message?.Delegate?.OpenWebPage(LinkPreview);
        }
    }
}
