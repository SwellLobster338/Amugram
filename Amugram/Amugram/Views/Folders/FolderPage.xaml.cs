using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Services;
using Amugram.ViewModels;
using Amugram.ViewModels.Folders;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;

namespace Amugram.Views.Folders
{
    public sealed partial class FolderPage : HostedPage
    {
        public FolderViewModel ViewModel => DataContext as FolderViewModel;

        public FolderPage()
        {
            InitializeComponent();
            var viewModel = TLContainer.Current.Resolve<FolderViewModel>();
            viewModel.LoadInviteLinksOnNavigation = true;
            DataContext = viewModel;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            TitleField.Focus(FocusState.Keyboard);
        }

        private bool _choosingInviteChats;

        private async void RetryInviteLinks_Click(object sender, RoutedEventArgs e)
            => await ViewModel.LoadInviteLinksAsync();

        private async void CreateInviteLink_Click(object sender, RoutedEventArgs e)
        {
            if (_choosingInviteChats) return;
            _choosingInviteChats = true;
            var generation = ViewModel.FolderGeneration;
            try
            {
                var candidates = await ViewModel.GetInviteCandidatesAsync();
                if (candidates == null || candidates.Count == 0 || generation != ViewModel.FolderGeneration) return;

                var selection = await ShowInviteChatPickerAsync(ViewModel.ProtoService, candidates, InviteText("ChooseChats"),
                    Strings.Resources.CreateLink, true, () => generation == ViewModel.FolderGeneration);
                if (selection.ChatIds != null && generation == ViewModel.FolderGeneration)
                {
                    await ViewModel.CreateInviteLinkAsync(selection.Name, selection.ChatIds);
                }
            }
            finally
            {
                _choosingInviteChats = false;
            }
        }

