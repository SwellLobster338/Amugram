using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using Amugram.Common;
using Amugram.Collections;
using Amugram.Converters;
using Amugram.Services;
using Amugram.Services.Settings;
using Amugram.ViewModels.Settings;
using Windows.Foundation.Metadata;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;

namespace Amugram.Views.Settings
{
    public sealed partial class SettingsThemesPage : HostedPage
    {
        public MvxObservableCollection<ThemeListEntry> ThemeRows { get; } = new MvxObservableCollection<ThemeListEntry>();

        public SettingsThemesViewModel ViewModel => DataContext as SettingsThemesViewModel;

        public SettingsThemesPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsThemesViewModel>();
            ViewModel.Items.CollectionChanged += OnThemeCollectionsChanged;
            ViewModel.Custom.CollectionChanged += OnThemeCollectionsChanged;
            RefreshThemeRows();

            if (ApiInfo.CanUseNewFlyoutPlacementMode)
            {
                MenuFlyout.Placement = FlyoutPlacementMode.BottomEdgeAlignedRight;
            }
        }

        private async void Switch_Click(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton radio && radio.Tag is ThemeInfoBase info)
            {
                await ViewModel.SetThemeAsync(info);
            }
        }

        #region Context menu

        private void Theme_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var element = sender as FrameworkElement;
            var theme = element.Tag as ThemeInfoBase;
            if (theme == null)
            {
                return;
            }

            var flyout = new MenuFlyout();
            flyout.CreateFlyoutItem(ViewModel.ThemeCreateCommand, theme, Strings.Resources.CreateNewThemeMenu, new FontIcon { Glyph = Icons.Theme });

            if (!theme.IsOfficial)
            {
                flyout.CreateFlyoutSeparator();
                flyout.CreateFlyoutItem(ViewModel.ThemeShareCommand, theme, Strings.Resources.ShareFile, new FontIcon { Glyph = Icons.Share });
                flyout.CreateFlyoutItem(ViewModel.ThemeEditCommand, theme, Strings.Resources.Edit, new FontIcon { Glyph = Icons.Edit });
                flyout.CreateFlyoutItem(ViewModel.ThemeDeleteCommand, theme, Strings.Resources.Delete, new FontIcon { Glyph = Icons.Delete });
            }

            args.ShowAt(flyout, element);
        }

        #endregion

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue || args.ItemContainer == null)
            {
                return;
            }

            ApplyThemeSelection(args.Item as ThemeListEntry, args.ItemContainer.ContentTemplateRoot as Grid);
        }

        private void OnThemeCollectionsChanged(object sender, NotifyCollectionChangedEventArgs args)
        {
            RefreshThemeRows();
        }

        private void RefreshThemeRows()
        {
            var rows = new List<ThemeListEntry>();
            rows.Add(ThemeListEntry.Section(Strings.Resources.BuiltInThemes));
            foreach (var theme in ViewModel.Items)
            {
                rows.Add(ThemeListEntry.ForTheme(theme));
            }

            if (ViewModel.Custom.Count > 0)
            {
                rows.Add(ThemeListEntry.Section(Strings.Resources.CustomThemes));
                foreach (var theme in ViewModel.Custom)
                {
                    rows.Add(ThemeListEntry.ForTheme(theme));
                }
            }

            var changed = rows.Count != ThemeRows.Count;
            if (!changed)
            {
                for (var i = 0; i < rows.Count; i++)
                {
                    if (!ThemeRows[i].Matches(rows[i]))
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (changed)
            {
                ThemeRows.ReplaceWith(rows);
            }
            else
            {
                RefreshVisibleThemeSelection();
            }
        }

        private void RefreshVisibleThemeSelection()
        {
            foreach (var row in ThemeRows)
            {
                var container = ThemeList.ContainerFromItem(row) as ListViewItem;
                if (container != null)
                {
                    ApplyThemeSelection(row, container.ContentTemplateRoot as Grid);
                }
            }
        }

        private static void ApplyThemeSelection(ThemeListEntry row, Grid root)
        {
            var themeBorder = root != null && root.Children.Count > 1 ? root.Children[1] as Border : null;
            var radio = themeBorder != null ? themeBorder.Child as RadioButton : null;
            if (radio != null)
            {
                radio.IsChecked = row != null && row.Theme != null && IsThemeSelected(row.Theme, SettingsService.Current.Appearance);
            }
        }

        internal static bool IsThemeSelected(ThemeInfoBase theme, AppearanceSettings appearance)
        {
            if (theme == null || appearance == null)
            {
                return false;
            }

            if (theme is ThemeCustomInfo custom)
            {
                return appearance.RequestedThemeType == TelegramThemeType.Custom &&
                    string.Equals(appearance.RequestedThemeCustom, custom.Path, StringComparison.OrdinalIgnoreCase);
            }

            if (theme is ThemeAccentInfo accent)
            {
                return appearance.RequestedThemeType == accent.Type &&
                    appearance.Accents[accent.Type] == accent.AccentColor;
            }

            if (theme is ThemeSystemInfo)
            {
                return appearance.RequestedThemeType == TelegramThemeType.System &&
                    appearance.RequestedTheme == ElementTheme.Default;
            }

            var isLight = theme.Parent.HasFlag(TelegramTheme.Light);
            return appearance.RequestedThemeType == (isLight ? TelegramThemeType.Classic : TelegramThemeType.Night) &&
                appearance.RequestedTheme == (isLight ? ElementTheme.Light : ElementTheme.Dark);
        }
    }

    public sealed class ThemeListEntry
    {
        private ThemeListEntry(string sectionTitle, ThemeInfoBase theme)
        {
            SectionTitle = sectionTitle ?? string.Empty;
            Theme = theme;
        }

        public string SectionTitle { get; private set; }
        public ThemeInfoBase Theme { get; private set; }
        public bool IsSectionHeader => Theme == null;
        public bool IsTheme => Theme != null;
        public string ThemeName => Theme != null ? Theme.Name : string.Empty;
        public Windows.UI.Color ChatBackgroundColor => Theme != null ? Theme.ChatBackgroundColor : Windows.UI.Color.FromArgb(0, 0, 0, 0);
        public Windows.UI.Color MessageBackgroundColor => Theme != null ? Theme.MessageBackgroundColor : Windows.UI.Color.FromArgb(0, 0, 0, 0);
        public Windows.UI.Color MessageBackgroundOutColor => Theme != null ? Theme.MessageBackgroundOutColor : Windows.UI.Color.FromArgb(0, 0, 0, 0);

        public static ThemeListEntry Section(string title)
        {
            return new ThemeListEntry(title, null);
        }

        public static ThemeListEntry ForTheme(ThemeInfoBase theme)
        {
            return new ThemeListEntry(null, theme);
        }

        public bool Matches(ThemeListEntry other)
        {
            if (other == null || IsSectionHeader != other.IsSectionHeader)
            {
                return false;
            }

            if (IsSectionHeader)
            {
                return string.Equals(SectionTitle, other.SectionTitle, StringComparison.Ordinal);
            }

            if (Theme.GetType() != other.Theme.GetType() ||
                !string.Equals(ThemeName, other.ThemeName, StringComparison.Ordinal) ||
                Theme.Parent != other.Theme.Parent ||
                ChatBackgroundColor != other.ChatBackgroundColor ||
                MessageBackgroundColor != other.MessageBackgroundColor ||
                MessageBackgroundOutColor != other.MessageBackgroundOutColor)
            {
                return false;
            }

            if (Theme is ThemeCustomInfo custom)
            {
                return string.Equals(custom.Path, ((ThemeCustomInfo)other.Theme).Path, StringComparison.OrdinalIgnoreCase);
            }

            if (Theme is ThemeAccentInfo accent)
            {
                var otherAccent = (ThemeAccentInfo)other.Theme;
                return accent.Type == otherAccent.Type && accent.AccentColor == otherAccent.AccentColor;
            }

            return true;
        }
    }
}
