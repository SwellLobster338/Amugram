using System;
using Amugram.Common;
using Amugram.ViewModels.Chats;
using Telegram.Td.Api;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views.Chats
{
    public sealed partial class ChatInviteLinkPage : HostedPage
    {
        public ChatInviteLinkViewModel ViewModel => DataContext as ChatInviteLinkViewModel;

        public ChatInviteLinkPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<ChatInviteLinkViewModel>();

            Transitions = ApiInfo.CreateSlideTransition();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            DataTransferManager.GetForCurrentView().DataRequested += OnDataRequested;
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            DataTransferManager.GetForCurrentView().DataRequested -= OnDataRequested;
        }

        private void OnDataRequested(DataTransferManager sender, DataRequestedEventArgs args)
        {
            var chat = ViewModel.Chat;
            if (chat != null && Uri.TryCreate(ViewModel.InviteLink, UriKind.Absolute, out var inviteLink))
            {
                args.Request.Data.Properties.Title = chat.Title;
                args.Request.Data.SetWebLink(inviteLink);
            }
        }

        private void Share_Click(object sender, RoutedEventArgs e)
        {
            DataTransferManager.ShowShareUI();
        }

        private async void CopyAdditionalLink_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element && element.Tag is AdditionalChatInviteLink link)
            {
                await ViewModel.CopyAdditionalLinkAsync(link);
            }
        }

        #region Binding

        private string ConvertLinkInfo(Chat chat) => Locale.GetString(
            chat?.Type is ChatTypeSupergroup group && group.IsChannel ? "ChannelLinkInfo" : "LinkInfo");

        #endregion

    }
}
