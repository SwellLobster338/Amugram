using Newtonsoft.Json;
using System;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Entities;
using Unigram.Native;
using Amugram.ViewModels;
using Amugram.ViewModels.Delegates;
using Windows.Graphics.Imaging;
using Windows.Media.Effects;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Foundation;
using Windows.Storage;
using Windows.Storage.FileProperties;
using static Amugram.Services.GenerationService;

namespace Amugram.Services.Factories
{
    public interface IMessageFactory
    {
        MessageViewModel Create(IMessageDelegate delegato, Message message);

        Task<InputMessageFactory> CreatePhotoAsync(StorageFile file, bool asFile, int ttl = 0, BitmapEditState editState = null);
        Task<InputMessageFactory> CreateVideoAsync(StorageFile file, bool animated, bool asFile, int ttl = 0, MediaEncodingProfile profile = null, VideoTransformEffectDefinition transform = null);
        Task<InputMessageFactory> CreateVideoNoteAsync(StorageFile file, MediaEncodingProfile profile = null, VideoTransformEffectDefinition transform = null);
        Task<InputMessageFactory> CreateDocumentAsync(StorageFile file, bool asFile);
    }

    public class MessageFactory : IMessageFactory
    {
        private readonly IProtoService _protoService;
        private readonly IPlaybackService _playbackService;
        private readonly IEventAggregator _aggregator;

        public MessageFactory(IProtoService protoService, IPlaybackService playbackService, IEventAggregator aggregator)
        {
            _protoService = protoService;
            _playbackService = playbackService;
            _aggregator = aggregator;
        }

        public MessageViewModel Create(IMessageDelegate delegato, Message message)
        {
            if (message == null)
            {
                return null;
            }

            return new MessageViewModel(_protoService, _playbackService, delegato, message);
        }



        public async Task<InputMessageFactory> CreatePhotoAsync(StorageFile file, bool asFile, int ttl = 0, BitmapEditState editState = null)
        {
            // Original files do not require a supported image decoder or scaling.
            if (asFile) return await CreatePhotoDocumentAsync(file, editState);
            try
            {
                using (var stream = await file.OpenReadAsync())
                {
                    var decoder = await BitmapDecoder.CreateAsync(stream);
                    if (decoder.FrameCount > 1)
                    {
                        asFile = true;
                    }
                }
            }
            catch
            {
                asFile = true;
            }

            if (asFile) return await CreatePhotoDocumentAsync(file, editState);
            var size = await ImageHelper.GetScaleAsync(file, editState: editState);

            var generated = await file.ToGeneratedAsync(ConversionType.Compress, editState != null ? JsonConvert.SerializeObject(editState) : null);
            var thumbnail = default(InputThumbnail);



            return new InputMessageFactory
            {
                InputFile = generated,
                Type = new FileTypePhoto(),
                Delegate = (inputFile, caption) => new InputMessagePhoto(new InputPhoto(inputFile, thumbnail, null, new int[0], size.Width, size.Height), caption, false, ttl > 0 ? new MessageSelfDestructTypeTimer(ttl) : null, false)
            };
        }

