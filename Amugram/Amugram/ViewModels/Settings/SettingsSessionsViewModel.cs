using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;
using Amugram.Views.Desktop;

namespace Amugram.ViewModels.Settings
{
    public class SettingsSessionsViewModel : TLViewModelBase
    {
        public SettingsSessionsViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Items = new MvxObservableCollection<KeyedList<SessionsGroup, Session>>();

            TerminateCommand = new RelayCommand<Session>(TerminateExecute);
            TerminateOthersCommand = new RelayCommand(TerminateOtherExecute);
        }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            UpdateSessions();
            await Task.CompletedTask;
        }

        private readonly List<int> _ttlDays = new List<int> { 7, 30, 90, 180, 365 };
        private int _sessionTtl = -1;
        private bool _ttlLoaded, _ttlSaving, _editingSession;
        private bool _isLoadingSessions;
        private string _sessionsLoadError;
        public bool IsLoadingSessions
        {
            get => _isLoadingSessions;
            private set => Set(ref _isLoadingSessions, value);
        }
        public string SessionsLoadError
        {
            get => _sessionsLoadError;
            private set => Set(ref _sessionsLoadError, value);
        }
        public List<string> SessionTtlOptions { get; private set; } = new List<string>
        {
            Locale.Declension("Weeks", 1), Locale.Declension("Months", 1),
            Locale.Declension("Months", 3), Locale.Declension("Months", 6), Locale.Declension("Years", 1)
        };
        public bool IsTtlEnabled => _ttlLoaded && !_ttlSaving;
        public int SessionTtl
        {
            get => _sessionTtl;
            set
            {
                if (value == _sessionTtl) return;
                StartupDiagnostics.Trace("Settings.sessions.ttl.selection index=" + value + " loaded=" + _ttlLoaded + " saving=" + _ttlSaving);
                if (IsTtlEnabled) ChangeTtl(value);
            }
        }
        private void LoadTtl(int days)
        {
            var index = _ttlDays.IndexOf(days);
            if (index < 0)
            {
                // Preserve an unfamiliar server value without rounding or writing on load.
                _ttlDays.Add(days);
                SessionTtlOptions = new List<string>(SessionTtlOptions) { Locale.Declension("Days", days) };
                index = _ttlDays.Count - 1;
                RaisePropertyChanged(nameof(SessionTtlOptions));
            }
            _sessionTtl = index; _ttlLoaded = true;
            RaisePropertyChanged(nameof(SessionTtl));
            RaisePropertyChanged(nameof(IsTtlEnabled));
        }
        internal async Task<BaseObject> SaveTtlAsync(int index)
        {
            // The UI can issue a transient selection before GetActiveSessions returns.
            // This is a local no-op, not an API failure and must never become a Loading dialog.
            if (!IsTtlEnabled || index < 0 || index >= _ttlDays.Count) return null;
            if (index == _sessionTtl) return new Ok();
            _ttlSaving = true;
            RaisePropertyChanged(nameof(IsTtlEnabled));
            try
            {
                var result = await ProtoService.SendAsync(new SetInactiveSessionTtl(_ttlDays[index]));
                StartupDiagnostics.Trace("Settings.sessions.ttl.save result=" + (result is Error error ? error.Code + ":" + error.Message : result?.GetType().Name ?? "null"));
                if (result is Ok) _sessionTtl = index;
                return result;
            }
            finally
            {
                _ttlSaving = false;
                RaisePropertyChanged(nameof(SessionTtl));
                RaisePropertyChanged(nameof(IsTtlEnabled));
            }
        }
        private async void ChangeTtl(int index)
        {
            // The selected radio can be restored before GetActiveSessions returns.
            // Ignore that transient binding update instead of presenting "Loading..."
            // as if it were an API error.
            if (!IsTtlEnabled) return;
            try { var result = await SaveTtlAsync(index); if (result is Error error) await ShowSessionErrorAsync(error.Message); }
            catch (Exception ex) { await ShowSessionErrorAsync(ex.Message); }
        }
        private Task<ContentDialogResult> ShowSessionErrorAsync(string message)
        {
            // TDLib can report the transient "Loading" sentinel while an account/session
            // request is being initialized. It is not actionable and should not become a
            // modal dialog over the Devices page.
            var loading = Strings.Resources.Loading;
            var normalized = message?.Trim().TrimEnd('.', '…');
            var normalizedLoading = loading?.Trim().TrimEnd('.', '…');
            if (string.Equals(normalized, normalizedLoading, StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalized, "Loading", StringComparison.OrdinalIgnoreCase))
            {
                StartupDiagnostics.Trace("Settings.sessions.error.suppressed=Loading");
                return Task.FromResult(ContentDialogResult.None);
            }
            return MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK);
        }

        //public void Handle(TLUpdateServiceNotification update)
        //{
        //    BeginOnUIThread(async () =>
        //    {
        //        await UpdateSessionsAsync();
        //    });
        //}

        private void UpdateSessions()
        {
            IsLoadingSessions = true;
            SessionsLoadError = null;
            StartupDiagnostics.Trace("Settings.sessions.load.begin");
            ProtoService.Send(new GetActiveSessions(), result =>
            {
                StartupDiagnostics.Trace("Settings.sessions.load.result=" + (result is Error apiError ? apiError.Code + ":" + apiError.Message : result?.GetType().Name ?? "null"));
                BeginOnUIThread(() =>
                {
                    IsLoadingSessions = false;
                    if (result is Sessions sessions)
                    {
                        LoadTtl(sessions.InactiveSessionTtlDays);
                        var results = new List<Session>();
                        var pending = new List<Session>();

                        foreach (var item in sessions.SessionsValue)
                        {
                            if (item.IsCurrent)
                            {
                                Current = item;
                            }
                            else if (item.IsPasswordPending)
                            {
                                pending.Add(item);
                            }
                            else
                            {
                                results.Add(item);
                            }
                        }

                        if (pending.Count > 0)
                        {
                            Items.ReplaceWith(new[]
                            {
                                new KeyedList<SessionsGroup, Session>(new SessionsGroup { Title = Strings.Resources.LoginAttempts }, pending.OrderByDescending(x => x.LastActiveDate)),
                                new KeyedList<SessionsGroup, Session>(new SessionsGroup { Title = Strings.Resources.OtherSessions, Footer = Strings.Resources.LoginAttemptsInfo }, results.OrderByDescending(x => x.LastActiveDate))
                            });
                        }
                        else if (results.Count > 0)
                        {
                            Items.ReplaceWith(new[]
                            {
                                new KeyedList<SessionsGroup, Session>(new SessionsGroup { Title = Strings.Resources.OtherSessions }, results.OrderByDescending(x => x.LastActiveDate))
                            });
                        }
                        else
                        {
                            Items.Clear();
                        }
                    }
                    else if (result is Error error)
                    {
                        Logs.Logger.Error(Logs.Target.API, "getActiveSessions error " + error);
                        // Loading this screen must never open a modal: keep the complete
                        // Devices layout visible and put actionable failure text inline.
                        SessionsLoadError = string.Equals(error.Message?.Trim(), Strings.Resources.Loading?.Trim(), StringComparison.OrdinalIgnoreCase)
                            ? null : error.Message;
                        StartupDiagnostics.Trace(string.Equals(error.Message?.Trim(), Strings.Resources.Loading?.Trim(), StringComparison.OrdinalIgnoreCase)
                            ? "Settings.sessions.load.transient=Loading" : "Settings.sessions.load.error=" + error.Code + ":" + error.Message);
                    }
                    else
                    {
                        SessionsLoadError = Strings.Resources.ErrorOccurred;
                        StartupDiagnostics.Trace("Settings.sessions.load.unexpected=" + (result?.GetType().FullName ?? "null"));
                    }
                });
            });
        }

        public MvxObservableCollection<KeyedList<SessionsGroup, Session>> Items { get; private set; }

        private Session _current;
        public Session Current
        {
            get
            {
                return _current;
            }
            set
            {
                Set(ref _current, value);
            }
        }

        public RelayCommand<Session> TerminateCommand { get; }
        private async void TerminateExecute(Session session)
        {
            if (session == null || _editingSession) return;
            _editingSession = true;
            try
            {
                var popup = new DesktopSessionPopup(session);
                var action = await popup.ShowQueuedAsync();
                if (action != ContentDialogResult.Primary)
                {
                    if (session.CanAcceptCalls != popup.CanAcceptCalls)
                    {
                        var result = await ProtoService.SendAsync(new ToggleSessionCanAcceptCalls(session.Id, popup.CanAcceptCalls));
                        if (result is Error error) { await ShowSessionErrorAsync(error.Message); return; }
                        if (result is Ok) session.CanAcceptCalls = popup.CanAcceptCalls;
                    }
                    if (session.CanAcceptSecretChats != popup.CanAcceptSecretChats)
                    {
                        var result = await ProtoService.SendAsync(new ToggleSessionCanAcceptSecretChats(session.Id, popup.CanAcceptSecretChats));
                        if (result is Error error) { await ShowSessionErrorAsync(error.Message); return; }
                        if (result is Ok) session.CanAcceptSecretChats = popup.CanAcceptSecretChats;
                    }
                    return;
                }
                if (session.IsCurrent) return;
            var terminate = await MessagePopup.ShowAsync(Strings.Resources.TerminateSessionQuestion, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
            if (terminate == ContentDialogResult.Primary)
            {
                var response = await ProtoService.SendAsync(new TerminateSession(session.Id));
                if (response is Ok)
                {
                    foreach (var group in Items)
                    {
                        group.Remove(session);
                    }
                }
                else if (response is Error error)
                {
                    Logs.Logger.Error(Logs.Target.API, "auth.resetAuthotization error " + error);
                    await ShowSessionErrorAsync(error.Message);
                }
            }
            }
            catch (Exception ex) { await ShowSessionErrorAsync(ex.Message); }
            finally { _editingSession = false; }
        }

        public RelayCommand TerminateOthersCommand { get; }
        private async void TerminateOtherExecute()
        {
            if (_editingSession) return;
            _editingSession = true;
            try
            {
                var terminate = await MessagePopup.ShowAsync(Strings.Resources.AreYouSureSessions, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
                if (terminate == ContentDialogResult.Primary)
                {
                    var response = await ProtoService.SendAsync(new TerminateAllOtherSessions());
                    if (response is Ok)
                    {
                        Items.Clear();
                    }
                    else if (response is Error error)
                    {
                        Logs.Logger.Error(Logs.Target.API, "auth.resetAuthotizations error " + error);
                        await ShowSessionErrorAsync(error.Message);
                    }
                }
            }
            catch (Exception ex) { await ShowSessionErrorAsync(ex.Message); }
            finally { _editingSession = false; }
        }
    }

    public class SessionsGroup
    {
        public string Title { get; set; }
        public string Footer { get; set; }
    }
}
