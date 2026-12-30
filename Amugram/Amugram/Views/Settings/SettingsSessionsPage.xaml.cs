using System.Linq;
using System.ComponentModel;
using Telegram.Td.Api;
using Amugram.Controls.Cells;
using Amugram.Converters;
using Amugram.ViewModels.Settings;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;

namespace Amugram.Views.Settings
{
    public sealed partial class SettingsSessionsPage : HostedPage
    {
        private bool _syncingSessionTtlOptions;

        public SettingsSessionsViewModel ViewModel => DataContext as SettingsSessionsViewModel;

        public SettingsSessionsPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsSessionsViewModel>();
            ViewModel.PropertyChanged += ViewModel_PropertyChanged;
            BuildSessionTtlOptions();
        }

        private void ViewModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SettingsSessionsViewModel.SessionTtlOptions))
            {
                BuildSessionTtlOptions();
            }
            else if (e.PropertyName == nameof(SettingsSessionsViewModel.SessionTtl))
            {
                UpdateSessionTtlOptionSelection();
            }
            else if (e.PropertyName == nameof(SettingsSessionsViewModel.IsTtlEnabled))
            {
                UpdateSessionTtlOptionsEnabled();
            }
        }

        private void UpdateSessionTtlOptionsEnabled()
        {
            foreach (var option in SessionTtlOptionsPanel.Children.OfType<RadioButton>())
            {
                option.IsEnabled = ViewModel.IsTtlEnabled;
            }
        }

        private void BuildSessionTtlOptions()
        {
            _syncingSessionTtlOptions = true;
            try
            {
                SessionTtlOptionsPanel.Children.Clear();
                for (var index = 0; index < ViewModel.SessionTtlOptions.Count; index++)
                {
                    if (index > 0)
                    {
                        SessionTtlOptionsPanel.Children.Add(new Windows.UI.Xaml.Shapes.Rectangle
                        {
                            Height = 1,
                            Margin = new Thickness(12, 0, 0, 0),
                            Fill = (Windows.UI.Xaml.Media.Brush)Application.Current.Resources["AmugramMobileSeparatorBrush"],
                            IsHitTestVisible = false
                        });
                    }

                    var option = new RadioButton
                    {
                        Content = ViewModel.SessionTtlOptions[index],
                        GroupName = "SessionTtl",
                        Tag = index,
                        MinHeight = 48,
                        Padding = new Thickness(12, 4, 12, 4),
                        HorizontalContentAlignment = HorizontalAlignment.Stretch,
                        Foreground = (Windows.UI.Xaml.Media.Brush)Application.Current.Resources["AmugramMobileTextPrimaryBrush"],
                        IsEnabled = ViewModel.IsTtlEnabled,
                        IsChecked = index == ViewModel.SessionTtl
                    };
                    AutomationProperties.SetName(option, ViewModel.SessionTtlOptions[index]);
                    option.Checked += SessionTtlOption_Checked;
                    SessionTtlOptionsPanel.Children.Add(option);
                }
            }
            finally
            {
                _syncingSessionTtlOptions = false;
            }
        }

        private void UpdateSessionTtlOptionSelection()
        {
            _syncingSessionTtlOptions = true;
            try
            {
                foreach (var option in SessionTtlOptionsPanel.Children.OfType<RadioButton>())
                {
                    option.IsChecked = (int)option.Tag == ViewModel.SessionTtl;
                }
            }
            finally
            {
                _syncingSessionTtlOptions = false;
            }
        }

        private void SessionTtlOption_Checked(object sender, RoutedEventArgs e)
        {
            if (_syncingSessionTtlOptions || !(sender is RadioButton option) || !(option.Tag is int index)) return;
            ViewModel.SessionTtl = index;
        }

        private void ListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            ViewModel.TerminateCommand.Execute(e.ClickedItem);
        }

        private void Current_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.TerminateCommand.Execute(ViewModel.Current);
        }

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                return;
            }

            if (args.ItemContainer.ContentTemplateRoot is SessionCell cell)
            {
                cell.UpdateSession(args.Item as Session);
                var accessibleSession = args.Item as Session;
                AutomationProperties.SetName(args.ItemContainer, GetSessionAutomationName(accessibleSession));
            }

            // Table layout
            var first = false;
            var last = false;

            if (args.Item is Session session)
            {
                var list = session.IsPasswordPending ? ViewModel.Items.FirstOrDefault() : ViewModel.Items.LastOrDefault();
                if (list == null)
                {
                    return;
                }

                var index = list.IndexOf(session);
                first = index == 0;
                last = index == list.Count - 1;
            }

            var presenter = VisualTreeHelper.GetChild(args.ItemContainer, 0) as ListViewItemPresenter;
            if (presenter != null)
            {
                presenter.CornerRadius = new CornerRadius(first ? 8 : 0, first ? 8 : 0, last ? 8 : 0, last ? 8 : 0);
            }
        }

        private string GetSessionAutomationName(Session session)
        {
            if (session == null) return string.Empty;

            var activity = session.IsCurrent
                ? Strings.Resources.Online
                : BindConvert.Current.DateExtended(session.LastActiveDate);
            return string.Join(", ", new[]
            {
                session.DeviceModel,
                session.ApplicationName,
                session.ApplicationVersion,
                session.Location,
                activity
            }.Where(value => !string.IsNullOrWhiteSpace(value)));
        }
    }
}
