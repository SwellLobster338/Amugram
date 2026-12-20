// Copyright (c) Fela Ameghino 2015-2026.
// BusinessPage presentation port from Unigram 2738a528; GPL-3.0.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopBusinessView : UserControl
    {
        private readonly IProtoService _service;
        private readonly Func<string, Task> _open;
        private bool _loading, _loaded, _active, _opening;
        private sealed class Feature
        {
            internal string Type, Title, Subtitle, Icon;
        }
        private static readonly uint[] Gradient = { 0xef6922, 0xe95a2c, 0xe74e33, 0xe54937,
            0xe3433c, 0xdb374b, 0xcb3e6d, 0xbc4395, 0xab4ac4, 0xa34cd7, 0x9b4fed,
            0x8958ff, 0x676bff, 0x6172ff, 0x5b79ff, 0x4492ff, 0x429bd5, 0x41a6a5, 0x3eb26d, 0x3dbd4a };

        public DesktopBusinessView(IProtoService service, Func<string, Task> open)
        {
            InitializeComponent();
            _service = service; _open = open;
            HeaderTitle.Text = Label("TelegramBusiness");
            Loaded += async (sender, args) => { _active = true; await LoadAsync(); };
            Unloaded += (sender, args) => _active = false;
        }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);

        private async Task LoadAsync()
        {
            if (_loading || _loaded) return;
            _loading = true;
            try
            {
                TextBlockHelper.SetMarkdown(Headline, Label(_service.GetUser(_service.Options.MyId)?.IsPremium == true
                    ? "TelegramBusinessSubscribedSubtitleTemp" : "TelegramBusinessSubtitleTemp"));
                var result = await _service.SendAsync(new GetBusinessFeatures(null));
                if (!_active) return;
                if (result is Error error) throw new InvalidOperationException(error.Message);
                if (!(result is BusinessFeatures features)) return;
                var rows = new List<Feature>();
                foreach (var feature in features.Features)
                {
                    var row = Describe(feature.GetType().Name);
                    if (row != null) rows.Add(row);
                }
                ScrollingHost.ItemsSource = rows;
                _loaded = true;
            }
            catch (Exception error) { if (_active) await MessagePopup.ShowAsync(error.Message, HeaderTitle.Text, Strings.Resources.OK); }
            finally { _loading = false; }
        }
        private static Feature Describe(string type)
        {
            string title, subtitle, icon;
            switch (type)
            {
                case "BusinessFeatureStartPage": title = "PremiumBusinessIntro"; subtitle = "PremiumBusinessIntroDescription"; icon = "\uEA82"; break;
                case "BusinessFeatureLocation": title = "PremiumBusinessLocation"; subtitle = "PremiumBusinessLocationDescription"; icon = "\uEA7A"; break;
                case "BusinessFeatureOpeningHours": title = "PremiumBusinessOpeningHours"; subtitle = "PremiumBusinessOpeningHoursDescription"; icon = "\uEA33"; break;
                case "BusinessFeatureGreetingMessage": title = "PremiumBusinessGreetingMessages"; subtitle = "PremiumBusinessGreetingMessagesDescription"; icon = "\uEA7B"; break;
                case "BusinessFeatureAwayMessage": title = "PremiumBusinessAwayMessages"; subtitle = "PremiumBusinessAwayMessagesDescription"; icon = "\uEA7D"; break;
                case "BusinessFeatureQuickReplies": title = "PremiumBusinessQuickReplies"; subtitle = "PremiumBusinessQuickRepliesDescription"; icon = "\uEA7C"; break;
                case "BusinessFeatureAccountLinks": title = "PremiumBusinessChatLinks"; subtitle = "PremiumBusinessChatLinksDescription"; icon = "\uEA83"; break;
                case "BusinessFeatureBots": title = "PremiumBusinessChatbots2"; subtitle = "PremiumBusinessChatbotsDescription"; icon = "\uEA77"; break;
                default: return null; // Same excluded promotion-only entries as BusinessViewModel.
            }
            return new Feature { Type = type, Title = Label(title), Subtitle = Label(subtitle), Icon = icon };
        }
        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue || !(args.Item is Feature feature) || !(args.ItemContainer.ContentTemplateRoot is Grid content)) return;
            ((TextBlock)content.FindName("Title")).Text = feature.Title;
            ((TextBlock)content.FindName("Subtitle")).Text = feature.Subtitle;
            ((TextBlock)content.FindName("Icon")).Text = feature.Icon;
            ((Border)content.FindName("IconPanel")).Background = new SolidColorBrush(CalculateColor((float)args.ItemIndex / Math.Max(1, sender.Items.Count - 1)));
        }
        private async void OnItemClick(object sender, ItemClickEventArgs args)
        {
            if (_opening || !(args.ClickedItem is Feature feature)) return;
            _opening = true;
            try { await _open(feature.Type); }
            catch (Exception error) { if (_active) await MessagePopup.ShowAsync(error.Message, HeaderTitle.Text, Strings.Resources.OK); }
            finally { _opening = false; }
        }
        private static Color CalculateColor(float offset)
        {
            offset = Math.Max(0, Math.Min(offset, 1));
            var position = offset * (Gradient.Length - 1);
            var index = Math.Min((int)position, Gradient.Length - 1);
            if (index == Gradient.Length - 1) return Color.FromArgb(255, (byte)(Gradient[index] >> 16), (byte)(Gradient[index] >> 8), (byte)Gradient[index]);
            var fraction = position - index;
            return Color.FromArgb(255, Mix(Gradient[index], Gradient[index + 1], 16, fraction),
                Mix(Gradient[index], Gradient[index + 1], 8, fraction), Mix(Gradient[index], Gradient[index + 1], 0, fraction));
        }
        private static byte Mix(uint first, uint second, int shift, double fraction)
            => (byte)Math.Sqrt(Math.Pow((first >> shift) & 255, 2) * (1 - fraction) + Math.Pow((second >> shift) & 255, 2) * fraction);
    }
}