        private async Task<InputMessageFactory> CreatePhotoDocumentAsync(StorageFile file, BitmapEditState editState)
        {
            if (editState == null) return await CreateDocumentAsync(file, true);

            // Apply the image edits before uploading as a document.
            var edited = await file.ToGeneratedAsync(ConversionType.Compress, JsonConvert.SerializeObject(editState));
            return new InputMessageFactory
            {
                InputFile = edited,
                Type = new FileTypeDocument(),
                Delegate = (inputFile, caption) => new InputMessageDocument(new InputDocument(inputFile, null, true), caption)
            };
        }
        public async Task<InputMessageFactory> CreateVideoAsync(StorageFile file, bool animated, bool asFile, int ttl = 0, MediaEncodingProfile profile = null, VideoTransformEffectDefinition transform = null)
        {
            if (asFile && ttl == 0 && !animated && profile == null && transform == null)
                return await CreateDocumentAsync(file, true);
            //var basicProps = await file.GetBasicPropertiesAsync();
            var videoProps = await file.Properties.GetVideoPropertiesAsync();

            //var thumbnail = await ImageHelper.GetVideoThumbnailAsync(file, videoProps, transform);

            var duration = (int)videoProps.Duration.TotalSeconds;
            var videoWidth = videoProps.GetWidth();
            var videoHeight = videoProps.GetHeight();

            //if (profile != null)
            //{
            //    videoWidth = videoProps.Orientation == VideoOrientation.Rotate180 || videoProps.Orientation == VideoOrientation.Normal ? (int)profile.Video.Width : (int)profile.Video.Height;
            //    videoHeight = videoProps.Orientation == VideoOrientation.Rotate180 || videoProps.Orientation == VideoOrientation.Normal ? (int)profile.Video.Height : (int)profile.Video.Width;
            //}

            var conversion = new VideoConversion();
            if (profile != null)
            {
                videoWidth = videoProps.Orientation == VideoOrientation.Rotate180 || videoProps.Orientation == VideoOrientation.Normal ? profile.Video.Width : profile.Video.Height;
                videoHeight = videoProps.Orientation == VideoOrientation.Rotate180 || videoProps.Orientation == VideoOrientation.Normal ? profile.Video.Height : profile.Video.Width;
                conversion.Transcode = true;
                conversion.Mute = animated;
                conversion.Width = videoWidth;
                conversion.Height = videoHeight;
                conversion.Bitrate = profile.Video.Bitrate;


            }

            if (transform != null)
            {
                conversion.Transcode = true;
                conversion.Transform = true;
                conversion.Rotation = transform.Rotation;
                conversion.OutputSize = transform.OutputSize;
                conversion.Mirror = transform.Mirror;
                conversion.CropRectangle = transform.CropRectangle;
            }
            if (animated)
            {
                conversion.Transcode = true;
                conversion.Mute = true;
            }
            var generated = await file.ToGeneratedAsync(ConversionType.Transcode, JsonConvert.SerializeObject(conversion));
            var thumbnail = await file.ToThumbnailAsync(conversion, ConversionType.TranscodeThumbnail, JsonConvert.SerializeObject(conversion));

            if (asFile && ttl == 0)
            {
                return new InputMessageFactory
                {
                    InputFile = generated,
                    Type = new FileTypeDocument(),
                    Delegate = (inputFile, caption) => new InputMessageDocument(new InputDocument(inputFile, thumbnail, asFile), caption)
                };
            }
            else if (animated && ttl == 0)
            {
                return new InputMessageFactory
                {
                    InputFile = generated,
                    Type = new FileTypeAnimation(),
                    Delegate = (inputFile, caption) => new InputMessageAnimation(new InputAnimation(inputFile, thumbnail, new int[0], duration, (int)videoWidth, (int)videoHeight), caption, false, false)
                };
            }

            return new InputMessageFactory
            {
                InputFile = generated,
                Type = new FileTypeVideo(),
                Delegate = (inputFile, caption) => new InputMessageVideo(new InputVideo(inputFile, thumbnail, null, 0, new int[0], duration, (int)videoWidth, (int)videoHeight, true), caption, false, ttl > 0 ? new MessageSelfDestructTypeTimer(ttl) : null, false)
            };
        }

        public async Task<InputMessageFactory> CreateVideoNoteAsync(StorageFile file, MediaEncodingProfile profile = null, VideoTransformEffectDefinition transform = null)
        {
            var videoProps = await file.Properties.GetVideoPropertiesAsync();
            var duration = (int)videoProps.Duration.TotalSeconds;
            var length = (int)Math.Min(videoProps.Width, videoProps.Height);
            var sourceIsSquare = videoProps.Width == videoProps.Height && length > 0 && length <= 640;
            var identity = sourceIsSquare && videoProps.Orientation == VideoOrientation.Normal &&
                (transform == null || (transform.Rotation == MediaRotation.None &&
                transform.Mirror == MediaMirroringOptions.None &&
                transform.CropRectangle.X == 0 && transform.CropRectangle.Y == 0 &&
                transform.CropRectangle.Width == length && transform.CropRectangle.Height == length &&
                transform.OutputSize.Width == length && transform.OutputSize.Height == length));

            var preparedFile = file;
            if (!identity)
            {
                if (profile?.Video == null || transform == null || transform.OutputSize.Width <= 0 ||
                    transform.OutputSize.Width != transform.OutputSize.Height || transform.OutputSize.Width > 640)
                    throw new InvalidOperationException("Invalid video note output size.");

                preparedFile = await ApplicationData.Current.TemporaryFolder.CreateFileAsync(
                    "video_note_export_" + Guid.NewGuid().ToString("N") + ".mp4", CreationCollisionOption.GenerateUniqueName);
                var exportTimedOut = false;
                try
                {
                    using (var cancellation = new CancellationTokenSource())
                    {
                        var transcoder = new MediaTranscoder();
                        transcoder.AddVideoEffect(transform.ActivatableClassId, true, transform.Properties);
                        var work = ExportVideoNoteAsync(transcoder, file, preparedFile, profile, cancellation.Token);
                        if (await Task.WhenAny(work, Task.Delay(TimeSpan.FromSeconds(45))) != work)
                        {
                            exportTimedOut = true;
                            cancellation.Cancel();
                            // Observe completion even if the device driver
                            // takes longer to release the export.
                            _ = work.ContinueWith(t => { var ignored = t.Exception; },
                                TaskContinuationOptions.OnlyOnFaulted);
                            throw new TimeoutException("Video note export timed out.");
                        }
                        await work;
                    }
                }
                catch
                {
                    // A timed-out driver can still hold the destination open.
                    if (!exportTimedOut)
                        try { await preparedFile.DeleteAsync(); } catch { }
                    throw;
                }
                length = (int)transform.OutputSize.Width;
            }

            // TDLib reads this app-private file asynchronously. Keep it
            // until the upload has completed.
            var input = new InputFileLocal(preparedFile.Path);
            return new InputMessageFactory
            {
                InputFile = input,
                Type = new FileTypeVideoNote(),
                Delegate = (inputFile, caption) => new InputMessageVideoNote(new InputVideoNote(inputFile, null, duration, length), null)
            };
        }

