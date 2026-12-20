using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Amugram.Controls;
using Amugram.Common;
using Amugram.Navigation.Services;
using Amugram.Views.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views
{
    public sealed partial class ModernFeaturePage : HostedPage, Amugram.Navigation.INavigablePage
    {
        private readonly TextBlock _title = new TextBlock { FontSize = 20, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        private readonly ContentControl _action = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        public ModernFeaturePage()
        {
            MediaTrace.WriteImmediate("feature.page.ctor.begin", "page=ModernFeaturePage");
            InitializeComponent();
            MediaTrace.WriteImmediate("feature.page.ctor.xaml-ready", "page=ModernFeaturePage");
            // MasterDetailView reads Header during Frame.Navigated, before OnNavigatedTo.
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Children.Add(_title); Grid.SetColumn(_action, 1); header.Children.Add(_action);
            MediaTrace.WriteImmediate("feature.page.ctor.header-ready", "page=ModernFeaturePage");
            Header = new ContentPageHeader { Content = header };
            _title.FontFamily = ModernFeaturePopup.TextFont;
            MediaTrace.WriteImmediate("feature.page.ctor.complete", "page=ModernFeaturePage");
        }
        public void OnBackRequested(Amugram.Common.HandledRoutedEventArgs args)
        {
            if (_entry?.View.TryGoBack() == true) args.Handled = true;
        }
        private sealed class Entry
        {
            public ModernFeaturePopup View;
            public TaskCompletionSource<bool> Completion = new TaskCompletionSource<bool>();
        }
        private static readonly Dictionary<string, Entry> Pending = new Dictionary<string, Entry>();
        private Entry _entry;
        private string _key;
        public ModernFeaturePopup FeatureView => _entry?.View;
        public static Task ShowAsync(INavigationService navigation, ModernFeaturePopup view)
        {
            var traceStories = view is StoryAlbumsPopup;
            if (traceStories) MediaTrace.WriteImmediate("feature.page.navigate.begin", "view=" + view.GetType().Name);
            var key = Guid.NewGuid().ToString();
            var entry = new Entry { View = view };
            Pending.Add(key, entry);
            try
            {
                if (traceStories) MediaTrace.WriteImmediate("feature.page.navigation-service.begin", "view=" + view.GetType().Name);
                var navigated = navigation.Navigate(typeof(ModernFeaturePage), key);
                if (traceStories) MediaTrace.WriteImmediate("feature.page.navigation-service.returned", "result=" + navigated);
                if (!navigated) throw new InvalidOperationException("Не удалось открыть страницу.");
                if (traceStories) MediaTrace.WriteImmediate("feature.page.navigate.returned", "view=" + view.GetType().Name);
                return entry.Completion.Task;
            }
            catch { Pending.Remove(key); throw; }
        }
        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            var traceStories = e.Parameter is string key && Pending.TryGetValue(key, out var pending) && pending.View is StoryAlbumsPopup;
            if (traceStories) MediaTrace.WriteImmediate("feature.page.navigating.sync", "parameter=key");
            MediaTrace.Write("feature.page.navigating", "parameter=" + (e.Parameter == null ? "null" : e.Parameter.GetType().Name));
            base.OnNavigatedTo(e);
            _key = e.Parameter as string;
            if (_key == null || !Pending.TryGetValue(_key, out _entry))
            {
                Content = new TextBlock { Text = "Откройте раздел заново из профиля или настроек.", Margin = new Thickness(16) };
                return;
            }
            Background = Application.Current.Resources["AppBackgroundBrush"] as Windows.UI.Xaml.Media.Brush;
            _title.Text = _entry.View.Title;
            // Keep the same header object observed by MasterDetailView, but let
            // source editors with their own action row use the entire viewport.
            Header.Visibility = _entry.View.HasOwnHeader ? Visibility.Collapsed : Visibility.Visible;
            if (_entry.View.Content is Amugram.Views.Desktop.IDesktopFeatureView desktop)
            {
                var action = desktop.HeaderAction;
                if ((action as FrameworkElement)?.Parent is Panel parent) parent.Children.Remove(action);
                _action.Content = action;
            }
            Content = _entry.View;
            _entry.View.ClosePage = () => { if (Frame?.CanGoBack == true) Frame.GoBack(); };
            if (traceStories) MediaTrace.WriteImmediate("feature.page.activate.call", "view=" + _entry.View.GetType().Name);
            _entry.View.Activate();
            if (traceStories) MediaTrace.WriteImmediate("feature.page.activated.sync", "view=" + _entry.View.GetType().Name);
            MediaTrace.Write("feature.page.activated", "view=" + _entry.View.GetType().Name);
        }
        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            if (_entry != null)
            {
                MediaTrace.Write("feature.page.leaving", "view=" + _entry.View.GetType().Name + ",mode=" + e.NavigationMode);
                _entry.View.ClosePage = null;
                _action.Content = null;
                _entry.View.Deactivate();
                Content = null;
                // A nested feature is a normal back-stack entry. Keep the parent
                // alive so returning from the editor restores its original content.
                if (e.NavigationMode == NavigationMode.Back)
                {
                    _entry.Completion.TrySetResult(true);
                    Pending.Remove(_key);
                }
            }
            base.OnNavigatedFrom(e);
        }
    }
}
