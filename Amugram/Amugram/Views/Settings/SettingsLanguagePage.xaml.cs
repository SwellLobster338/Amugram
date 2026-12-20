//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using Amugram.Common;
using Amugram.Controls;

using Telegram.Td.Api;
using Amugram.ViewModels.Settings;
using System.Collections.Specialized;
using System.ComponentModel;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Amugram.Views.Settings
{
    public sealed partial class SettingsLanguagePage : HostedPage
    {
        public SettingsLanguageViewModel ViewModel => DataContext as SettingsLanguageViewModel;

        public SettingsLanguagePage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsLanguageViewModel>();
            Loaded += SettingsLanguagePage_Loaded;
            Unloaded += SettingsLanguagePage_Unloaded;
        }

        private void SettingsLanguagePage_Loaded(object sender, RoutedEventArgs e)
        {
            ViewModel.Items.CollectionChanged -= Languages_CollectionChanged;
            ViewModel.Items.CollectionChanged += Languages_CollectionChanged;
            ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
            ViewModel.PropertyChanged += ViewModel_PropertyChanged;
            UpdateEmptyState();
        }

        private void SettingsLanguagePage_Unloaded(object sender, RoutedEventArgs e)
        {
            ViewModel.Items.CollectionChanged -= Languages_CollectionChanged;
            ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        }

        private void Languages_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e) => UpdateEmptyState();

        private void ViewModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SettingsLanguageViewModel.HasLoadedLanguages))
            {
                UpdateEmptyState();
            }
        }

        private void UpdateEmptyState()
        {
            EmptyLanguages.Visibility = ViewModel.HasLoadedLanguages && ViewModel.Items.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void RadioButton_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton button && button.Tag is LanguagePackInfo language)
            {
                ViewModel.ChangeCommand.Execute(language);
            }
        }

        #region Context menu

        private void Language_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var info = List.ItemFromContainer(sender) as LanguagePackInfo;
            if (info == null || !info.IsInstalled)
            {
                return;
            }

            var flyout = new MenuFlyout();
            flyout.Items.Add(new MenuFlyoutItem { Text = Strings.Resources.Delete, Command = ViewModel.DeleteCommand, CommandParameter = info });
            args.ShowAt(flyout, sender as FrameworkElement);
        }

        #endregion

        #region Recycle

        private void OnChoosingItemContainer(ListViewBase sender, ChoosingItemContainerEventArgs args)
        {
            if (args.ItemContainer == null)
            {
                args.ItemContainer = new ListViewItem();
                args.ItemContainer.Style = sender.ItemContainerStyle;
                args.ItemContainer.ContentTemplate = sender.ItemTemplate;
                args.ItemContainer.ContextRequested += Language_ContextRequested;
            }

            args.IsContainerPrepared = true;
        }

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                return;
            }
            else if (args.ItemContainer.ContentTemplateRoot is RadioButton content && args.Item is LanguagePackInfo language)
            {
                content.Checked -= RadioButton_Checked;

                // Justified because Checked
                content.Tag = language;
                content.IsChecked = language.Id == ViewModel.SelectedItem?.Id;

                content.Checked += RadioButton_Checked;

                var grid = content.Content as Grid;
                if (grid != null)
                {
                    var nativeName = grid.Children[0] as TextBlock;
                    var name = grid.Children[1] as TextBlock;

                    nativeName.Text = language.NativeName;
                    name.Text = language.Name;
                }

                args.Handled = true;
            }
        }

        #endregion

        private void ChangeTranslateChat_Click(object sender, RoutedEventArgs e) => ViewModel.ChangeTranslateChat();

        #region Binding

        private Visibility ConvertDoNotTranslate(bool messages, bool chats)
        {
            return messages || chats
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        #endregion
    }
}
