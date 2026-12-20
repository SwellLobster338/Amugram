//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System.Collections.Generic;
using System.Linq;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Desktop
{
    

    public sealed class TtlOption
    {
        public int Value { get; }
        public string Text { get; }
        public TtlOption(int value, string text) { Value = value; Text = text; }
    }
    public sealed partial class DesktopChatTtlPopup : ContentPopup
    {
        private readonly List<TtlOption> _items;

        public DesktopChatTtlPopup()
        {
            InitializeComponent();
            Unloaded += (sender, args) =>
            {
                var scroll = ItemsHost.GetScrollViewer();
                if (scroll != null) scroll.ViewChanged -= ItemsHost_ViewChanged;
            };

            Title = LocaleService.Current.GetString("Desktop.AutoDeleteAfteTitle");

            PrimaryButtonText = Strings.Resources.OK;
            SecondaryButtonText = Strings.Resources.Cancel;

                var seconds = new int[]
                {
                    0,
                    60 * 60 * 24,
                    60 * 60 * 24 * 2,
                    60 * 60 * 24 * 3,
                    60 * 60 * 24 * 4,
                    60 * 60 * 24 * 5,
                    60 * 60 * 24 * 6,
                    60 * 60 * 24 * 7,
                    60 * 60 * 24 * 7 * 2,
                    60 * 60 * 24 * 7 * 3,
                    60 * 60 * 24 * 31,
                    60 * 60 * 24 * 31 * 2,
                    60 * 60 * 24 * 31 * 3,
                    60 * 60 * 24 * 31 * 4,
                    60 * 60 * 24 * 31 * 5,
                    60 * 60 * 24 * 31 * 6,
                    60 * 60 * 24 * 365
                };

            var items = new List<TtlOption>();

            foreach (var option in seconds)
            {
                items.Add(new TtlOption(option, option == 0 ? LocaleService.Current.GetString("Desktop.ShortMessageLifetimeForever") : Locale.FormatTtl(option)));
            }

            _items = items;
            ItemsHost.ItemsSource = items;
            ItemsHost.SelectedIndex = 0;
        }

        public int Value
        {
            get => SelectedItem?.Value ?? 0;
            set => SelectedItem = _items.FirstOrDefault(x => x.Value == value) ?? _items.FirstOrDefault();
        }

        public TtlOption SelectedItem
        {
            get => ItemsHost.SelectedItem as TtlOption;
            set => ItemsHost.SelectedItem = value;
        }

        private void ItemsHost_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue || !(args.Item is TtlOption))
            {
                return;
            }

            args.ItemContainer.Content = ((TtlOption)args.Item).Text;
            args.ItemContainer.HorizontalContentAlignment = HorizontalAlignment.Center;
            args.Handled = true;
        }

        private void ItemsHost_Loaded(object sender, RoutedEventArgs e)
        {
            var scrollingHost = ItemsHost.GetScrollViewer();
            if (scrollingHost != null)
            {
                scrollingHost.ViewChanged -= ItemsHost_ViewChanged;
                scrollingHost.ViewChanged += ItemsHost_ViewChanged;
            }

            ItemsHost_SelectionChanged(sender, null);
        }

        private void ItemsHost_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            var scrollingHost = sender as ScrollViewer;
            if (e.IsIntermediate || scrollingHost == null)
            {
                return;
            }

            var index = (int)(scrollingHost.VerticalOffset / 40);
            if (index >= 0 && index < ItemsHost.Items.Count)
            {
                ItemsHost.SelectionChanged -= ItemsHost_SelectionChanged;
                ItemsHost.SelectedIndex = index;
                ItemsHost.SelectionChanged += ItemsHost_SelectionChanged;
            }
        }

        private void ItemsHost_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var scrollingHost = ItemsHost.GetScrollViewer();
            if (scrollingHost != null && ItemsHost.SelectedIndex != -1)
            {
                if (e == null)
                {
                    scrollingHost.ViewChanged -= ItemsHost_ViewChanged;
                    ItemsHost.ScrollIntoView(ItemsHost.SelectedItem);
                    scrollingHost.UpdateLayout();
                    scrollingHost.ViewChanged += ItemsHost_ViewChanged;
                }

                scrollingHost?.ChangeView(null, ItemsHost.SelectedIndex * 40, null, e == null);
            }
        }
    }
}
