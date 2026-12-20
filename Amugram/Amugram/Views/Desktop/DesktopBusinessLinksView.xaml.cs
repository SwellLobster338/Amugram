// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// BusinessChatLinksPage/ViewModel, Unigram 2738a528; Mobile modal adapter.
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopBusinessLinksView : UserControl
    {
        private readonly IProtoService _service;
        private readonly ObservableCollection<BusinessChatLink> _items = new ObservableCollection<BusinessChatLink>();
        private bool _loaded, _loading, _busy, _visible;
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        public DesktopBusinessLinksView(IProtoService service)
        {
            InitializeComponent(); _service = service; ScrollingHost.ItemsSource = _items;
            TextBlockHelper.SetMarkdown(Info, Label("BusinessLinksInfo"));
            Loaded += async (s, e) => { _visible = true; if (!_loaded) await ReloadAsync(); };
            Unloaded += (s, e) => { _visible = false; Animation.Pause(); };
        }
        private async Task ReloadAsync()
        {
            if (_loading) return;
            _loading = true; Create.IsEnabled = false;
            try
            {
                var result = await _service.SendAsync(new GetBusinessChatLinks());
                if (result is BusinessChatLinks links)
                {
                    _items.Clear(); foreach (var link in links.Links) _items.Add(link); _loaded = true;
                }
                else await ShowErrorAsync((result as Error)?.Message ?? Label("ErrorOccurred"));
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _loading = false; UpdateCreate(); }
        }
        private void UpdateCreate()
        {
            var max = (int)(_service.Options.TryGetValue<long>("business_chat_link_count_max", out var count) ? count : 100);
            CreateRoot.Visibility = _items.Count < max ? Visibility.Visible : Visibility.Collapsed;
            Create.IsEnabled = !_busy && !_loading;
        }
        private async void Create_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || _loading) return;
            _busy = true; UpdateCreate();
            try
            {
                var result = await _service.SendAsync(new CreateBusinessChatLink(new InputBusinessChatLink(ModernMessageHelper.Text(string.Empty), string.Empty)));
                if (result is BusinessChatLink link)
                {
                    _items.Add(link);
                    if (_visible) await OpenAsync(link);
                }
                else await ShowErrorAsync((result as Error)?.Message ?? Label("ErrorOccurred"));
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; UpdateCreate(); }
        }
        private async void OnItemClick(object sender, ItemClickEventArgs e)
        {
            if (_busy || !(e.ClickedItem is BusinessChatLink link)) return;
            _busy = true; UpdateCreate();
            try { await OpenAsync(link); }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; UpdateCreate(); }
        }
        private async Task OpenAsync(BusinessChatLink link)
        {
            var editor = new DesktopBusinessChatLinkPopup(_service, link);
            await editor.EditAsync();
            if (editor.Deleted) _items.Remove(link);
            else if (editor.Updated != null)
            {
                var index = _items.IndexOf(link);
                if (index >= 0) _items[index] = editor.Updated;
            }
        }
        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs e)
        {
            if (e.InRecycleQueue || !(e.Item is BusinessChatLink link) || !(e.ItemContainer.ContentTemplateRoot is Grid root)) return;
            ((TextBlock)root.FindName("FromLabel")).Text = string.IsNullOrEmpty(link.Title) ? link.Link : link.Title;
            ((TextBlock)root.FindName("BriefLabel")).Text = link.Text?.Text ?? string.Empty;
            ((TextBlock)root.FindName("ViewCountLabel")).Text = link.ViewCount.ToString();
        }
        private Task ShowErrorAsync(string message) => !_visible ? Task.CompletedTask : MessagePopup.ShowAsync(message, Label("BusinessLinks"), Strings.Resources.OK);
    }
}