        private void InviteLink_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is FrameworkElement target) || !(target.DataContext is ChatFolderInviteLink link) || ViewModel.InviteLinksBusy) return;

            var menu = new MenuFlyout();
            var share = new MenuFlyoutItem { Text = Strings.Resources.ShareLink };
            share.Click += (s, args) => MessageHelper.NavigateToShare(link.InviteLink, true);
            menu.Items.Add(share);

            var copy = new MenuFlyoutItem { Text = Strings.Resources.CopyLink };
            copy.Click += async (s, args) =>
            {
                var data = new DataPackage();
                data.SetText(link.InviteLink);
                ClipboardEx.TrySetContent(data);
                await MessagePopup.ShowAsync(Strings.Resources.LinkCopied, Strings.Resources.AppName, Strings.Resources.OK);
            };
            menu.Items.Add(copy);

            if (link.ChatIds?.Count > 0)
            {
                var rename = new MenuFlyoutItem { Text = Strings.Resources.EditName };
                rename.Click += async (s, args) =>
                {
                    var generation = ViewModel.FolderGeneration;
                    var name = new TextBox { Header = InviteText("Name"), Text = link.Name ?? string.Empty, MaxLength = 32 };
                    var dialog = new ContentPopup
                    {
                        Title = Strings.Resources.EditName,
                        Content = name,
                        PrimaryButtonText = Strings.Resources.Save,
                        SecondaryButtonText = Strings.Resources.Cancel
                    };
                    var confirm = await dialog.ShowQueuedAsync(() => generation == ViewModel.FolderGeneration);
                    if (confirm == ContentDialogResult.Primary && generation == ViewModel.FolderGeneration)
                    {
                        await ViewModel.RenameInviteLinkAsync(link, name.Text.Trim());
                    }
                };
                menu.Items.Add(rename);

                var editChats = new MenuFlyoutItem { Text = InviteText("ChooseChats") };
                editChats.Click += async (s, args) =>
                {
                    if (_choosingInviteChats) return;
                    _choosingInviteChats = true;
                    var generation = ViewModel.FolderGeneration;
                    try
                    {
                        var candidates = await ViewModel.GetInviteCandidatesAsync();
                        if (candidates == null || candidates.Count == 0 || generation != ViewModel.FolderGeneration) return;
                        if (link.ChatIds.Except(candidates.Select(chat => chat.Id)).Any())
                        {
                            await MessagePopup.ShowAsync(Strings.Resources.ErrorOccurred, Strings.Resources.AppName, Strings.Resources.OK);
                            return;
                        }
                        var selection = await ShowInviteChatPickerAsync(ViewModel.ProtoService, candidates, InviteText("ChooseChats"),
                            Strings.Resources.Save, false, () => generation == ViewModel.FolderGeneration, link.ChatIds);
                        if (selection.ChatIds != null && generation == ViewModel.FolderGeneration)
                        {
                            await ViewModel.UpdateInviteLinkChatsAsync(link, selection.ChatIds);
                        }
                    }
                    finally
                    {
                        _choosingInviteChats = false;
                    }
                };
                menu.Items.Add(editChats);
            }

            var revoke = new MenuFlyoutItem { Text = Strings.Resources.RevokeLink };
            revoke.Click += async (s, args) =>
            {
                var generation = ViewModel.FolderGeneration;
                var confirm = await MessagePopup.ShowAsync(InviteText("RevokeConfirm"), Strings.Resources.RevokeLink,
                    Strings.Resources.RevokeLink, Strings.Resources.Cancel);
                if (confirm == ContentDialogResult.Primary && generation == ViewModel.FolderGeneration)
                {
                    await ViewModel.DeleteInviteLinkAsync(link);
                }
            };
            menu.Items.Add(revoke);
            menu.ShowAt(target);
        }

        internal static async Task<(string Name, List<long> ChatIds)> ShowInviteChatPickerAsync(IProtoService service, IEnumerable<Chat> chats,
            string title, string action, bool canNameLink, Func<bool> canShow = null, IEnumerable<long> selectedChatIds = null)
        {
            var choices = chats.Select(chat => new InviteChatChoice(chat.Id, service.GetTitle(chat))).ToList();
            var list = new ListView
            {
                ItemsSource = choices,
                DisplayMemberPath = nameof(InviteChatChoice.Title),
                SelectionMode = ListViewSelectionMode.Multiple,
                MaxHeight = 260
            };
            var panel = new StackPanel();
            TextBox name = null;
            if (canNameLink)
            {
                name = new TextBox { Header = InviteText("Name"), MaxLength = 32, Margin = new Thickness(0, 0, 0, 8) };
                panel.Children.Add(name);
            }
            else if (selectedChatIds == null)
            {
                panel.Children.Add(new TextBlock { Text = InviteText("ImportHint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
                foreach (var choice in choices) list.SelectedItems.Add(choice);
            }
            else
            {
                var selectedIds = new HashSet<long>(selectedChatIds);
                foreach (var choice in choices.Where(choice => selectedIds.Contains(choice.ChatId))) list.SelectedItems.Add(choice);
            }
            panel.Children.Add(list);

            var dialog = new ContentPopup
            {
                Title = title,
                Content = panel,
                PrimaryButtonText = action,
                SecondaryButtonText = Strings.Resources.Cancel,
                IsPrimaryButtonEnabled = list.SelectedItems.Count > 0
            };
            list.SelectionChanged += (sender, args) => dialog.IsPrimaryButtonEnabled = list.SelectedItems.Count > 0;
            var confirm = await dialog.ShowQueuedAsync(canShow);
            if (confirm != ContentDialogResult.Primary) return (null, null);

            var selected = list.SelectedItems.OfType<InviteChatChoice>().Select(choice => choice.ChatId).ToList();
            return (name?.Text.Trim() ?? string.Empty, selected);
        }

        internal static string InviteText(string key) => LocaleService.Current.GetString("Additional.FolderInvite" + key);

        [Windows.UI.Xaml.Data.Bindable]
        public sealed class InviteChatChoice
        {
            public InviteChatChoice(long chatId, string title)
            {
                ChatId = chatId;
                Title = title;
            }

            public long ChatId { get; }
            public string Title { get; }
        }

        private void OnElementPrepared(Microsoft.UI.Xaml.Controls.ItemsRepeater sender, Microsoft.UI.Xaml.Controls.ItemsRepeaterElementPreparedEventArgs args)
        {
            var button = args.Element as Button;
            var content = button.Content as Grid;

            var element = button.DataContext as ChatFilterElement;

            var title = content.Children[1] as TextBlock;
            var photo = content.Children[0] as ProfilePicture;

            if (element is FilterChat chat)
            {
                title.Text = ViewModel.ProtoService.GetTitle(chat.Chat);
                photo.Source = PlaceholderHelper.GetChat(ViewModel.ProtoService, chat.Chat, 36);
            }
            else if (element is FilterFlag flag)
            {
                switch (flag.Flag)
                {
                    case ChatListFilterFlags.IncludeContacts:
                        title.Text = Strings.Resources.FilterContacts;
                        break;
                    case ChatListFilterFlags.IncludeNonContacts:
                        title.Text = Strings.Resources.FilterNonContacts;
                        break;
                    case ChatListFilterFlags.IncludeGroups:
                        title.Text = Strings.Resources.FilterGroups;
                        break;
                    case ChatListFilterFlags.IncludeChannels:
                        title.Text = Strings.Resources.FilterChannels;
                        break;
                    case ChatListFilterFlags.IncludeBots:
                        title.Text = Strings.Resources.FilterBots;
                        break;

                    case ChatListFilterFlags.ExcludeMuted:
                        title.Text = Strings.Resources.FilterMuted;
                        break;
                    case ChatListFilterFlags.ExcludeRead:
                        title.Text = Strings.Resources.FilterRead;
                        break;
                    case ChatListFilterFlags.ExcludeArchived:
                        title.Text = Strings.Resources.FilterArchived;
                        break;
                }

                photo.Source = PlaceholderHelper.GetGlyph(MainPage.GetFilterIcon(flag.Flag), (int)flag.Flag, 36);
            }

            //button.Command = ViewModel.OpenChatCommand;
            //button.CommandParameter = nearby;
        }

        private void Include_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var viewModel = ViewModel;
            if (viewModel == null)
            {
                return;
            }

            var flyout = new MenuFlyout();

            var element = sender as FrameworkElement;
            var chat = element.DataContext as ChatFilterElement;

            flyout.CreateFlyoutItem(viewModel.RemoveIncludeCommand, chat, Strings.Resources.StickersRemove, new FontIcon { Glyph = Icons.Delete });

            args.ShowAt(flyout, element);
        }

        private void Exclude_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var viewModel = ViewModel;
            if (viewModel == null)
            {
                return;
            }

            var flyout = new MenuFlyout();

            var element = sender as FrameworkElement;
            var chat = element.DataContext as ChatFilterElement;

            flyout.CreateFlyoutItem(viewModel.RemoveExcludeCommand, chat, Strings.Resources.StickersRemove, new FontIcon { Glyph = Icons.Delete });

            args.ShowAt(flyout, element);
        }

        private void Emoji_Click(object sender, RoutedEventArgs e)
        {
            EmojiList.ItemsSource = Icons.Filters;
            EmojiList.SelectedItem = ViewModel.Icon;

            var flyout = FlyoutBase.GetAttachedFlyout(EmojiButton);

            if (ApiInfo.CanUseNewFlyoutPlacementMode)
            {
                flyout.ShowAt(EmojiButton, new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight });
            }
            else
            {
                flyout.ShowAt(EmojiButton);
            }
        }

        private void EmojiList_ItemClick(object sender, ItemClickEventArgs e)
        {
            FlyoutBase.GetAttachedFlyout(EmojiButton).Hide();

            if (e.ClickedItem is ChatFilterIcon icon)
            {
                ViewModel.SetIcon(icon);
            }
        }

        private void EmojiList_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                return;
            }

            if (args.ItemContainer.ContentTemplateRoot is BitmapIcon image && args.Item is ChatFilterIcon icon)
            {
                image.UriSource = new Uri($"ms-appx:///Assets/Filters/{icon}.png");
            }
        }

        #region Binding

        private string ConvertTitle(ChatFolder filter)
        {
            return filter == null ? Strings.Resources.FilterNew : filter.Name?.Text?.Text;
        }

        private Uri ConvertEmoji(ChatFilterIcon icon)
        {
            return new Uri($"ms-appx:///Assets/Filters/{icon}.png");
        }

        #endregion
    }
}