        private static async Task ExportVideoNoteAsync(MediaTranscoder transcoder, StorageFile source,
            StorageFile destination, MediaEncodingProfile profile, CancellationToken cancellation)
        {
            var stage = "source-profile";
            try
            {
                // Preserve the camera's audio format and frame rate.
                var exportProfile = await MediaEncodingProfile.CreateFromFileAsync(source).AsTask(cancellation);
                exportProfile.Video.Width = profile.Video.Width;
                exportProfile.Video.Height = profile.Video.Height;
                exportProfile.Video.Bitrate = profile.Video.Bitrate;
                stage = "prepare";
                var prepared = await transcoder.PrepareFileTranscodeAsync(source, destination, exportProfile).AsTask(cancellation);
                if (!prepared.CanTranscode)
                    throw new InvalidOperationException("Video note export failed: " + prepared.FailureReason);
                stage = "transcode";
                await prepared.TranscodeAsync().AsTask(cancellation);
                stage = "verify";
                var output = await destination.Properties.GetVideoPropertiesAsync().AsTask(cancellation);
                if (output.Width != exportProfile.Video.Width || output.Height != exportProfile.Video.Height)
                    throw new InvalidOperationException("Video note export produced unexpected dimensions.");
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                var detail = "Video note export (" + stage + ", 0x" + ex.HResult.ToString("X8") + "): " + ex.Message;
                StartupDiagnostics.Trace(detail);
                throw new InvalidOperationException(detail, ex);
            }
        }

        public async Task<InputMessageFactory> CreateDocumentAsync(StorageFile file, bool asFile)
        {
            var generated = await file.ToGeneratedAsync();
            // Optional thumbnail generation must not gate original-file uploads.
            var thumbnail = asFile ? null : new InputThumbnail(await file.ToGeneratedAsync(ConversionType.DocumentThumbnail), 0, 0);

            if (!asFile && file.FileType.Equals(".webp", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var buffer = await FileIO.ReadBufferAsync(file);
                    var webp = WebPImage.DecodeFromBuffer(buffer);

                    var width = webp.PixelWidth;
                    var height = webp.PixelHeight;

                    return new InputMessageFactory
                    {
                        InputFile = generated,
                        Type = new FileTypeSticker(),
                        Delegate = (inputFile, caption) => new InputMessageSticker(new InputSticker(inputFile, null, width, height), string.Empty)
                    };
                }
                catch
                {
                    // Not really a sticker, go on sending as a file
                }
            }
            else if (!asFile && file.FileType.Equals(".tgs", StringComparison.OrdinalIgnoreCase))
            {
                // TODO
            }
            else if (!asFile && file.ContentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
            {
                var props = await file.Properties.GetMusicPropertiesAsync();
                var duration = (int)props.Duration.TotalSeconds;

                var title = props.Title;
                var performer = string.IsNullOrEmpty(props.AlbumArtist) ? props.Artist : props.AlbumArtist;

                return new InputMessageFactory
                {
                    InputFile = generated,
                    Type = new FileTypeAudio(),
                    Delegate = (inputFile, caption) => new InputMessageAudio(new InputAudio(inputFile, thumbnail, duration, title, performer), caption)
                };
            }

            return new InputMessageFactory
            {
                InputFile = generated,
                Type = new FileTypeDocument(),
                Delegate = (inputFile, caption) => new InputMessageDocument(new InputDocument(inputFile, thumbnail, true), caption)
            };
        }
    }

    public class InputMessageFactory
    {
        public InputFile InputFile { get; set; }
        public FileType Type { get; set; }
        public Func<InputFile, FormattedText, InputMessageContent> Delegate { get; set; }
    }
}
