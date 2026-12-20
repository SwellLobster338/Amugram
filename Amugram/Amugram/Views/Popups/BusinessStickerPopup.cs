using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Services;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed class BusinessStickerPopup : ProfileMediaGrid
    {
        public bool Accepted { get; private set; }
        public InputFile Sticker { get; private set; }
        private readonly Windows.UI.Xaml.Controls.TextBox _query;
        private int _generation;
        public BusinessStickerPopup(IProtoService service) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText084"), true)
        {
            _query = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText085"), "👋");
            Action(Symbol.Find, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText086"), async () => { ++_generation; Tiles.Clear(); End = false; while (Loading && !IsClosed) await Task.Delay(30); if (!IsClosed) await LoadMoreSafelyAsync(); });
            Action(Symbol.Clear, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText087"), () => { Accepted = true; Sticker = null; Hide(); return Task.CompletedTask; });
        }
        protected override async Task LoadMoreAsync()
        {
            var generation = _generation;
            var stickers = await Request(new GetStickers(new StickerTypeRegular(), _query.Text.Trim(), 40, 0)) as Stickers;
            if (IsClosed || generation != _generation) return;
            foreach (var sticker in stickers?.StickersValue ?? new Sticker[0])
                Tiles.Add(GiftMarketPopup.Tile(sticker, sticker, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText088"), ""));
            End = true;
            if (Tiles.Count == 0) Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText089");
        }
        protected override Task OpenAsync(ProfileMediaTile tile)
        {
            Sticker = new InputFileId(((Sticker)tile.Item).StickerValue.Id); Accepted = true; Hide(); return Task.CompletedTask;
        }
    }
}
