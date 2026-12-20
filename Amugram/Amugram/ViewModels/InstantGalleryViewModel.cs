using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Services;
using Amugram.ViewModels.Gallery;

namespace Amugram.ViewModels
{
    public class InstantGalleryViewModel : GalleryViewModelBase
    {
        public InstantGalleryViewModel(IProtoService protoService, IEventAggregator aggregator)
            : base(protoService, aggregator)
        {
            Items = new MvxObservableCollection<GalleryContent>();
            Items.CollectionChanged += OnCollectionChanged;
        }

        public static async Task<InstantGalleryViewModel> CreateAsync(IProtoService protoService, IEventAggregator aggregator, MessageViewModel message, LinkPreview LinkPreview)
        {
            var items = new List<GalleryContent>();

            var response = await protoService.SendAsync(new GetWebPageInstantView(LinkPreview.Url, false));
            if (response is WebPageInstantView instantView && instantView.IsFull)
            {
                foreach (var block in instantView.Blocks)
                {
                    if (block is PageBlockSlideshow slideshow)
                    {
                        foreach (var item in slideshow.Blocks)
                        {
                            items.Add(CountBlock(protoService, instantView, item));
                        }
                    }
                    else if (block is PageBlockCollage collage)
                    {
                        foreach (var item in collage.Blocks)
                        {
                            items.Add(CountBlock(protoService, instantView, item));
                        }
                    }
                }
            }

            var result = new InstantGalleryViewModel(protoService, aggregator);
            result.Items.ReplaceWith(items);
            result.FirstItem = items.FirstOrDefault();
            result.SelectedItem = items.FirstOrDefault();
            result.TotalItems = items.Count;

            return result;
        }

        private static GalleryContent CountBlock(IProtoService protoService, WebPageInstantView LinkPreview, PageBlock pageBlock)
        {
            if (pageBlock is PageBlockPhoto photoBlock)
            {
                return new GalleryPhoto(protoService, photoBlock.Photo, photoBlock.Caption.ToPlainText());
            }
            else if (pageBlock is PageBlockVideo videoBlock)
            {
                return new GalleryVideo(protoService, videoBlock.Video, videoBlock.Caption.ToPlainText());
            }
            else if (pageBlock is PageBlockAnimation animationBlock)
            {
                return new GalleryAnimation(protoService, animationBlock.Animation, animationBlock.Caption.ToPlainText());
            }

            return null;
        }

        public override MvxObservableCollection<GalleryContent> Group => null; //TODO: This has a weird history

        //private GalleryItem GetBlock(TLMessage message, TLWebPage LinkPreview, object pageBlock)
        //{
        //    if (pageBlock is TLPageBlockPhoto photoBlock)
        //    {
        //        var photo = TLWebPage.GetPhotoWithId(LinkPreview, photoBlock.PhotoId) as TLPhoto;
        //        if (photo == null)
        //        {
        //            return null;
        //        }

        //        return new GalleryPhotoItem(photo, message.From);
        //    }
        //    else if (pageBlock is TLPageBlockVideo videoBlock)
        //    {
        //        var document = TLWebPage.GetDocumentWithId(LinkPreview, videoBlock.VideoId) as TLDocument;
        //        if (document == null)
        //        {
        //            return null;
        //        }

        //        return new GalleryDocumentItem(document, message.From);
        //    }

        //    return null;
        //}

        //private List<GalleryItem> GetWebPagePhotos(TLMessage message, TLWebPage LinkPreview)
        //{
        //    var result = new List<GalleryItem>();
        //    var blocks = LinkPreview.CachedPage?.Blocks ?? new TLVector<TLPageBlockBase>();

        //    foreach (var block in blocks)
        //    {
        //        if (block is TLPageBlockSlideshow slideshow)
        //        {
        //            foreach (var item in slideshow.Items)
        //            {
        //                result.Add(GetBlock(message, LinkPreview, item));
        //            }
        //        }
        //        else if (block is TLPageBlockCollage collage)
        //        {
        //            foreach (var item in collage.Items)
        //            {
        //                result.Add(GetBlock(message, LinkPreview, item));
        //            }
        //        }
        //    }

        //    return result;
        //}

        private void OnCollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            TotalItems = Items.Count;
        }
    }
}
