using System;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.ViewModels.Delegates;
using Amugram.ViewModels.Settings;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Point = Windows.Foundation.Point;

namespace Amugram.Views.Settings
{
    public sealed partial class SettingsBlockedChatsPage : HostedPage, IFileDelegate
    {
        public SettingsBlockedChatsViewModel ViewModel => DataContext as SettingsBlockedChatsViewModel;

        private bool _openingProfile;
        private bool _pageActive;

        public SettingsBlockedChatsPage()
        {
            InitializeComponent();
            Loaded += (sender, args) => _pageActive = true;
            Unloaded += (sender, args) => _pageActive = false;
            DataContext = TLContainer.Current.Resolve<SettingsBlockedChatsViewModel, IFileDelegate>(this);
        }

        private async void ListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is MessageSender messageSender)
            {
                if (ViewModel.CacheService.TryGetUser(messageSender, out User user))
                {
                    if (_openingProfile) return;
                    _openingProfile = true;
                    try
                    {
                        var response = await ViewModel.ProtoService.SendAsync(new CreatePrivateChat(user.Id, false));
                        if (_pageActive && response is Chat chat)
                        {
                            ViewModel.NavigationService.Navigate(typeof(ProfilePage), chat.Id);
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                    finally
                    {
                        _openingProfile = false;
                    }
                }
                else if (ViewModel.CacheService.TryGetChat(messageSender, out Chat chat))
                {
                    ViewModel.NavigationService.Navigate(typeof(ProfilePage), chat.Id);
                }
            }
        }

        private void Unblock_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.DataContext is MessageSender messageSender)
            {
                // Reuse the ViewModel command so the existing confirmation remains mandatory.
                ViewModel.UnblockCommand.Execute(messageSender);
            }
        }

        #region Recycle

        private void OnChoosingItemContainer(ListViewBase sender, ChoosingItemContainerEventArgs args)
        {
            if (args.ItemContainer == null)
            {
                args.ItemContainer = new ListViewItem();
                args.ItemContainer.Style = sender.ItemContainerStyle;
                args.ItemContainer.ContentTemplate = sender.ItemTemplate;
                args.ItemContainer.ContextRequested += User_ContextRequested;
            }

            args.IsContainerPrepared = true;
        }

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            var cell = args.ItemContainer.ContentTemplateRoot as DesktopProfileCell;
            if (cell == null) return;
            cell.UpdateMessageSender(ViewModel.ProtoService, args.InRecycleQueue ? null : args.Item as MessageSender);
            args.Handled = true;
        }

        #endregion

        private void User_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var flyout = new MenuFlyout();

            var element = sender as FrameworkElement;
            var messageSender = ScrollingHost.ItemFromContainer(element) as MessageSender;

            flyout.Items.Add(new MenuFlyoutItem { Text = Strings.Resources.Unblock, Command = ViewModel.UnblockCommand, CommandParameter = messageSender });

            if (args.TryGetPosition(sender, out Point point))
            {
                if (point.X < 0 || point.Y < 0)
                {
                    point = new Point(Math.Max(point.X, 0), Math.Max(point.Y, 0));
                }

                flyout.ShowAt(sender, point);
            }
        }

        public void UpdateFile(Telegram.Td.Api.File file)
        {
            foreach (MessageSender sender in ScrollingHost.Items)
            {
                User user; Chat chat;
                var changed = ViewModel.CacheService.TryGetUser(sender, out user) && user.UpdateFile(file);
                changed |= ViewModel.CacheService.TryGetChat(sender, out chat) && chat.UpdateFile(file);
                if (!changed) continue;
                var container = ScrollingHost.ContainerFromItem(sender) as SelectorItem;
                (container?.ContentTemplateRoot as DesktopProfileCell)?.UpdateMessageSender(ViewModel.ProtoService, sender);
            }
        }
    }
}
