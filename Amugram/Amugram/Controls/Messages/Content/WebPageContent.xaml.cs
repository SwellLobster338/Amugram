using System;
using System.Threading;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.ViewModels;
using Windows.UI.Xaml;

namespace Amugram.Controls.Messages.Content
{
    public sealed partial class WebPageContent : WebPageContentBase, IContentWithFile
    {
        private CancellationTokenSource _instantViewToken;

        private MessageViewModel _message;
        public MessageViewModel Message => _message;

        public WebPageContent(MessageViewModel message)
        {
            InitializeComponent();
            UpdateMessage(message);
        }

        public void UpdateMessage(MessageViewModel message)
        {
            _instantViewToken?.Cancel();
            _instantViewToken = new CancellationTokenSource();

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

            UpdateWebPage(LinkPreview, Label, TitleLabel, SubtitleLabel, ContentLabel);
            UpdateInstantView(LinkPreview, Button, Run1, Run2, Run3);
            UpdateInstantView(message.ProtoService, _instantViewToken.Token, LinkPreview, Overlay, Subtitle);

            if (LinkPreview.IsMedia())
            {
                Media.Visibility = Visibility.Visible;
                Label.Margin = new Thickness(0, 0, 0, 8);

                UpdateContent(message, LinkPreview);
            }
            else
            {
                Media.Visibility = Visibility.Collapsed;
                Label.Margin = new Thickness(0);
            }
        }

        public void UpdateMessageContentOpened(MessageViewModel message) { }

        private void UpdateContent(MessageViewModel message, LinkPreview LinkPreview)
        {
            if (Media.Child is IContent content && content.IsValid(message.Content, false))
            {
                content.UpdateMessage(message);
            }
            else
            {
                var maxWidth = (double)App.Current.Resources["MessageMaxWidth"];

                if (LinkPreview.GetAnimation() != null)
                {
                    Media.Child = new AnimationContent(message) { MaxWidth = maxWidth };
                }
                else if (LinkPreview.GetAudio() != null)
                {
                    Media.Child = new AudioContent(message);
                }
                else if (LinkPreview.GetDocument() != null)
                {
                    if (string.Equals(LinkPreview.Type.GetLegacyTypeName(), "telegram_background", StringComparison.OrdinalIgnoreCase))
                    {
                        Media.Child = new DocumentPhotoContent(message);
                    }
                    else
                    {
                        Media.Child = new DocumentContent(message);
                    }
                }
                else if (LinkPreview.GetSticker() != null)
                {
                    if (LinkPreview.GetSticker().IsAnimatedCompat())
                    {
                        Media.Child = new AnimatedStickerContent(message);
                    }
                    else if (LinkPreview.GetSticker().IsVideoStickerCompat())
                    {
                        Media.Child = new VideoStickerContent(message);
                    }
                    else
                    {
                        Media.Child = new StickerContent(message);
                    }
                }
                else if (LinkPreview.GetVideo() != null)
                {
                    Media.Child = new VideoContent(message) { MaxWidth = maxWidth };
                }
                else if (LinkPreview.GetVideoNote() != null)
                {
                    Media.Child = new VideoNoteContent(message);
                }
                else if (LinkPreview.GetVoiceNote() != null)
                {
                    Media.Child = new VoiceNoteContent(message);
                }
                else if (LinkPreview.GetPhoto() != null)
                {
                    // Photo at last: web page preview might have both a file and a thumbnail
                    Media.Child = new PhotoContent(message) { MaxWidth = maxWidth };
                }
                else
                {
                    Media.Child = null;
                }
            }
        }

        public void UpdateFile(MessageViewModel message, File file)
        {
            if (Media.Child is IContentWithFile content && content.IsValid(message.Content, false))
            {
                content.UpdateFile(message, file);
            }
        }

        public bool IsValid(MessageContent content, bool primary)
        {
            return content is MessageText text && text.LinkPreview != null && !text.LinkPreview.IsSmallPhoto();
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

            _message.Delegate.OpenWebPage(LinkPreview);
        }
    }
}
