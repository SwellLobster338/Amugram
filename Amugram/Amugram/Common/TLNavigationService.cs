using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Controls;
using Amugram.Navigation.Services;
using Amugram.Services;
using Amugram.Views;
using Amugram.Views.Popups;
using Amugram.Views.Settings;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.WindowManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Common
{
    public class TLNavigationService : NavigationService
    {
        private readonly IProtoService _protoService;
        private readonly IPasscodeService _passcodeService;
        private readonly Dictionary<long, Task<BaseObject>> _supergroupLookups = new Dictionary<long, Task<BaseObject>>();

        // Navigation runs on the UI thread. Share an outstanding lookup when a
        // user opens the same uncached channel repeatedly.
        private Task<BaseObject> GetSupergroupLookup(long id)
        {
            if (_supergroupLookups.TryGetValue(id, out var existing)) return existing;
            var lookup = _protoService.SendAsync(new GetSupergroup(id));
            _supergroupLookups[id] = lookup;
            _ = RemoveCompletedLookupAsync(id, lookup);
            return lookup;
        }

        private async Task RemoveCompletedLookupAsync(long id, Task<BaseObject> lookup)
        {
            try { await lookup; }
            catch { /* The navigation caller handles lookup failures. */ }
            finally
            {
                if (_supergroupLookups.TryGetValue(id, out var current) && ReferenceEquals(current, lookup))
                    _supergroupLookups.Remove(id);
            }
        }

        private Dictionary<string, AppWindow> _instantWindows = new Dictionary<string, AppWindow>();

        public TLNavigationService(IProtoService protoService, Frame frame, int session, string id)
            : base(frame, session, id)
        {
            _protoService = protoService;
            _passcodeService = TLContainer.Current.Passcode;
        }

        public int SessionId => _protoService.SessionId;
        public IProtoService ProtoService => _protoService;

        public async void NavigateToInstant(string url)
        {
            //if (ApiInformation.IsTypePresent("Windows.UI.WindowManagement.AppWindow"))
            //{
            //    _instantWindows.TryGetValue(url, out AppWindow window);
            //    if (window == null)
            //    {
            //        var nav = BootStrapper.Current.NavigationServiceFactory(BootStrapper.BackButton.Ignore, BootStrapper.ExistingContent.Exclude, 0, "0", false);
            //        var frame = BootStrapper.Current.CreateRootElement(nav);
            //        nav.Navigate(typeof(InstantPage), url);

            //        window = await AppWindow.TryCreateAsync();
            //        window.PersistedStateId = "InstantView";
            //        window.TitleBar.ExtendsContentIntoTitleBar = true;
            //        window.Closed += (s, args) =>
            //        {
            //            _instantWindows.Remove(url);
            //            frame = null;
            //            window = null;
            //        };

            //        _instantWindows[url] = window;
            //        ElementCompositionPreview.SetAppWindowContent(window, frame);
            //    }

            //    await window.TryShowAsync();
            //    window.RequestMoveAdjacentToCurrentView();
            //}
            //else
            {
                Navigate(typeof(InstantPage), url);
            }
        }

        public async void NavigateToSender(MessageSender sender)
        {
            if (sender is MessageSenderUser user)
            {
                var response = await ProtoService.SendAsync(new CreatePrivateChat(user.UserId, false));
                if (response is Chat chat)
                {
                    Navigate(typeof(ProfilePage), chat.Id);
                }
            }
            else if (sender is MessageSenderChat chat)
            {
                Navigate(typeof(ProfilePage), chat.ChatId);
            }
        }

        public async void NavigateToChat(Chat chat, long? message = null, long? thread = null, string accessToken = null, IDictionary<string, object> state = null, bool scheduled = false, bool force = true)
        {
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "T0";
#endif
            if (chat == null)
            {
                return;
            }

            Task<BaseObject> pendingSupergroupLookup = null;
            var separateWindow = false;
            var coreWindow = Window.Current?.CoreWindow;
            var ctrl = coreWindow != null && coreWindow.GetKeyState(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
            var shift = coreWindow != null && coreWindow.GetKeyState(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);
            separateWindow = shift && !ctrl;

            if (chat.Type is ChatTypePrivate privata)
            {
                // Do not block chat navigation waiting for peer metadata. On TDLib 1.8.67
                // Chat can arrive before the legacy User cache has caught up.
                var user = _protoService.GetUser(privata.UserId);
                if (user != null)
                {
                    var reason = user.GetRestrictionReason();
                    if (reason != null && reason.Length > 0)
                    {
                        await MessagePopup.ShowAsync(reason, Strings.Resources.AppName, Strings.Resources.OK);
                        return;
                    }
                }
            }
            else if (chat.Type is ChatTypeSupergroup super)
            {
                var supergroup = _protoService.GetSupergroup(super.SupergroupId);
                if (supergroup == null && !separateWindow)
                {
                    // Start metadata retrieval, but do not hold the chat's first
                    // navigation frame on this network response. Validate the
                    // result after navigation below and ignore it if the user moved.
                    pendingSupergroupLookup = GetSupergroupLookup(super.SupergroupId);
                }
                else
                {
                    if (supergroup == null)
                    {
                        supergroup = await _protoService.SendAsync(new GetSupergroup(super.SupergroupId)) as Supergroup;
                    }

                    if (supergroup != null && supergroup.Status is ChatMemberStatusLeft && string.IsNullOrEmpty(supergroup.GetActiveUsername()) && !supergroup.HasLocation && !supergroup.HasLinkedChat && !_protoService.IsChatAccessible(chat))
                    {
                        await MessagePopup.ShowAsync(Strings.Resources.ChannelCantOpenPrivate, Strings.Resources.AppName, Strings.Resources.OK);
                        return;
                    }

                    var reason = supergroup?.GetRestrictionReason();
                    if (reason != null && reason.Length > 0)
                    {
                        await MessagePopup.ShowAsync(reason, Strings.Resources.AppName, Strings.Resources.OK);
                        return;
                    }
                }
            }

            // Match Telegram Android's getTopicsOrChat routing: a forum is
            // shown as its topic list only when the account's synchronized
            // Chat.ViewAsTopics preference is enabled. Message deep links,
            // explicit topic routes and scheduled messages keep their target.
            var routedToForumTopics = chat.Type is ChatTypeSupergroup && chat.ViewAsTopics &&
                message == null && thread == null && !scheduled;
            if (routedToForumTopics)
            {
                Navigate(typeof(ForumTopicsPage), chat.Id, state);
            }
            else
            {

#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "TP";
#endif
            if (Frame.Content is ChatPage page && CurrentPageParam is long currentChatId && chat.Id.Equals(currentChatId) && thread == null && !scheduled)
            {
                if (message != null)
                {
                    await page.ViewModel.LoadMessageSliceAsync(null, message.Value);
                }
                else
                {
                    await page.ViewModel.LoadMessageSliceAsync(null, chat.LastMessage?.Id ?? long.MaxValue, VerticalAlignment.Bottom);
                }

                page.ViewModel.TextField?.Focus(FocusState.Programmatic);

                if (App.DataPackages.TryRemove(chat.Id, out DataPackageView package))
                {
                    await page.ViewModel.HandlePackageAsync(package);
                }
            }
            else
            {
                //NavigatedEventHandler handler = null;
                //handler = async (s, args) =>
                //{
                //    Frame.Navigated -= handler;

                //    if (args.Content is DialogPage page1 /*&& chat.Id.Equals((long)args.Parameter)*/)
                //    {
                //        if (message.HasValue)
                //        {
                //            await page1.ViewModel.LoadMessageSliceAsync(null, message.Value);
                //        }
                //    }
                //};

                //Frame.Navigated += handler;

                state = state ?? new Dictionary<string, object>();

                if (message != null)
                {
                    state["message_id"] = message.Value;
                }

                if (accessToken != null)
                {
                    state["access_token"] = accessToken;
                }

#if DEBUG
                Amugram.Common.StartupDiagnostics.ChatStage = "TK";
#endif
                if (shift && !ctrl)
                {
                    Type target;
                    object parameter;

                    if (thread != null)
                    {
                        target = typeof(ChatThreadPage);
                        parameter = $"{chat.Id};{thread}";
                    }
                    else if (scheduled)
                    {
                        target = typeof(ChatScheduledPage);
                        parameter = chat.Id;
                    }
                    else
                    {
                        target = typeof(ChatPage);
                        parameter = chat.Id;
                    }

                    await OpenAsync(target, parameter);
                }
                else
                {
                    if (Frame.Content is ChatPage chatPage && thread == null && !scheduled && !force)
                    {
                        chatPage.ViewModel.OnNavigatingFrom(null);

                        chatPage.Dispose();
                        chatPage.Activate();
                        chatPage.ViewModel.NavigationService = this;
                        chatPage.ViewModel.Dispatcher = Dispatcher;
                        await chatPage.ViewModel.OnNavigatedToAsync(chat.Id, Windows.UI.Xaml.Navigation.NavigationMode.New, state);

                        FrameFacade.RaiseNavigated(chat.Id);
                    }
                    else
                    {
                        Type target;
                        object parameter;

                        if (thread != null)
                        {
                            target = typeof(ChatThreadPage);
                            parameter = $"{chat.Id};{thread}";
                        }
                        else if (scheduled)
                        {
                            target = typeof(ChatScheduledPage);
                            parameter = chat.Id;
                        }
                        else
                        {
                            target = typeof(ChatPage);
                            parameter = chat.Id;
                        }

#if DEBUG
                        Amugram.Common.StartupDiagnostics.ChatStage = "T1";
#endif
                        Navigate(target, parameter, state);
                    }
                }
            }
            }

            if (pendingSupergroupLookup != null)
            {
                try
                {
                    var result = await pendingSupergroupLookup as Supergroup;
                    if (result == null || !IsCurrentChatDestination(chat.Id, thread, scheduled, chat.ViewAsTopics && message == null && thread == null && !scheduled))
                    {
                        return;
                    }

                    if (result.Status is ChatMemberStatusLeft && string.IsNullOrEmpty(result.GetActiveUsername()) && !result.HasLocation && !result.HasLinkedChat && !_protoService.IsChatAccessible(chat))
                    {
                        await ShowDeferredChatRestrictionAsync(Strings.Resources.ChannelCantOpenPrivate, chat.Id, thread, scheduled, chat.ViewAsTopics && message == null && thread == null && !scheduled);
                        return;
                    }

                    var reason = result.GetRestrictionReason();
                    if (!string.IsNullOrEmpty(reason))
                    {
                        await ShowDeferredChatRestrictionAsync(reason, chat.Id, thread, scheduled, chat.ViewAsTopics && message == null && thread == null && !scheduled);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("Deferred chat peer validation failed: " + ex.GetType().Name);
                }
            }
        }

        private bool IsCurrentChatDestination(long chatId, long? thread, bool scheduled, bool topics)
        {
            var expectedType = topics ? typeof(ForumTopicsPage)
                : thread.HasValue ? typeof(ChatThreadPage)
                : scheduled ? typeof(ChatScheduledPage)
                : typeof(ChatPage);
            object expectedParameter = thread.HasValue ? (object)$"{chatId};{thread.Value}" : chatId;
            return Frame.Content?.GetType() == expectedType && Equals(CurrentPageParam, expectedParameter);
        }

        private async Task ShowDeferredChatRestrictionAsync(string reason, long chatId, long? thread, bool scheduled, bool topics)
        {
            if (!IsCurrentChatDestination(chatId, thread, scheduled, topics))
            {
                return;
            }

            await MessagePopup.ShowAsync(reason, Strings.Resources.AppName, Strings.Resources.OK);

            // Metadata can arrive while the user is still on the target, but the
            // popup itself is asynchronous. Recheck before going back so a newer
            // destination is never popped by this stale restriction result.
            if (IsCurrentChatDestination(chatId, thread, scheduled, topics) && Frame.CanGoBack)
            {
                Frame.GoBack();
            }
        }

        public async void NavigateToChat(long chatId, long? message = null, long? thread = null, string accessToken = null, IDictionary<string, object> state = null, bool scheduled = false, bool force = true)
        {
            var chat = _protoService.GetChat(chatId);
            if (chat == null)
            {
                var sourcePage = Frame.Content;
                var sourceParameter = CurrentPageParam;
                chat = await _protoService.SendAsync(new GetChat(chatId)) as Chat;
                // A slow cache miss must not replace a destination the user
                // opened while this request was in flight.
                if (!ReferenceEquals(Frame.Content, sourcePage) || !Equals(CurrentPageParam, sourceParameter))
                {
                    return;
                }
            }

            if (chat == null)
            {
                return;
            }

            NavigateToChat(chat, message, thread, accessToken, state, scheduled, force);
        }

        public async void NavigateToPasscode()
        {
            if (_passcodeService.IsEnabled)
            {
                var dialog = new SettingsPasscodeConfirmPopup(passcode => Task.FromResult(!_passcodeService.Check(passcode)), _passcodeService.IsSimple);
                dialog.IsSimple = _passcodeService.IsSimple;

                var confirm = await dialog.ShowAsync();
                if (confirm == ContentDialogResult.Primary)
                {
                    Navigate(typeof(SettingsPasscodePage));
                }
            }
            else
            {
                Navigate(typeof(SettingsPasscodePage));
            }
        }
    }
}
