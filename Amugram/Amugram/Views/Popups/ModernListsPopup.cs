using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Views.Popups
{
    public enum ModernListKind { Stories, DirectMessages, Gifts, QuickReplies }

    public sealed class ModernListsPopup : ModernFeaturePopup
    {
        private readonly ModernListKind _kind;
        private readonly long _chatId;
        private readonly Action<long, long> _openMessage;
        private readonly StackPanel _items = new Amugram.Controls.MobileStackPanel { ItemSpacing = 8 };
        private readonly TextBox _search = new TextBox { PlaceholderText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText229") };
        private readonly List<ReceivedGift> _gifts = new List<ReceivedGift>();
        private string _giftOffset = "";
        private bool _giftEnd;
        private bool _loading;

        public ModernListsPopup(IProtoService service, ModernListKind kind, long chatId = 0, Action<long, long> openMessage = null)
            : base(service, kind == ModernListKind.Stories ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText230")
                : kind == ModernListKind.Gifts ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText231") : kind == ModernListKind.QuickReplies ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText007") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText090"))
        {
            _kind = kind; _chatId = chatId; _openMessage = openMessage;
            if (kind == ModernListKind.QuickReplies)
            {
                Title = LocaleService.Current.GetString("Desktop.BusinessReplies");
                Content = new Amugram.Views.Desktop.DesktopBusinessRepliesView(Service, popup => popup.ShowQueuedAsync());
                return;
            }
            var section = Panel.Children.Count;
            Panel.Children.Add(_search);
            _search.TextChanged += (s, e) => Render();
            if (kind == ModernListKind.Stories)
            {
                if (chatId != 0)
                    Action(Symbol.Pictures, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText232"), async () =>
                    {
                        await new ProfileStoriesGrid(service, chatId, false).ShowQueuedAsync();
                    });
                else
                {
                    Action(Symbol.Clock, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText233"), async () =>
                    {
                        var chat = await Request(new CreatePrivateChat(service.Options.MyId, false)) as Chat;
                        await new ProfileStoriesGrid(service, chat.Id, true).ShowQueuedAsync();
                    });
                    Action(Symbol.Send, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText123"), async () => { await new CreateStoryPopup(service).ShowQueuedAsync(); });
                }
            }
            if (kind == ModernListKind.QuickReplies)
                Action(Symbol.Add, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText234"), async () => { await new QuickReplyEditorPopup(service).ShowQueuedAsync(); });
            Action(Symbol.Refresh, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText235"), LoadAsync);
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText236")); section = Panel.Children.Count;
            Panel.Children.Add(_items);
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText237"));
            Closed += (s, e) => Service.ModernFeatures.Changed -= Store_Changed;
            Opened += async (s, e) =>
            {
                Service.ModernFeatures.Changed += Store_Changed;
                try { await LoadAsync(); }
                catch (Exception ex) { if (!IsClosed) await Amugram.Controls.MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
            };
        }

        private async void Store_Changed(object sender, EventArgs e)
        {
            try { await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => { if (!IsClosed) Render(); }); }
            catch { /* The view's dispatcher may have closed during account logout. */ }
        }

        private async Task LoadAsync()
        {
            if (_loading || IsClosed) return;
            _loading = true; Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText227");
            try
            {
                BaseObject result;
                switch (_kind)
                {
                    case ModernListKind.Stories:
                        result = await Service.SendAsync(_chatId == 0 ? (Function)new LoadActiveStories(new StoryListMain()) : new GetChatActiveStories(_chatId));
                        if (result is ChatActiveStories active) Service.ModernFeatures.Stories[active.ChatId] = active;
                        break;
                    case ModernListKind.DirectMessages:
                        result = await Service.SendAsync(new LoadDirectMessagesChatTopics(_chatId, 40)); break;
                    case ModernListKind.QuickReplies:
                        result = await Service.SendAsync(new LoadQuickReplyShortcuts()); break;
                    default:
                        if (_giftEnd) { Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText238"); return; }
                        var owner = _chatId == 0 ? (MessageSender)new MessageSenderUser(Service.Options.MyId)
                            : Service.GetChat(_chatId)?.Type is ChatTypePrivate user ? (MessageSender)new MessageSenderUser(user.UserId) : new MessageSenderChat(_chatId);
                        result = await Service.SendAsync(new GetReceivedGifts("", owner, 0, false, false, false, false, false, false, false, false, false, _giftOffset, 40));
                        if (result is ReceivedGifts gifts)
                        {
                            foreach (var gift in gifts.Gifts)
                                ProfileGiftHelper.Add(_gifts, gift);
                            _giftOffset = gifts.NextOffset;
                            _giftEnd = string.IsNullOrEmpty(_giftOffset);
                        }
                        break;
                }
                if (IsClosed) return;
                if (result is Error error && error.Code != 404) await Amugram.Controls.MessagePopup.ShowAsync(error.Message, Title, Strings.Resources.OK);
                else Status.Text = result is Error ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText239") : string.Empty;
                Render();
            }
            finally { _loading = false; }
        }

        private bool Matches(string text) => string.IsNullOrEmpty(_search.Text)
            || (text ?? "").IndexOf(_search.Text, StringComparison.CurrentCultureIgnoreCase) >= 0;

        private void Row(string text, Func<Task> action)
        {
            Row(text, null, action);
        }

        private void Row(string text, ImageSource avatar, Func<Task> action)
        {
            if (!Matches(text)) return;
            var symbol = _kind == ModernListKind.Stories ? Symbol.Pictures : _kind == ModernListKind.DirectMessages ? Symbol.Contact : _kind == ModernListKind.QuickReplies ? Symbol.Message : Symbol.Favorite;
            Button button;
            if (_kind == ModernListKind.DirectMessages && avatar != null)
            {
                button = new Amugram.Controls.BadgeButtonWithImage
                {
                    Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontFamily = TextFont },
                    ImageSource = avatar,
                    Style = Application.Current.Resources["ImageSubbadgeBadgeButtonStyle"] as Style,
                    MinHeight = 48,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left
                };
            }
            else
            {
                button = new Amugram.Controls.BadgeButton { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontFamily = TextFont }, Glyph = ((char)symbol).ToString(), Style = Application.Current.Resources["TextGlyphButtonStyle"] as Style, MinHeight = 48, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
            }
            button.Click += async (s, e) =>
            {
                button.IsEnabled = false;
                try { await action(); }
                catch (Exception ex) { if (!IsClosed) await Amugram.Controls.MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
                finally { if (!IsClosed) button.IsEnabled = true; }
            };
            _items.Children.Add(button);
        }

        private string ResolveDirectMessageSender(MessageSender sender, string unknownName, out ImageSource avatar)
        {
            avatar = null;
            if (sender is MessageSenderUser userSender)
            {
                var user = Service.GetUser(userSender.UserId);
                if (user == null) return null;
                avatar = GetCachedSenderAvatar(user.ProfilePhoto?.Small, PlaceholderHelper.GetUser(user, 40));
                return user.GetFullName();
            }
            if (sender is MessageSenderChat chatSender)
            {
                var chat = Service.GetChat(chatSender.ChatId);
                if (chat == null) return null;
                avatar = GetCachedSenderAvatar(chat.Photo?.Small, PlaceholderHelper.GetChat(chat, 40));
                return chat.Title;
            }
            return unknownName;
        }

        private ImageSource GetCachedSenderAvatar(File file, ImageSource placeholder)
        {
            if (file == null) return placeholder;
            if (Service is ProtoService owner) file = owner.GetAvatarFile(file);
            if (file.Local.IsDownloadingCompleted && !string.IsNullOrEmpty(file.Local.Path))
                return PlaceholderHelper.GetAvatarFile(file, 40);
            return placeholder;
        }

        private void Render()
        {
            if (IsClosed) return;
            _items.Children.Clear();
            switch (_kind)
            {
                case ModernListKind.Stories:
                    foreach (var active in Service.ModernFeatures.Stories.Values.Where(x => x.Stories.Count > 0 && (_chatId == 0 ? x.List is StoryListMain : x.ChatId == _chatId)).OrderByDescending(x => x.Order))
                    {
                        var title = Service.GetChat(active.ChatId)?.Title ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText230");
                        foreach (var story in active.Stories)
                            Row(title + " · " + (story.StoryId > active.MaxReadStoryId ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText240") : "") + DateTimeOffset.FromUnixTimeSeconds(story.Date).LocalDateTime.ToString("g"), async () =>
                            {
                                await StoryPreviewWindow.ShowAsync(Service, active.ChatId, story.StoryId, active.Stories);
                            });
                    }
                    break;
                case ModernListKind.DirectMessages:
                    foreach (var topic in Service.ModernFeatures.DirectTopics.Values.Where(x => x.ChatId == _chatId && x.Order != 0).OrderByDescending(x => x.Order))
                    {
                        ImageSource avatar;
                        var name = ResolveDirectMessageSender(topic.SenderId, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText241"), out avatar);
                        var title = (name ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText241")) + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText242") + topic.UnreadCount;
                        Row(title, avatar, async () =>
                        {
                            await new TopicHistoryPopup(Service, topic, name, _openMessage).ShowQueuedAsync();
                        });
                    }
                    break;
                case ModernListKind.QuickReplies:
                    foreach (var reply in Service.ModernFeatures.QuickReplies.Values.OrderBy(x => x.Name))
                        Row("/" + reply.Name + " · " + reply.MessageCount + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText243"), async () =>
                        {
                            await new QuickReplyEditorPopup(Service, reply, _chatId).ShowQueuedAsync();
                        });
                    break;
                case ModernListKind.Gifts:
                    foreach (var gift in _gifts)
                    {
                        var title = gift.Gift is SentGiftUpgraded upgraded ? upgraded.Gift.Title + " #" + upgraded.Gift.Number
                            : gift.Gift is SentGiftRegular regular ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText244") + regular.Gift.StarCount + " Stars" : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText173");
                        Row(title + (gift.IsSaved ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText245") : ""), async () =>
                        {
                            await new ReceivedGiftPopup(Service, gift, _chatId).ShowQueuedAsync();
                        });
                    }
                    break;
            }
            if (_items.Children.Count == 0) _items.Children.Add(new TextBlock { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText246"), TextWrapping = TextWrapping.Wrap });
        }
    }
}
