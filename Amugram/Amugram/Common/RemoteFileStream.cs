using System;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Services;
using Windows.Foundation;
using Windows.Storage;
using Windows.Storage.Streams;
using TdFile = Telegram.Td.Api.File;

namespace Amugram.Common
{
    public class RemoteFileStream : IRandomAccessStream
    {
        // Clones share download updates, never their read cursors or handles.
        private sealed class DownloadState
        {
            internal readonly object Gate = new object();
            internal TdFile File;
            internal Exception Error;
            internal TaskCompletionSource<bool> Changed = Signal();
            internal static TaskCompletionSource<bool> Signal() => new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        private readonly IProtoService _service;
        private readonly DownloadState _state;
        private readonly SemaphoreSlim _reads = new SemaphoreSlim(1);
        private readonly CancellationTokenSource _closed = new CancellationTokenSource();
        private IRandomAccessStream _local;
        private ulong _position;
        public RemoteFileStream(IProtoService service, TdFile file, TimeSpan duration)
            : this(service, new DownloadState { File = file }, 0) { }
        private RemoteFileStream(IProtoService service, DownloadState state, ulong position)
        { _service = service; _state = state; _position = position; }
        public int FileId => _state.File.Id;
        public bool CanRead => !_closed.IsCancellationRequested;
        public bool CanWrite => false;
        public ulong Position => _position;
        public ulong Size { get { lock (_state.Gate) return (ulong)Math.Max(_state.File.Size, _state.File.ExpectedSize); } set => throw new NotSupportedException(); }
        public void Seek(ulong position)
        { if (_closed.IsCancellationRequested) throw new ObjectDisposedException(nameof(RemoteFileStream)); _position = position; }
        public IAsyncOperationWithProgress<IBuffer, uint> ReadAsync(IBuffer buffer, uint count, InputStreamOptions options)
        {
            return AsyncInfo.Run<IBuffer, uint>(async (token, progress) =>
            {
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(token, _closed.Token))
                {
                    await _reads.WaitAsync(linked.Token);
                    try
                    {
                        var position = _position;
                        bool requested = false;
                        string path;
                        while (true)
                        {
                            Task changed;
                            lock (_state.Gate)
                            {
                                var file = _state.File;
                                if (_state.Error != null) throw _state.Error;
                                var size = (ulong)(file.Local.IsDownloadingCompleted ? file.Size : Math.Max(file.Size, file.ExpectedSize));
                                if (file.Local.IsDownloadingCompleted && position >= size || count == 0)
                                { buffer.Length = 0; return buffer; }
                                var needed = size > 0 ? Math.Min((ulong)count, size > position ? size - position : (ulong)count) : count;
                                var begin = (ulong)file.Local.DownloadOffset;
                                var end = begin + (ulong)file.Local.DownloadedPrefixSize;
                                if (!string.IsNullOrEmpty(file.Local.Path) && (file.Local.IsDownloadingCompleted
                                    || position >= begin && end >= position + needed))
                                { path = file.Local.Path; break; }
                                changed = _state.Changed.Task;
                            }
                            if (!requested)
                            {
                                requested = true;
                                if (position > int.MaxValue) throw new NotSupportedException("Stream offset exceeds ARM32 download range");
                                // Subscribe before requesting: synchronous UpdateFile must not be lost.
                                _service.Send(new DownloadFile(FileId, 32, (int)position, 0, false), result =>
                                {
                                    if (result is TdFile update) UpdateFile(update);
                                    else if (result is Error error)
                                    { lock (_state.Gate) { _state.Error = new IOException(error.Message); _state.Changed.TrySetResult(true); } }
                                });
                            }
                            await WaitForDownloadAsync(changed, linked.Token);
                        }
                        if (_local == null)
                        {
                            var localFile = await StorageFile.GetFileFromPathAsync(path);
                            _local = await localFile.OpenAsync(FileAccessMode.Read, StorageOpenOptions.AllowReadersAndWriters);
                            if (linked.IsCancellationRequested) { _local.Dispose(); _local = null; }
                        }
                        linked.Token.ThrowIfCancellationRequested();
                        _local.Seek(position);
                        var resultBuffer = await _local.ReadAsync(buffer, count, options).AsTask(linked.Token, progress);
                        _position = position + resultBuffer.Length;
                        return resultBuffer;
                    }
                    finally { _reads.Release(); }
                }
            });
        }
        private static async Task WaitForDownloadAsync(Task changed, CancellationToken token)
        {
            var canceled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (token.Register(() => canceled.TrySetCanceled()))
            using (var timeout = new CancellationTokenSource())
            {
                var timer = Task.Delay(TimeSpan.FromSeconds(30), timeout.Token);
                var done = await Task.WhenAny(changed, canceled.Task, timer);
                timeout.Cancel();
                if (done == timer) throw new IOException("Media download made no progress for 30 seconds");
                await done;
            }
        }
        public void UpdateFile(TdFile file)
        {
            lock (_state.Gate)
            {
                if (file.Id != _state.File.Id) return;
                _state.File.Update(file);
                _state.Error = null;
                var previous = _state.Changed;
                _state.Changed = DownloadState.Signal();
                previous.TrySetResult(true);
            }
        }
        public void Dispose() { _closed.Cancel(); _local?.Dispose(); _local = null; }
        public IRandomAccessStream CloneStream() => new RemoteFileStream(_service, _state, _position);
        public IInputStream GetInputStreamAt(ulong position) => new RemoteFileStream(_service, _state, position);
        public IOutputStream GetOutputStreamAt(ulong position) => throw new NotSupportedException();
        public IAsyncOperationWithProgress<uint, uint> WriteAsync(IBuffer buffer) => throw new NotSupportedException();
        public IAsyncOperation<bool> FlushAsync() => throw new NotSupportedException();
    }
}
