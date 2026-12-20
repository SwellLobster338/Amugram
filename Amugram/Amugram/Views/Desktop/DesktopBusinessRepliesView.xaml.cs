// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// BusinessRepliesPage/ViewModel, Unigram 2738a528; Mobile navigation and diff adapter.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Views.Popups;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopBusinessRepliesView : UserControl
    {
        private readonly IProtoService _service;
        private readonly Func<ModernFeaturePopup, Task> _open;
        private readonly ObservableCollection<QuickReplyShortcut> _items = new ObservableCollection<QuickReplyShortcut>();
        private bool _visible, _busy, _loading, _dragging;
        private int _queued;
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        public DesktopBusinessRepliesView(IProtoService service, Func<ModernFeaturePopup, Task> open)
        {
            InitializeComponent(); _service = service; _open = open; ScrollingHost.ItemsSource = _items;
            TextBlockHelper.SetMarkdown(Info, Label("BusinessRepliesInfo"));
            Loaded += OnLoaded;
            Unloaded += (s, e) => { _visible = false; _service.ModernFeatures.Changed -= OnStoreChanged; Animation.Pause(); };
        }
        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            _visible = true;
            _service.ModernFeatures.Changed -= OnStoreChanged; _service.ModernFeatures.Changed += OnStoreChanged;
            Reconcile();
            if (_loading) return;
            _loading = true;
            try { var result = await _service.SendAsync(new LoadQuickReplyShortcuts()); if (result is Error error) await ShowErrorAsync(error.Message); }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _loading = false; if (_visible) Reconcile(); }
        }
        private async void OnStoreChanged(object sender, EventArgs e)
        {
            if (!_visible || _busy || _dragging || Interlocked.Exchange(ref _queued, 1) != 0) return;
            try { await Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => { if (_visible && !_busy && !_dragging) Reconcile(); }); }
            catch (Exception ex) { MediaTrace.Write("business.replies.refresh", ex.Message); }
            finally { Interlocked.Exchange(ref _queued, 0); }
        }
        internal static QuickReplyShortcut[] OrderShortcuts(IEnumerable<QuickReplyShortcut> items, int[] order)
        {
            var indices = new Dictionary<int, int>();
            for (int i = 0; i < order.Length; i++) if (!indices.ContainsKey(order[i])) indices[order[i]] = i;
            return items.OrderBy(x => indices.TryGetValue(x.Id, out var index) ? index : int.MaxValue).ThenBy(x => x.Id).ToArray();
        }
        private void Reconcile()
        {
            var store = _service.ModernFeatures;
            var order = store.QuickReplyOrder;
            var wanted = OrderShortcuts(store.QuickReplies.Values.Where(x => !store.IsQuickReplyOrderLoaded || order.Contains(x.Id)), order);
            for (int index = 0; index < wanted.Length; index++)
            {
                var item = wanted[index];
                if (index < _items.Count && _items[index].Id == item.Id)
                {
                    if (!ReferenceEquals(_items[index], item)) _items[index] = item;
                    continue;
                }
                int found = -1;
                for (int next = index + 1; next < _items.Count; next++) if (_items[next].Id == item.Id) { found = next; break; }
                if (found >= 0) { _items.Move(found, index); if (!ReferenceEquals(_items[index], item)) _items[index] = item; }
                else _items.Insert(index, item);
            }
            while (_items.Count > wanted.Length) _items.RemoveAt(_items.Count - 1);
        }
        private void OnChoosingItemContainer(ListViewBase sender, ChoosingItemContainerEventArgs args)
        {
            if (args.ItemContainer == null)
            {
                args.ItemContainer = new ListViewItem { Style = sender.ItemContainerStyle, ContentTemplate = sender.ItemTemplate };
                args.ItemContainer.ContextRequested += OnContextRequested;
            }
            args.IsContainerPrepared = true;
        }
        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (!args.InRecycleQueue && args.Item is QuickReplyShortcut shortcut && args.ItemContainer.ContentTemplateRoot is DesktopBusinessRepliesCell cell) cell.UpdateContent(_service, shortcut);
        }
        private void OnContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            if (_busy || !(ScrollingHost.ItemFromContainer(sender) is QuickReplyShortcut shortcut)) return;
            var menu = new MenuFlyout();
            var rename = new MenuFlyoutItem { Text = Strings.Resources.Edit }; rename.Click += async (s, e) => await RenameAsync(shortcut); menu.Items.Add(rename);
            var delete = new MenuFlyoutItem { Text = Strings.Resources.Delete }; delete.Click += async (s, e) => await DeleteAsync(shortcut); menu.Items.Add(delete);
            menu.ShowAt(sender as FrameworkElement); args.Handled = true;
        }
        private async void OnItemClick(object sender, ItemClickEventArgs e)
        {
            if (_busy || !(e.ClickedItem is QuickReplyShortcut shortcut)) return;
            _busy = true;
            try { await _open(new QuickReplyEditorPopup(_service, shortcut)); }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; if (_visible) Reconcile(); }
        }
        private async Task<string> ChooseNameAsync(string title, string message, string initial)
        {
            var input = new TextBox { Text = initial ?? string.Empty, MaxLength = 32, PlaceholderText = Label("BusinessRepliesNamePlaceholder") };
            var panel = new StackPanel(); panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap }); panel.Children.Add(input);
            var popup = new ContentPopup { Title = title, Content = panel, PrimaryButtonText = Strings.Resources.Done, SecondaryButtonText = Strings.Resources.Cancel };
            popup.PrimaryButtonClick += (s, e) => e.Cancel = string.IsNullOrWhiteSpace(input.Text) || _service.ModernFeatures.QuickReplies.Values.Any(x => !string.Equals(x.Name, initial, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Name, input.Text.Trim(), StringComparison.OrdinalIgnoreCase));
            return await MessageDialogExtensions.ShowQueuedAsync(popup) == ContentDialogResult.Primary ? input.Text.Trim() : null;
        }
        private async void Create_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return; _busy = true; Create.IsEnabled = false;
            try
            {
                var name = await ChooseNameAsync(Label("BusinessRepliesNewTitle"), Label("BusinessRepliesNewMessage"), null);
                if (name != null && _visible) await _open(new QuickReplyEditorPopup(_service, null, 0, name));
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; Create.IsEnabled = true; if (_visible) Reconcile(); }
        }
        private async Task RenameAsync(QuickReplyShortcut shortcut)
        {
            if (_busy || !_visible) return; _busy = true;
            try
            {
                var name = await ChooseNameAsync(Label("BusinessRepliesEditTitle"), Label("BusinessRepliesEditMessage"), shortcut.Name);
                if (name == null || !_visible) return;
                var result = await _service.SendAsync(new SetQuickReplyShortcutName(shortcut.Id, name));
                if (result is Error error) await ShowErrorAsync(error.Message);
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; if (_visible) Reconcile(); }
        }
        private async Task DeleteAsync(QuickReplyShortcut shortcut)
        {
            if (_busy || !_visible) return; _busy = true;
            try
            {
                if (await MessagePopup.ShowAsync(Locale.Declension("Desktop.BusinessRepliesDeleteMessage", 1), Locale.Declension("Desktop.BusinessRepliesDeleteTitle", 1), Label("Remove"), Strings.Resources.Cancel) != ContentDialogResult.Primary || !_visible) return;
                var result = await _service.SendAsync(new DeleteQuickReplyShortcut(shortcut.Id));
                if (result is Ok) _items.Remove(shortcut); else if (result is Error error) await ShowErrorAsync(error.Message);
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; }
        }
        private void OnDragItemsStarting(object sender, DragItemsStartingEventArgs e)
        {
            e.Cancel = _busy || e.Items.Count != 1 || _items.Count < 2;
            _dragging = !e.Cancel; ScrollingHost.CanReorderItems = !e.Cancel;
        }
        private async void OnDragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs e)
        {
            _dragging = false; sender.CanReorderItems = false;
            if (e.DropResult != DataPackageOperation.Move || e.Items.Count != 1 || _busy || !_visible) return;
            _busy = true;
            try
            {
                var result = await _service.SendAsync(new ReorderQuickReplyShortcuts(_items.Select(x => x.Id).ToArray()));
                if (result is Error error) { await ShowErrorAsync(error.Message); if (_visible) Reconcile(); }
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); if (_visible) Reconcile(); }
            finally { _busy = false; }
        }
        private Task ShowErrorAsync(string message) => !_visible ? Task.CompletedTask : MessagePopup.ShowAsync(message, Label("BusinessReplies"), Strings.Resources.OK);
    }
}
