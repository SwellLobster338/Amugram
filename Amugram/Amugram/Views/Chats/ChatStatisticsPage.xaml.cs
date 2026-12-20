using System.Linq;
using System.Text;
using Telegram.Td.Api;
using Amugram.Charts;
using Amugram.Charts.DataView;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.ViewModels.Chats;
using Amugram.ViewModels.Delegates;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views.Chats
{
    public sealed partial class ChatStatisticsPage : HostedPage, IChatDelegate
    {
        private long _chatId;

        public ChatStatisticsViewModel ViewModel => DataContext as ChatStatisticsViewModel;

        public ChatStatisticsPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<ChatStatisticsViewModel, IChatDelegate>(this);

            _loadIndex++;

            if (_loadIndex > 8)
            {
                _loadIndex = 0;
            }
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            if (e.Parameter is long chatId)
            {
                _chatId = chatId;
            }
        }

        #region Delegate

        public void UpdateChat(Chat chat)
        {
            UpdateChatTitle(chat);
            UpdateChatPhoto(chat);
        }

        public void UpdateChatTitle(Chat chat)
        {
            Title.Text = ViewModel.CacheService.GetTitle(chat);
        }

        public void UpdateChatPhoto(Chat chat)
        {
            Photo.Source = PlaceholderHelper.GetChat(ViewModel.ProtoService, chat, 36);
        }

        #endregion

        #region Binding

        private string ConvertPeriod(DateRange period)
        {
            if (period == null)
            {
                return string.Empty;
            }

            var start = Utils.UnixTimestampToDateTime(period.StartDate);
            var end = Utils.UnixTimestampToDateTime(period.EndDate);

            return string.Format("{0} - {1}", BindConvert.Current.ShortDate.Format(start), BindConvert.Current.ShortDate.Format(end));
        }

        private string ConvertShowMore(int count)
        {
            return Locale.Declension("ShowVotes", count);
        }

        private bool ConvertPageLoading(bool isLoading, ChatStatistics statistics)
        {
            return isLoading && statistics == null;
        }

        private Visibility ConvertLoading(bool isLoading, ChatStatistics statistics)
        {
            return ConvertPageLoading(isLoading, statistics) ? Visibility.Visible : Visibility.Collapsed;
        }

        private Visibility ConvertErrorState(bool isLoading, ChatStatistics statistics)
        {
            return !isLoading && statistics == null ? Visibility.Visible : Visibility.Collapsed;
        }

        private Visibility ConvertNoCharts(int count)
        {
            return count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void RefreshStatistics_Click(object sender, RoutedEventArgs e)
        {
            if (_chatId == 0 && ViewModel.Chat != null)
            {
                _chatId = ViewModel.Chat.Id;
            }

            if (_chatId != 0)
            {
                await ViewModel.OnNavigatedToAsync(_chatId, NavigationMode.Refresh, null);
            }
        }

        private void RecentPost_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.DataContext is MessageInteractionCounters interaction)
            {
                ViewModel.OpenPostCommand.Execute(interaction.Message);
            }
        }

        private void OnRecentPostElementPrepared(Microsoft.UI.Xaml.Controls.ItemsRepeater sender, Microsoft.UI.Xaml.Controls.ItemsRepeaterElementPreparedEventArgs args)
        {
            if (!(args.Element is Button button) || !(button.DataContext is MessageInteractionCounters interaction) || !(button.Content is Grid content))
            {
                return;
            }

            var summary = content.Children[0] as TextBlock;
            var counters = content.Children[1] as TextBlock;
            if (summary == null || counters == null)
            {
                return;
            }

            var messageSummary = Automation.GetSummary(ViewModel.ProtoService, interaction.Message, true);
            summary.Text = string.IsNullOrWhiteSpace(messageSummary)
                ? Strings.Resources.Message
                : messageSummary.Trim().TrimEnd(',', ' ');

            var values = new System.Collections.Generic.List<string>();
            if (interaction.ViewCount > 0)
            {
                values.Add(Locale.Declension("Views", interaction.ViewCount));
            }
            if (interaction.ForwardCount > 0)
            {
                values.Add(Locale.Declension("ForwardedMessageCount", interaction.ForwardCount));
            }

            counters.Text = string.Join(" · ", values);
            AutomationProperties.SetName(button, summary.Text);
            AutomationProperties.SetHelpText(button, counters.Text);
        }

        #endregion

        public static int _loadIndex = 2;

        private async void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                return;
            }

            var root = args.ItemContainer.ContentTemplateRoot as HeaderedControl;
            var data = args.Item as ChartViewData;
            if (root == null || data == null || root.Items.Count < 3)
            {
                return;
            }

            var border = root.Items[0] as AspectView;
            var checks = root.Items[1] as WrapPanel;
            var status = root.Items[2] as Grid;
            if (border == null || checks == null || status == null)
            {
                return;
            }

            var statusText = status.Children.Count > 0 ? status.Children[0] as TextBlock : null;
            var retryButton = status.Children.Count > 1 ? status.Children[1] as Button : null;

            if (args.Phase < 2)
            {
                root.Header = data.title;
                AutomationProperties.SetName(root, data.title);
                border.Visibility = Visibility.Visible;
                border.Children.Clear();
                checks.Visibility = Visibility.Collapsed;
                status.Visibility = Visibility.Collapsed;

                args.RegisterUpdateCallback(2, OnContainerContentChanging);
                return;
            }

            border.Constraint = data;

            if (data.token != null)
            {
                if (data.loading)
                {
                    if (statusText != null)
                    {
                        statusText.Text = Strings.Resources.LoadingStats;
                    }
                    status.Visibility = Visibility.Visible;
                    border.Visibility = Visibility.Collapsed;
                    return;
                }

                data.loading = true;
                status.Visibility = Visibility.Visible;
                border.Visibility = Visibility.Collapsed;
                if (statusText != null)
                {
                    statusText.Text = Strings.Resources.LoadingStats;
                }

                var loaded = false;
                try
                {
                    loaded = await data.LoadAsync(ViewModel.ProtoService, ViewModel.Chat.Id);
                }
                catch
                {
                    loaded = false;
                }
                finally
                {
                    data.loading = false;
                }

                if (args.ItemIndex < 0 || args.ItemIndex >= ViewModel.Items.Count ||
                    !ReferenceEquals(ViewModel.Items[args.ItemIndex], data) || !ReferenceEquals(root.DataContext, data))
                {
                    return;
                }

                if (!loaded)
                {
                    data.isError = true;
                }
            }

            if (data.isError || data.isEmpty || data.chartData == null)
            {
                border.Visibility = Visibility.Collapsed;
                checks.Visibility = Visibility.Collapsed;
                if (statusText != null)
                {
                    statusText.Text = data.isError ? Strings.Resources.ErrorOccurred : Strings.Resources.SearchEmptyViewTitle;
                }
                if (retryButton != null)
                {
                    retryButton.Visibility = data.isError ? Visibility.Visible : Visibility.Collapsed;
                }
                status.Visibility = Visibility.Visible;
                AutomationProperties.SetName(root, string.Format("{0}. {1}", data.title, statusText?.Text));
                return;
            }

            //if (args.ItemIndex != _loadIndex)
            //{
            //    root.Header = data.title;
            //    return;
            //}

            BaseChartView chartView = null;
            //BaseChartView zoomedChartView = null;

            switch (data.graphType)
            {
                case 1:
                    chartView = new DoubleLinearChartView();
                    //zoomedChartView = new DoubleLinearChartView();
                    //zoomedChartView.legendSignatureView.useHour = true;
                    break;
                case 2:
                    chartView = new StackBarChartView();
                    //zoomedChartView = new StackBarChartView();
                    //zoomedChartView.legendSignatureView.useHour = true;
                    break;
                case 3:
                    chartView = new BarChartView();
                    //zoomedChartView = new LinearChartView();
                    //zoomedChartView.legendSignatureView.useHour = true;
                    break;
                case 4:
                    chartView = new StackLinearChartView();
                    //chartView.legendSignatureView.showPercentage = true;
                    //zoomedChartView = new PieChartView();
                    break;
                case 5:
                    chartView = new StepChartView();
                    //zoomedChartView = new LinearChartView();
                    //zoomedChartView.legendSignatureView.useHour = true;
                    break;
                case 6:
                    chartView = new DoubleStepChartView();
                    //zoomedChartView = new DoubleLinearChartView();
                    //zoomedChartView.legendSignatureView.useHour = true;
                    break;
                default:
                    chartView = new LinearChartView();
                    //zoomedChartView = new LinearChartView();
                    //zoomedChartView.legendSignatureView.useHour = true;
                    break;
            }

            root.Header = data.title;
            AutomationProperties.SetName(root, data.title);
            border.Visibility = Visibility.Visible;
            status.Visibility = Visibility.Collapsed;
            if (retryButton != null)
            {
                retryButton.Visibility = Visibility.Collapsed;
            }
            border.Children.Clear();
            border.Children.Add(chartView);
            checks.Children.Clear();
            checks.Visibility = Visibility.Collapsed;

            chartView.Loaded += (s, myargs) =>
            {
                if (!ReferenceEquals(root.DataContext, data) || !ReferenceEquals(border.Children.FirstOrDefault(), chartView))
                {
                    return;
                }

                chartView.SetDataPublic(data.chartData);

                var lines = chartView.GetLines();
                if (lines.Count > 1)
                {
                    foreach (var line in lines)
                    {
                        var check = new FauxCheckBox();
                        check.Style = Resources["LineCheckBoxStyle"] as Style;
                        check.Content = line.line.name;
                        check.IsChecked = line.enabled;
                        check.Background = new SolidColorBrush(line.lineColor);
                        check.Margin = new Thickness(12, 0, 0, 12);
                        check.DataContext = line;
                        check.Tag = chartView;
                        check.Click += CheckBox_Checked;

                        checks.Children.Add(check);
                    }

                    checks.Visibility = Visibility.Visible;
                }
                else
                {
                    checks.Visibility = Visibility.Collapsed;
                }
            };
        }

        private void CheckBox_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox check && check.DataContext is LineViewData line && check.Tag is BaseChartView chartView)
            {
                var lines = chartView.GetLines();
                if (line.enabled && lines.Except(new[] { line }).Any(x => x.enabled))
                {
                    line.enabled = false;
                    check.IsChecked = false;

                    chartView.onCheckChanged();
                }
                else if (!line.enabled)
                {
                    line.enabled = true;
                    check.IsChecked = true;

                    chartView.onCheckChanged();
                }
                else
                {
                    VisualUtilities.ShakeView(check);
                }

                //var border =

                //test.onCheckChanged();
            }

        }


        private void OnElementPrepared(Microsoft.UI.Xaml.Controls.ItemsRepeater sender, Microsoft.UI.Xaml.Controls.ItemsRepeaterElementPreparedEventArgs args)
        {
            var button = args.Element as Button;
            var content = button.Content as Grid;

            var title = content.Children[1] as TextBlock;
            var subtitle = content.Children[2] as TextBlock;
            var photo = content.Children[0] as ProfilePicture;

            if (button.DataContext is ChatStatisticsMessageSenderInfo senderInfo)
            {
                var user = ViewModel.CacheService.GetUser(senderInfo.UserId);
                if (user == null)
                {
                    return;
                }

                var stringBuilder = new StringBuilder();
                if (senderInfo.SentMessageCount > 0)
                {
                    stringBuilder.Append(Locale.Declension("messages", senderInfo.SentMessageCount));
                }

                if (senderInfo.AverageCharacterCount > 0)
                {
                    if (stringBuilder.Length > 0)
                    {
                        stringBuilder.Append(", ");
                    }
                    stringBuilder.AppendFormat(Strings.Resources.CharactersPerMessage, Locale.Declension("Characters", senderInfo.AverageCharacterCount));
                }

                title.Text = user.GetFullName();
                subtitle.Text = stringBuilder.ToString();
                photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 36);

                button.Command = ViewModel.OpenProfileCommand;
                button.CommandParameter = senderInfo.UserId;
            }
            else if (button.DataContext is ChatStatisticsAdministratorActionsInfo adminInfo)
            {
                var user = ViewModel.CacheService.GetUser(adminInfo.UserId);
                if (user == null)
                {
                    return;
                }

                var stringBuilder = new StringBuilder();
                if (adminInfo.DeletedMessageCount > 0)
                {
                    stringBuilder.Append(Locale.Declension("Deletions", adminInfo.DeletedMessageCount));
                }

                if (adminInfo.BannedUserCount > 0)
                {
                    if (stringBuilder.Length > 0)
                    {
                        stringBuilder.Append(", ");
                    }

                    stringBuilder.Append(Locale.Declension("Bans", adminInfo.BannedUserCount));
                }

                if (adminInfo.RestrictedUserCount > 0)
                {
                    if (stringBuilder.Length > 0)
                    {
                        stringBuilder.Append(", ");
                    }

                    stringBuilder.Append(Locale.Declension("Restrictions", adminInfo.RestrictedUserCount));
                }

                title.Text = user.GetFullName();
                subtitle.Text = stringBuilder.ToString();
                photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 36);

                button.Command = ViewModel.OpenProfileCommand;
                button.CommandParameter = adminInfo.UserId;
            }
            else if (button.DataContext is ChatStatisticsInviterInfo inviterInfo)
            {
                var user = ViewModel.CacheService.GetUser(inviterInfo.UserId);
                if (user == null)
                {
                    return;
                }

                if (inviterInfo.AddedMemberCount > 0)
                {
                    subtitle.Text = Locale.Declension("Invitations", inviterInfo.AddedMemberCount);
                }
                else
                {
                    subtitle.Text = string.Empty;
                }

                title.Text = user.GetFullName();
                photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 36);

                button.Command = ViewModel.OpenProfileCommand;
                button.CommandParameter = inviterInfo.UserId;
            }
        }
    }
}
