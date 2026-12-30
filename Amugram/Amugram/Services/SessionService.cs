using System.ComponentModel;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Navigation;
using Amugram.ViewModels;

namespace Amugram.Services
{
    public interface ISessionService : INotifyPropertyChanged
    {
        int Id { get; }
        long UserId { get; }

        bool IsActive { get; set; }

        int UnreadCount { get; }



        IProtoService ProtoService { get; }
        ISettingsService Settings { get; }
        IEventAggregator Aggregator { get; }

        Task<BaseObject> SetAuthenticationPhoneNumberAsync(SetAuthenticationPhoneNumber function);
    }

    public class SessionService : TLViewModelBase, ISessionService, IHandle<UpdateUnreadMessageCount>, IHandle<UpdateUnreadChatCount>, IHandle<UpdateAuthorizationState>, IHandle<UpdateConnectionState>
    {
        private readonly ILifetimeService _lifetimeService;
        private readonly int _id;

        public SessionService(int session, bool selected, IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, ILifetimeService lifecycleService)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            var startupTimer = System.Diagnostics.Stopwatch.StartNew();
            Amugram.Common.StartupDiagnostics.Stage("Services.session.initialize.begin:" + session);
            _lifetimeService = lifecycleService;
            _id = session;

            aggregator.Subscribe(this);

            IsActive = selected;

            var concreteProtoService = ProtoService as ProtoService;
            var initializationTask = concreteProtoService?.InitializationTask;
            if (initializationTask != null && !initializationTask.IsCompleted)
            {
                Amugram.Common.StartupDiagnostics.Stage("Services.session.initialUnreadCount.deferred:" + session);
                _ = LoadInitialUnreadCountAsync(initializationTask);
            }
            else
            {
                LoadInitialUnreadCount(session);
            }

            Amugram.Common.StartupDiagnostics.Stage("Services.session.initialize.done:" + session + ":" + startupTimer.ElapsedMilliseconds);
        }

        private async Task LoadInitialUnreadCountAsync(Task initializationTask)
        {
            try
            {
                await initializationTask.ConfigureAwait(false);
                LoadInitialUnreadCount(_id);
            }
            catch (System.Exception ex)
            {
                Amugram.Common.StartupDiagnostics.Failure(ex, "Services.session.initialUnreadCount.initialize");
            }
        }

        private void LoadInitialUnreadCount(int session)
        {
            try
            {
                var unreadCount = CacheService.GetUnreadCount(new ChatListMain());
                Handle(unreadCount.UnreadChatCount);
                Handle(unreadCount.UnreadMessageCount);
                Amugram.Common.StartupDiagnostics.Stage("Services.session.initialUnreadCount.done:" + session);
            }
            catch (System.Exception ex)
            {
                Amugram.Common.StartupDiagnostics.Failure(ex, "Services.session.initialUnreadCount");
            }
        }

        public int Id => _id;
        public long UserId => ProtoService.Options.MyId;

        private int _unreadCount;
        public int UnreadCount
        {
            get
            {
                return _unreadCount;
            }
            private set
            {
                Set(ref _unreadCount, value);
            }
        }

        private bool _isActive;
        public bool IsActive
        {
            get
            {
                return _isActive;
            }
            set
            {
                //Set(ref _isActive, value);
                _isActive = value;

                if (!value)
                {
                    SetOfflineIfReady(ProtoService.GetAuthorizationState());
                }
            }
        }

        private void SetOfflineIfReady(AuthorizationState authorizationState)
        {
            // A new session is created before SetTdlibParameters completes. Sending
            // SetOption("online") from its initial inactive state is rejected by TDLib.
            // Apply offline presence once that session reaches the logged-in state.
            if (!_isActive && authorizationState is AuthorizationStateReady)
            {
                CacheService.Options.Online = false;
            }
        }

        public void Handle(UpdateUser update)
        {
            if (update.User.Id == CacheService.Options.MyId)
            {
                _lifetimeService.Update();
            }
        }

        public void Handle(UpdateUnreadMessageCount update)
        {
            if (!Settings.Notifications.CountUnreadMessages)
            {
                return;
            }

            if (update.ChatList is ChatListMain)
            {
                if (Settings.Notifications.IncludeMutedChats)
                {
                    BeginOnUIThread(() => UnreadCount = update.UnreadCount, () => _unreadCount = update.UnreadCount);
                }
                else
                {
                    BeginOnUIThread(() => UnreadCount = update.UnreadUnmutedCount, () => _unreadCount = update.UnreadUnmutedCount);
                }
            }
        }

        public void Handle(UpdateUnreadChatCount update)
        {
            if (Settings.Notifications.CountUnreadMessages)
            {
                return;
            }

            if (update.ChatList is ChatListMain)
            {
                if (Settings.Notifications.IncludeMutedChats)
                {
                    BeginOnUIThread(() => UnreadCount = update.UnreadCount, () => _unreadCount = update.UnreadCount);
                }
                else
                {
                    BeginOnUIThread(() => UnreadCount = update.UnreadUnmutedCount, () => _unreadCount = update.UnreadUnmutedCount);
                }
            }
        }

        #region Lifecycle

        private bool _loggingOut;
        private SetAuthenticationPhoneNumber _continueOnLogOut;
        private TaskCompletionSource<BaseObject> _continueResult;

        public Task<BaseObject> SetAuthenticationPhoneNumberAsync(SetAuthenticationPhoneNumber function)
        {
            _loggingOut = false;
            _continueOnLogOut = function;
            _continueResult = new TaskCompletionSource<BaseObject>();

            ProtoService.Send(new LogOut());

            return _continueResult.Task;
        }

        private async void ContinueOnLogOut()
        {
            var function = _continueOnLogOut;
            if (function == null)
            {
                return;
            }

            var source = _continueResult;
            if (source == null)
            {
                return;
            }

            _continueOnLogOut = null;

            var response = await ProtoService.SendAsync(function);
            source.SetResult(response);
        }

        public void Handle(UpdateAuthorizationState update)
        {
            SetOfflineIfReady(update.AuthorizationState);

            if (update.AuthorizationState is AuthorizationStateLoggingOut && _continueOnLogOut == null)
            {
                _loggingOut = true;
            }
            else if (update.AuthorizationState is AuthorizationStateClosed)
            {
                if (_loggingOut)
                {
                    _loggingOut = false;
                    _lifetimeService.Destroy(this);
                }
                else if (_continueOnLogOut != null)
                {
                    ProtoService.TryInitialize();
                }
            }
            else if (update.AuthorizationState is AuthorizationStateWaitPhoneNumber && _continueOnLogOut != null)
            {
                ContinueOnLogOut();
            }
            else
            {
                // Switching away from an unfinished sign-in must not destroy
                // its TDLib client. It can resume when that account is selected.
                _loggingOut = false;
            }

            //if (update.AuthorizationState is AuthorizationStateReady)
            //{
            //    _lifetimeService.Register(this);
            //}
            //else
            //{
            //    _lifetimeService.Unregister(this);
            //}

            foreach (TLWindowContext window in WindowContext.ActiveWrappers)
            {
                window.Handle(this, update);
            }
        }

        public void Handle(UpdateConnectionState update)
        {
            foreach (TLWindowContext window in WindowContext.ActiveWrappers)
            {
                window.Handle(this, update);
            }
        }

        #endregion
    }
}
