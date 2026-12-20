using System;
using Telegram.Td.Api;
using Amugram.Services;
using Amugram.ViewModels.Settings;
using Windows.UI.Xaml.Data;

namespace Amugram.Converters
{
    public class FileTypeToStringConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            switch (value)
            {
                case FileTypeNotes notes:
                    return Strings.Resources.LocalAudioCache;
                case FileTypeOther other:
                    return Strings.Resources.MessagesDataUsage;
                case FileTypeTotal total:
                    return Strings.Resources.TotalDataUsage;
                case FileTypeAnimation animation:
                    return Strings.Resources.LocalGifCache;
                case FileTypeAudio audio:
                    return Strings.Resources.LocalMusicCache;
                case FileTypeDocument document:
                    return Strings.Resources.FilesDataUsage;
                case FileTypePhoto photo:
                    return Strings.Resources.LocalPhotoCache;
                case FileTypeVideo video:
                    return Strings.Resources.LocalVideoCache;
                case FileTypeVideoNote videoNote:
                    return Strings.Resources.VideoMessagesAutodownload;
                case FileTypeVoiceNote voiceNote:
                    return Strings.Resources.AudioAutodownload;
                case FileTypePhotoStory _:
                case FileTypeVideoStory _:
                    return LocaleService.Current.GetString("Additional.StorageStoryCache");
                case FileTypeProfilePhoto profilePhoto:
                    return "Profile photos";
                case FileTypeSticker sticker:
                    return "Stickers";
                case FileTypeThumbnail thumbnail:
                    return "Thumbnails";
                case FileType _:
                    return Strings.Resources.LocalCache;
                default:
                    return null;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotImplementedException();
        }
    }
}
