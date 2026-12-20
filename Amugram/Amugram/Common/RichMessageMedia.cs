using System.Collections.Generic;
using Telegram.Td.Api;

namespace Amugram.Common
{
    public static class RichMessageMedia
    {
        // Use the same file registry and update handlers as ordinary messages.
        // PageBlock media shares the underlying TDLib objects with these views.
        public static IEnumerable<MessageContent> Contents(IEnumerable<PageBlock> blocks)
        {
            foreach (var block in blocks ?? new PageBlock[0])
            {
                if (block is PageBlockPhoto photo && photo.Photo != null) yield return new MessagePhoto { Photo = photo.Photo, HasSpoiler = photo.HasSpoiler };
                else if (block is PageBlockVideo video && video.Video != null) yield return new MessageVideo { Video = video.Video, HasSpoiler = video.HasSpoiler };
                else if (block is PageBlockAnimation animation && animation.Animation != null) yield return new MessageAnimation { Animation = animation.Animation, HasSpoiler = animation.HasSpoiler };
                else if (block is PageBlockAudio audio && audio.Audio != null) yield return new MessageAudio { Audio = audio.Audio };
                else if (block is PageBlockDocument document && document.Document != null) yield return new MessageDocument { Document = document.Document };
                else if (block is PageBlockVoiceNote voice && voice.VoiceNote != null) yield return new MessageVoiceNote { VoiceNote = voice.VoiceNote };
                else if (block is PageBlockList list)
                {
                    foreach (var item in list.Items)
                        foreach (var content in Contents(item.Blocks)) yield return content;
                }
                else
                {
                    IEnumerable<PageBlock> children = block is PageBlockCover cover ? new[] { cover.Cover }
                        : block is PageBlockBlockQuote quote ? quote.Blocks
                        : block is PageBlockDetails details ? details.Blocks
                        : block is PageBlockCollage collage ? collage.Blocks
                        : block is PageBlockSlideshow slideshow ? slideshow.Blocks
                        : block is PageBlockEmbeddedPost post ? post.Blocks : null;
                    if (children != null)
                        foreach (var content in Contents(children)) yield return content;
                }
            }
        }
    }
}
