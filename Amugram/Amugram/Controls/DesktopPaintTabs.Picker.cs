// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// PaintTabs sticker/emoji/GIF picker, Unigram 2738a528; retained Mobile drawer APIs.
using System;
using System.Linq;
using Amugram.Common;
using Amugram.Services;
using Amugram.ViewModels.Drawers;
using Telegram.Td.Api;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace Amugram.Controls
{
    public sealed partial class DesktopPaintTabs
    {
        private IProtoService _service;
        private bool _pickerInitialized, _pickerVisible, _pickerBusy;
        private int _pickerVersion;
        public event Action<Sticker> StickerRequested;
        public event Action<Animation> AnimationRequested;
        public event Action<string> EmojiRequested;
        public void SetService(IProtoService service)
        {
            _service = service;
            if (_pickerInitialized) return;
            _pickerInitialized = true; Unloaded += (s, e) => DeactivatePicker();
        }
        public void DeactivatePicker()
        {
            _pickerVisible = false; _pickerVersion++; StickerFlyout.Hide();
            StickerPicker?.Deactivate(); EmojiPicker?.Deactivate(); GifPicker?.Deactivate();
        }
        private void StickerTab_Click(object sender, RoutedEventArgs e)
        {
            if (_service == null) return;
            Select(3); SelectionChanged?.Invoke(this, EventArgs.Empty); FlyoutBase.ShowAttachedFlyout(StickerTab);
        }
        private void StickerFlyout_Opened(object sender, object e)
        {
            _pickerVisible = true;
            PickerRoot.Width = Math.Max(240, Math.Min(320, Window.Current.Bounds.Width - 32));
            PickerRoot.Height = Math.Max(160, Math.Min(400, Window.Current.Bounds.Height - 160));
            if (PickerTabs.SelectedIndex < 0) PickerTabs.SelectedIndex = 0; else UpdatePicker();
        }
        private void StickerFlyout_Closed(object sender, object e)
        {
            _pickerVisible = false; _pickerVersion++;
            StickerPicker?.Deactivate(); EmojiPicker?.Deactivate(); GifPicker?.Deactivate();
        }
        private void PickerTabs_SelectionChanged(object sender, SelectionChangedEventArgs e) { if (_pickerVisible) UpdatePicker(); }
        private void UpdatePicker()
        {
            if (_service == null || !_pickerVisible) return;
            var index = PickerTabs.SelectedIndex;
            if (index == 0 && StickerPicker == null)
            {
                FindName(nameof(StickerPicker)); StickerPicker.DataContext = StickerDrawerViewModel.GetForCurrentView(_service.SessionId);
                StickerPicker.ItemClick = sticker => { StickerFlyout.Hide(); StickerRequested?.Invoke(sticker); };
            }
            if (index == 1 && EmojiPicker == null)
            {
                FindName(nameof(EmojiPicker)); EmojiPicker.DataContext = StickerDrawerViewModel.GetForCurrentView(_service.SessionId);
                EmojiPicker.CustomEmojiClick += async (id, emoji) =>
                {
                    if (_pickerBusy) return;
                    int version = _pickerVersion; _pickerBusy = true;
                    try
                    {
                        var result = await _service.SendAsync(new GetCustomEmojiStickers(new[] { id })) as Stickers;
                        var sticker = result?.StickersValue?.FirstOrDefault();
                        if (_pickerVisible && version == _pickerVersion && sticker != null) { StickerFlyout.Hide(); StickerRequested?.Invoke(sticker); }
                    }
                    catch (Exception ex) { if (_pickerVisible && version == _pickerVersion) await MessagePopup.ShowAsync(ex.Message, LocaleService.Current.GetString("Desktop.ErrorOccurred"), Strings.Resources.OK); }
                    finally { _pickerBusy = false; }
                };
            }
            if (index == 2 && GifPicker == null)
            {
                FindName(nameof(GifPicker)); GifPicker.DataContext = AnimationDrawerViewModel.GetForCurrentView(_service.SessionId);
                GifPicker.ItemClick = animation => { StickerFlyout.Hide(); AnimationRequested?.Invoke(animation); };
            }
            if (StickerPicker != null)
            {
                StickerPicker.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
                if (index == 0) { StickerPicker.ViewModel.SyncStickers(null); StickerPicker.Activate(); } else StickerPicker.Deactivate();
            }
            if (EmojiPicker != null)
            {
                EmojiPicker.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
                if (index == 1) EmojiPicker.Activate(); else EmojiPicker.Deactivate();
            }
            if (GifPicker != null)
            {
                GifPicker.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
                if (index == 2) { GifPicker.ViewModel.Update(); GifPicker.Activate(); } else GifPicker.Deactivate();
            }
        }
        private void EmojiPicker_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is EmojiData emoji) { StickerFlyout.Hide(); EmojiRequested?.Invoke(emoji.Value); }
            else if (e.ClickedItem is Sticker sticker) { StickerFlyout.Hide(); StickerRequested?.Invoke(sticker); }
        }
    }
}
