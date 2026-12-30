using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Services;
using Windows.Foundation;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls.Cells
{
    public sealed partial class UserCell : Grid
    {
        public UserCell()
        {
            InitializeComponent();
        }

        public void UpdateUser(IProtoService protoService, ContainerContentChangingEventArgs args, TypedEventHandler<ListViewBase, ContainerContentChangingEventArgs> callback)
        {
            var user = args.Item as User;
            if (user == null)
            {
                return;
            }

            if (args.Phase == 0)
            {
                EmojiFontFallback.ApplySelectedEmoji(TitleLabel, user.GetFullName());
                CustomEmojiInlineHelper.UpdateEmojiStatus(protoService, user, EmojiStatusIcon, 17);
            }
            else if (args.Phase == 1)
            {
                SubtitleLabel.Text = LastSeenConverter.GetLabel(user, false);
            }
            else if (args.Phase == 2)
            {
                Photo.Source = PlaceholderHelper.GetUser(protoService, user, 36);
            }

            if (args.Phase < 2)
            {
                args.RegisterUpdateCallback(callback);
            }

            args.Handled = true;
        }
    }
}
