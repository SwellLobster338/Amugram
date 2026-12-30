using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.ViewModels.Folders;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Amugram.Views.Folders
{
    public sealed partial class FoldersPage : HostedPage
    {
        public FoldersViewModel ViewModel => DataContext as FoldersViewModel;

        public FoldersPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<FoldersViewModel>();
        }

        private void Items_ElementPrepared(Microsoft.UI.Xaml.Controls.ItemsRepeater sender, Microsoft.UI.Xaml.Controls.ItemsRepeaterElementPreparedEventArgs args)
        {
            var border = args.Element as Border;
            var row = border?.Child as Grid;
            if (row == null || row.Children.Count < 3) return;
            var button = row.Children[0] as BadgeButton;
            var filter = row.DataContext as ChatFolderInfo;
            if (button == null || filter == null) return;

            button.Content = filter.Name?.Text?.Text;
            button.Command = ViewModel.EditCommand;
            button.CommandParameter = filter;

            var index = ViewModel.Items.IndexOf(filter);
            var moveUp = row.Children[1] as Button;
            var moveDown = row.Children[2] as Button;
            if (moveUp != null) moveUp.IsEnabled = index > 0;
            if (moveDown != null) moveDown.IsEnabled = index >= 0 && index < ViewModel.Items.Count - 1;
        }

        private void Recommended_ElementPrepared(Microsoft.UI.Xaml.Controls.ItemsRepeater sender, Microsoft.UI.Xaml.Controls.ItemsRepeaterElementPreparedEventArgs args)
        {
            var content = args.Element as Grid;
            var filter = content.DataContext as RecommendedChatFolder;

            var button = content.Children[0] as BadgeButton;
            var add = content.Children[1] as Button;

            button.Content = filter.Folder.Name?.Text?.Text;
            button.Badge = filter.Description;

            add.Command = ViewModel.RecommendCommand;
            add.CommandParameter = filter;
        }

        private void Item_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var flyout = new MenuFlyout();

            var element = sender as FrameworkElement;
            var chat = element.DataContext as ChatFolderInfo;
            if (chat == null) return;
            var index = ViewModel.Items.IndexOf(chat);
            if (index > 0)
            {
                var up = new MenuFlyoutItem { Text = Amugram.Services.LocaleService.Current.GetString("Additional.ProfileMusicMoveUp") };
                up.Click += async (s, e) => await ViewModel.MoveFolderAsync(chat, -1);
                flyout.Items.Add(up);
            }
            if (index >= 0 && index < ViewModel.Items.Count - 1)
            {
                var down = new MenuFlyoutItem { Text = Amugram.Services.LocaleService.Current.GetString("Additional.ProfileMusicMoveDown") };
                down.Click += async (s, e) => await ViewModel.MoveFolderAsync(chat, 1);
                flyout.Items.Add(down);
            }

            flyout.CreateFlyoutItem(ViewModel.DeleteCommand, chat, Strings.Resources.FilterDeleteItem, new FontIcon { Glyph = Icons.Delete });

            args.ShowAt(flyout, element);
        }

        private async void MoveFolder_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button) || !(button.DataContext is ChatFolderInfo folder)) return;
            var direction = string.Equals(button.Tag as string, "Up", System.StringComparison.Ordinal) ? -1 : 1;
            await ViewModel.MoveFolderAsync(folder, direction);
        }

        #region Binding

        private Visibility ConvertCreate(int count)
        {
            return count < 10 ? Visibility.Visible : Visibility.Collapsed;
        }

        #endregion

    }
}
