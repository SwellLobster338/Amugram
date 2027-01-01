using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Amugram.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls
{
    public class ProfilePicture : HyperlinkButton
    {
        public ProfilePicture()
        {
            DefaultStyleKey = typeof(ProfilePicture);
            Loaded += (s, e) => { _visible = true; if (_chat != null) BindChat(_proto, _chat, _side); };
            Unloaded += (s, e) => { _visible = false; Unsubscribe(); Interlocked.Increment(ref _version); };
        }

        private IProtoService _proto;
        private Chat _chat;
        private IEventAggregator _updates;
        private AvatarSubscription _subscription;
        private int _fileId, _side, _version;
        private bool _visible, _settingSource, _showAccountPhoto;
        private CancellationTokenSource _retry;
        private bool _fileReady;
        internal event System.Action<IProtoService, File> AvatarFileReady;

        private void Unsubscribe()
        {
            _retry?.Cancel(); _retry = null;
            if (_subscription != null) _updates?.Unsubscribe(_subscription);
            _updates = null;
            _subscription = null;
        }

        public void SetChat(IProtoService proto, Chat chat, int side)
        {
            SetChatCore(proto, chat, side, false);
        }

        internal void SetStoryChat(IProtoService proto, Chat chat, int side)
        {
            SetChatCore(proto, chat, side, true);
        }

        private void SetChatCore(IProtoService proto, Chat chat, int side, bool showAccountPhoto)
        {
            if (_showAccountPhoto == showAccountPhoto && ReferenceEquals(_proto, proto) && _chat?.Id == chat?.Id && side == _side && _subscription != null
                && chat?.Photo?.Small?.Id == _fileId)
            {
                _chat = chat;
                return;
            }
            Unsubscribe();
            Interlocked.Increment(ref _version);
            _proto = proto; _chat = chat; _side = side; _fileId = 0;
            _showAccountPhoto = showAccountPhoto;
            _fileReady = false;
            if (chat == null || proto == null) { SetBoundSource(null); return; }
            BindChat(proto, chat, side);
        }

        private void SetBoundSource(ImageSource source)
        {
            _settingSource = true;
            try { Source = source; }
            finally { _settingSource = false; }
        }

        private void BindChat(IProtoService proto, Chat chat, int side)
        {
            Unsubscribe();
            var saved = proto.IsSavedMessages(chat);
            if ((saved && !_showAccountPhoto) || proto.IsRepliesChat(chat))
            {
                _fileId = 0;
                SetBoundSource(PlaceholderHelper.GetChat(proto, chat, side));
                return;
            }
            var account = saved ? proto.GetUser(proto.Options.MyId) : null;
            var file = account?.ProfilePhoto?.Small ?? chat.Photo?.Small;
            if (file == null && proto.TryGetUser(chat, out User user)) file = user.ProfilePhoto?.Small;
            if (proto is ProtoService owner) file = owner.GetAvatarFile(file);
            _fileId = file?.Id ?? 0;
            // Set the placeholder before subscribing/requesting: a synchronous
            // cached DownloadFile reply must not get overwritten by initials.
            if (file == null || !file.Local.IsDownloadingCompleted || string.IsNullOrEmpty(file.Local.Path))
                SetBoundSource(account != null ? PlaceholderHelper.GetUser(account, side) : PlaceholderHelper.GetChat(chat, side));
            if (file == null) return;
            if (_visible)
            {
                _updates = TLContainer.Current.Resolve<IEventAggregator>(proto.SessionId);
                _subscription = new AvatarSubscription(this, _version);
                _updates.Subscribe(_subscription);
            }
            if (file.Local.IsDownloadingCompleted && !string.IsNullOrEmpty(file.Local.Path))
            {
                _fileReady = true;
                SetBoundSource(PlaceholderHelper.GetAvatarFile(file, side));
            }
            else if (_visible)
            {
                _fileReady = false;
                if (file.Local.CanBeDownloaded) proto.DownloadFile(file.Id, 32);
                _retry = new CancellationTokenSource();
                _ = RetryAvatarAsync(proto, file, _version, _retry.Token);
            }
        }

        private async Task RetryAvatarAsync(IProtoService proto, File original, int version, CancellationToken cancel)
        {
            try
            {
                // Retry only attached unresolved rows; no perpetual polling and
                // no retry on every TDLib update/scroll event.
                foreach (var delay in new[] { 1200, 4800, 6000 })
                {
                    await Task.Delay(delay, cancel);
                    if (!_visible || _fileReady || version != _version || original.Id != _fileId) return;
                    var file = proto is ProtoService owner ? owner.GetAvatarFile(original) : original;
                    if (file.Local.IsDownloadingCompleted && !string.IsNullOrEmpty(file.Local.Path))
                    {
                        ReceiveFile(file, version); return;
                    }
                    if (file.Local.CanBeDownloaded) proto.DownloadFile(file.Id, 32);
                }
            }
            catch (TaskCanceledException) { }
            catch (System.Exception ex) { StartupDiagnostics.Failure(ex, "Avatar retry"); }
        }

        private sealed class AvatarSubscription : IHandle<UpdateFile>
        {
            private readonly ProfilePicture _owner;
            private readonly int _version;
            internal AvatarSubscription(ProfilePicture owner, int version) { _owner = owner; _version = version; }
            public void Handle(UpdateFile update) => _owner.ReceiveFile(update.File, _version);
        }

        internal void RefreshFile(IProtoService proto, File file)
        {
            if (ReferenceEquals(_proto, proto) && file != null)
                ReceiveFile(file, _version);
        }

        private void ReceiveFile(File file, int version)
        {
            if (file.Id != Volatile.Read(ref _fileId) || !file.Local.IsDownloadingCompleted) return;
            this.BeginOnUIThread(() =>
            {
                if (!_visible || version != _version || file.Id != _fileId || string.IsNullOrEmpty(file.Local.Path)) return;
                _fileReady = true;
                _retry?.Cancel();
                SetBoundSource(PlaceholderHelper.GetAvatarFile(file, _side));
                AvatarFileReady?.Invoke(_proto, file);
                MediaTrace.Write("avatar.ready", "file=" + file.Id + " side=" + _side);
            });
        }

        #region Source

        public ImageSource Source
        {
            get { return (ImageSource)GetValue(SourceProperty); }
            set
            {
                if (!_settingSource)
                {
                    Unsubscribe(); Interlocked.Increment(ref _version);
                    _chat = null; _proto = null; _fileId = 0;
                }
                SetValue(SourceProperty, value);
            }
        }

        public static readonly DependencyProperty SourceProperty =
            DependencyProperty.Register("Source", typeof(ImageSource), typeof(ProfilePicture), new PropertyMetadata(null));

        #endregion
    }
}
