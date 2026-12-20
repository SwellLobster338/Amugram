// Mobile adapter for Unigram's IProfilePhotoService. GPL-3.0.
// Retains the existing ARM32 image/video generation implementation.
using System;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.Views.Popups;
using Telegram.Td.Api;
using Windows.Foundation;
using Windows.Storage.Pickers;
using Windows.UI.Xaml.Controls;
using static Amugram.Services.GenerationService;

namespace Amugram.Services
{
    internal static class DesktopProfilePhotoService
    {
        internal static async Task<StorageMedia> PickAsync()
        {
            var picker = new FileOpenPicker { ViewMode = PickerViewMode.Thumbnail, SuggestedStartLocation = PickerLocationId.PicturesLibrary };
            picker.FileTypeFilter.AddRange(Constants.MediaTypes);
            var media = await picker.PickSingleMediaAsync();
            if (media == null) return null;
            var editor = new EditMediaPopup(media, ImageCropperMask.Ellipse);
            return await editor.ShowAsync() == ContentDialogResult.Primary ? media : null;
        }
        internal static async Task<BaseObject> SetAsync(IProtoService service, StorageMedia media, bool isPublic)
        {
            InputChatPhoto input;
            if (media is StorageVideo)
            {
                var props = await media.File.Properties.GetVideoPropertiesAsync();
                var duration = media.EditState.TrimStopTime - media.EditState.TrimStartTime;
                var crop = new Rect(media.EditState.Rectangle.X * props.Width, media.EditState.Rectangle.Y * props.Height,
                    media.EditState.Rectangle.Width * props.Width, media.EditState.Rectangle.Height * props.Height);
                crop.Width = crop.Height = Math.Min(crop.Width, crop.Height);
                var conversion = new VideoConversion
                {
                    Mute = true, TrimStartTime = media.EditState.TrimStartTime,
                    TrimStopTime = media.EditState.TrimStartTime + TimeSpan.FromSeconds(Math.Min(duration.TotalSeconds, 9.9)),
                    Transcode = true, Transform = true, OutputSize = new Size(640, 640), CropRectangle = crop
                };
                input = new InputChatPhotoAnimation(await media.File.ToGeneratedAsync(ConversionType.Transcode, JsonConvert.SerializeObject(conversion)), 0);
            }
            else input = new InputChatPhotoStatic(await media.File.ToGeneratedAsync(ConversionType.Compress, JsonConvert.SerializeObject(media.EditState)));
            return await service.SendAsync(new SetProfilePhoto(input, isPublic));
        }
    }
}
