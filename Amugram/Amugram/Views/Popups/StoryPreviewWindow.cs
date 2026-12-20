using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Services;

namespace Amugram.Views.Popups
{
    // Share the existing fullscreen viewer rather than embedding a message preview card.
    public static class StoryPreviewWindow
    {
        public static Task ShowAsync(IProtoService service, long chatId, int storyId, IEnumerable<StoryInfo> sequence = null)
        {
            var page = MainPage.Current;
            if (page == null) throw new System.InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText347"));
            return page.OpenProfileStoryAsync(service, chatId, storyId, sequence);
        }
    }
}