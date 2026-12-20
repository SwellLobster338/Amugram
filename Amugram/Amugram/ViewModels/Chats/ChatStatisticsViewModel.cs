using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Charts.Data;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Services;
using Amugram.ViewModels.Delegates;
using Amugram.Views;
using Windows.Data.Json;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Chats
{
    public class ChatStatisticsViewModel : TLViewModelBase, IDelegable<IChatDelegate>
    {
        private readonly ChatStatisticsLoadGate _loadGate = new ChatStatisticsLoadGate();

        public IChatDelegate Delegate { get; set; }

        public ChatStatisticsViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Items = new MvxObservableCollection<ChartViewData>();

            Interactions = new MvxObservableCollection<MessageInteractionCounters>();
            TopInviters = new MvxObservableCollection<ChatStatisticsInviterInfo>();
            TopAdministrators = new MvxObservableCollection<ChatStatisticsAdministratorActionsInfo>();
            TopSenders = new MvxObservableCollection<ChatStatisticsMessageSenderInfo>();
            TopSendersLeft = new MvxObservableCollection<ChatStatisticsMessageSenderInfo>();

            TopSendersCommand = new RelayCommand(TopSendersExecute);
            OpenProfileCommand = new RelayCommand<long>(OpenProfileExecute);
            OpenPostCommand = new RelayCommand<Message>(OpenPostExecute);
        }

        private Chat _chat;
        public Chat Chat
        {
            get => _chat;
            set => Set(ref _chat, value);
        }

        private ChatStatistics _statistics;
        public ChatStatistics Statistics
        {
            get => _statistics;
            set => Set(ref _statistics, value);
        }

        private DateRange _period;
        public DateRange Period
        {
            get => _period;
            set => Set(ref _period, value);
        }

        public MvxObservableCollection<ChartViewData> Items { get; private set; }


        public MvxObservableCollection<MessageInteractionCounters> Interactions { get; private set; }

        //
        // Summary:
        //     List of most active inviters of new members in the last week.
        public MvxObservableCollection<ChatStatisticsInviterInfo> TopInviters { get; private set; }
        //
        // Summary:
        //     List of most active administrators in the last week.
        public MvxObservableCollection<ChatStatisticsAdministratorActionsInfo> TopAdministrators { get; private set; }
        //
        // Summary:
        //     List of users sent most messages in the last week.
        public MvxObservableCollection<ChatStatisticsMessageSenderInfo> TopSenders { get; private set; }
        public MvxObservableCollection<ChatStatisticsMessageSenderInfo> TopSendersLeft { get; private set; }

        private bool _recentPostsFailed;
        public bool RecentPostsFailed
        {
            get => _recentPostsFailed;
            private set => Set(ref _recentPostsFailed, value);
        }

        public RelayCommand TopSendersCommand { get; }
        private void TopSendersExecute()
        {
            TopSenders.AddRange(TopSendersLeft);
            TopSendersLeft.Clear();
        }

        public RelayCommand<long> OpenProfileCommand { get; }
        private async void OpenProfileExecute(long userId)
        {
            var response = await ProtoService.SendAsync(new CreatePrivateChat(userId, false));
            if (response is Chat chat)
            {
                NavigationService.Navigate(typeof(ProfilePage), chat.Id);
            }
        }

        public RelayCommand<Message> OpenPostCommand { get; }
        private void OpenPostExecute(Message message)
        {
            NavigationService.NavigateToChat(message.ChatId, message.Id);
        }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            var chatId = (long)parameter;
            var lease = _loadGate.Begin();
            IsLoading = true;

            try
            {
                Chat = ProtoService.GetChat(chatId);
                Delegate?.UpdateChat(Chat);
                ClearStatisticsData();

                ChatStatisticsChannel channelStatistics = null;
                await ChatStatisticsRequestPipeline.RunAsync<BaseObject, BaseObject>(
                    lease.Token,
                    token =>
                    {
                        token.ThrowIfCancellationRequested();
                        return ProtoService.SendAsync(new GetChatStatistics(chatId, false));
                    },
                    response => response is ChatStatistics,
                    response =>
                    {
                        if (!_loadGate.IsCurrent(lease)) return;
                        var statistics = (ChatStatistics)response;
                        channelStatistics = statistics as ChatStatisticsChannel;
                        ApplyStatistics(statistics);
                    },
                    response => response is ChatStatisticsChannel channel && GetRecentMessageIds(channel).Length > 0,
                    async (response, token) =>
                    {
                        token.ThrowIfCancellationRequested();
                        var channel = (ChatStatisticsChannel)response;
                        var messages = await ProtoService.SendAsync(new GetMessages(chatId, GetRecentMessageIds(channel)));
                        token.ThrowIfCancellationRequested();
                        return messages;
                    },
                    response => response is Messages,
                    response =>
                    {
                        if (!_loadGate.IsCurrent(lease)) return;
                        ApplyRecentInteractions(channelStatistics, (Messages)response);
                        RecentPostsFailed = false;
                    },
                    () =>
                    {
                        if (_loadGate.IsCurrent(lease)) RecentPostsFailed = true;
                    },
                    () => _loadGate.IsCurrent(lease));
            }
            catch (OperationCanceledException)
            {
                // Navigation or a newer load invalidated this request.
            }
            catch (Exception)
            {
                // Keep the screen in its normal error/empty state; retry starts a fresh load.
            }
            finally
            {
                _loadGate.TryComplete(lease, () => IsLoading = false);
            }

            return;
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            _loadGate.Cancel(() => IsLoading = false);
            return base.OnNavigatedFromAsync(pageState, suspending);
        }

        private void ClearStatisticsData()
        {
            Statistics = null;
            Period = null;
            Items.Clear();
            Interactions.Clear();
            TopInviters.Clear();
            TopAdministrators.Clear();
            TopSenders.Clear();
            TopSendersLeft.Clear();
            RecentPostsFailed = false;
        }

        private void ApplyStatistics(ChatStatistics statistics)
        {
            Statistics = statistics;

            List<ChartViewData> stats;
            if (statistics is ChatStatisticsChannel channelStats)
            {
                Period = channelStats.Period;

                stats = new List<ChartViewData>(9);
                stats.Add(ChartViewData.create(channelStats.MemberCountGraph, Strings.Resources.GrowthChartTitle, 0));
                stats.Add(ChartViewData.create(channelStats.JoinGraph, Strings.Resources.FollowersChartTitle, 0));
                stats.Add(ChartViewData.create(channelStats.MuteGraph, Strings.Resources.NotificationsChartTitle, 0));
                stats.Add(ChartViewData.create(channelStats.ViewCountByHourGraph, Strings.Resources.TopHoursChartTitle, 5));
                stats.Add(ChartViewData.create(channelStats.ViewCountBySourceGraph, Strings.Resources.ViewsBySourceChartTitle, 2));
                stats.Add(ChartViewData.create(channelStats.JoinBySourceGraph, Strings.Resources.NewFollowersBySourceChartTitle, 2));
                stats.Add(ChartViewData.create(channelStats.LanguageGraph, Strings.Resources.LanguagesChartTitle, 4));
                stats.Add(ChartViewData.create(channelStats.MessageInteractionGraph, Strings.Resources.InteractionsChartTitle, 6));
                stats.Add(ChartViewData.create(channelStats.InstantViewInteractionGraph, Strings.Resources.IVInteractionsChartTitle, 6));

                Interactions.Clear();
                TopInviters.Clear();
                TopAdministrators.Clear();
                TopSenders.Clear();
                TopSendersLeft.Clear();
            }
            else if (statistics is ChatStatisticsSupergroup groupStats)
            {
                Period = groupStats.Period;

                stats = new List<ChartViewData>(8);
                stats.Add(ChartViewData.create(groupStats.MemberCountGraph, Strings.Resources.GrowthChartTitle, 0));
                stats.Add(ChartViewData.create(groupStats.JoinGraph, Strings.Resources.GroupMembersChartTitle, 0));
                stats.Add(ChartViewData.create(groupStats.JoinBySourceGraph, Strings.Resources.NewMembersBySourceChartTitle, 2));
                stats.Add(ChartViewData.create(groupStats.LanguageGraph, Strings.Resources.MembersLanguageChartTitle, 4));
                stats.Add(ChartViewData.create(groupStats.MessageContentGraph, Strings.Resources.MessagesChartTitle, 2));
                stats.Add(ChartViewData.create(groupStats.ActionGraph, Strings.Resources.ActionsChartTitle, 1));
                stats.Add(ChartViewData.create(groupStats.DayGraph, Strings.Resources.TopHoursChartTitle, 5));
                stats.Add(ChartViewData.create(groupStats.WeekGraph, Strings.Resources.TopDaysOfWeekChartTitle, 4));

                if (stats[7] != null)
                {
                    stats[7].useWeekFormat = true;
                }

                Interactions.Clear();
                TopInviters.ReplaceWith(groupStats.TopInviters);
                TopAdministrators.ReplaceWith(groupStats.TopAdministrators);

                if (groupStats.TopSenders.Count > 10)
                {
                    TopSenders.ReplaceWith(groupStats.TopSenders.Take(10));
                    TopSendersLeft.ReplaceWith(groupStats.TopSenders.Skip(10));
                }
                else
                {
                    TopSenders.ReplaceWith(groupStats.TopSenders);
                    TopSendersLeft.Clear();
                }
            }
            else
            {
                Period = null;
                Items.Clear();
                return;
            }

            Items.ReplaceWith(stats.Where(x => x != null));
        }

        private void ApplyRecentInteractions(ChatStatisticsChannel channelStats, Messages messages)
        {
            var interactions = new List<MessageInteractionCounters>(messages.MessagesValue.Count);
            foreach (var message in messages.MessagesValue)
            {
                if (message == null)
                {
                    continue;
                }

                var counters = channelStats.RecentInteractions.FirstOrDefault(x => (x.ObjectType as ChatStatisticsObjectTypeMessage)?.MessageId == message.Id);
                if (counters != null)
                {
                    interactions.Add(new MessageInteractionCounters(message, counters.ForwardCount, counters.ViewCount));
                }
            }

            Interactions.ReplaceWith(interactions);
        }

        private static long[] GetRecentMessageIds(ChatStatisticsChannel channelStats)
        {
            if (channelStats?.RecentInteractions == null)
            {
                return new long[0];
            }

            return channelStats.RecentInteractions
                .Select(x => (x.ObjectType as ChatStatisticsObjectTypeMessage)?.MessageId ?? 0)
                .Where(x => x != 0)
                .ToArray();
        }    }

    public class MessageInteractionCounters
    {
        public Message Message { get; private set; }
        public int ForwardCount { get; private set; }
        public int ViewCount { get; private set; }

        public MessageInteractionCounters(Message message, int forward, int view)
        {
            Message = message;
            ForwardCount = forward;
            ViewCount = view;
        }
    }

    public class ChartViewData
    {

        public bool isError;
        public String errorMessage;
        public long activeZoom;
        public bool viewShowed;
        public ChartData chartData;
        public ChartData childChartData;
        public String token;
        public String zoomToken;

        public readonly int graphType;
        public readonly String title;

        public bool loading;
        public bool isEmpty;
        public bool isLanguages;
        public bool useWeekFormat;

        public ChartViewData(String title, int grahType)
        {
            this.title = title;
            graphType = grahType;
        }

        public static ChartViewData create(StatisticalGraph graph, String title, int graphType)
        {
            if (graph == null || graph is StatisticalGraphError)
            {
                return null;
            }
            ChartViewData viewData = new ChartViewData(title, graphType);
            if (graph is StatisticalGraphData data)
            {
                String json = data.JsonData;
                try
                {
                    viewData.chartData = createChartData(JsonObject.Parse(json), graphType);
                    viewData.zoomToken = data.ZoomToken;
                    if (viewData.chartData == null || viewData.chartData.x == null || viewData.chartData.x.Length < 2)
                    {
                        viewData.isEmpty = true;
                    }
                    if (graphType == 4 && viewData.chartData != null && viewData.chartData.x != null && viewData.chartData.x.Length > 0)
                    {
                        long x = viewData.chartData.x[viewData.chartData.x.Length - 1];
                        viewData.childChartData = new StackLinearChartData(viewData.chartData, x);
                        viewData.activeZoom = x;
                    }
                }
                catch (Exception e)
                {
                    //e.printStackTrace();
                    return null;
                }
            }
            else if (graph is StatisticalGraphAsync async)
            {
                viewData.token = async.Token;
            }

            return viewData;
        }

        private static ChartData createChartData(JsonObject jsonObject, int graphType)
        {
            if (graphType == 0 || graphType == 5)
            {
                return new ChartData(jsonObject);
            }
            else if (graphType == 1 || graphType == 6)
            {
                return new DoubleLinearChartData(jsonObject);
            }
            else if (graphType == 2)
            {
                return new StackBarChartData(jsonObject);
            }
            else if (graphType == 4)
            {
                return new StackLinearChartData(jsonObject);
            }
            return null;
        }

        public async Task<bool> LoadAsync(IProtoService protoService, long chatId)
        {
            var graph = await protoService.SendAsync(new GetStatisticalGraph(chatId, token, 0)) as StatisticalGraph;
            var viewData = this;

            if (graph == null || graph is StatisticalGraphError)
            {
                return false;
            }
            else if (graph is StatisticalGraphData data)
            {
                String json = data.JsonData;
                try
                {
                    viewData.chartData = createChartData(JsonObject.Parse(json), graphType);
                    viewData.zoomToken = data.ZoomToken;
                    if (viewData.chartData == null || viewData.chartData.x == null || viewData.chartData.x.Length < 2)
                    {
                        viewData.isEmpty = true;
                    }
                    if (graphType == 4 && viewData.chartData != null && viewData.chartData.x != null && viewData.chartData.x.Length > 0)
                    {
                        long x = viewData.chartData.x[viewData.chartData.x.Length - 1];
                        viewData.childChartData = new StackLinearChartData(viewData.chartData, x);
                        viewData.activeZoom = x;
                    }

                    return true;
                }
                catch (Exception e)
                {
                    //e.printStackTrace();
                }
            }

            return false;
        }

        //public void load(int accountId, int classGuid, int dc, RecyclerListView recyclerListView, Adapter adapter, DiffUtilsCallback difCallback)
        //{
        //    if (!loading)
        //    {
        //        loading = true;
        //        TLRPC.TL_stats_loadAsyncGraph request = new TLRPC.TL_stats_loadAsyncGraph();
        //        request.token = token;
        //        int reqId = ConnectionsManager.getInstance(accountId).sendRequest(request, (response, error)-> {
        //            ChartData chartData = null;
        //            String zoomToken = null;
        //            if (error == null)
        //            {
        //                if (response instanceof TLRPC.TL_statsGraph) {
        //                    String json = ((TLRPC.TL_statsGraph)response).json.data;
        //                    try
        //                    {
        //                        chartData = createChartData(new JSONObject(json), graphType);
        //                        zoomToken = ((TLRPC.TL_statsGraph)response).zoom_token;
        //                        if (graphType == 4 && chartData.x != null && chartData.x.length > 0)
        //                        {
        //                            long x = chartData.x[chartData.x.length - 1];
        //                            childChartData = new StackLinearChartData(chartData, x);
        //                            activeZoom = x;
        //                        }
        //                    }
        //                    catch (JSONException e)
        //                    {
        //                        e.printStackTrace();
        //                    }
        //                }
        //                if (response instanceof TLRPC.TL_statsGraphError) {
        //                    isEmpty = false;
        //                    isError = true;
        //                    errorMessage = ((TLRPC.TL_statsGraphError)response).error;
        //                }
        //            }

        //            ChartData finalChartData = chartData;
        //            String finalZoomToken = zoomToken;
        //            AndroidUtilities.runOnUIThread(()-> {
        //                loading = false;
        //                this.chartData = finalChartData;
        //                this.zoomToken = finalZoomToken;

        //                int n = recyclerListView.getChildCount();
        //                boolean found = false;
        //                for (int i = 0; i < n; i++)
        //                {
        //                    View child = recyclerListView.getChildAt(i);
        //                    if (child instanceof ChartCell && ((ChartCell)child).data == this) {
        //                    ((ChartCell)child).updateData(this, true);
        //                    found = true;
        //                    break;
        //                }
        //            }
        //            if (!found)
        //            {
        //                difCallback.update();
        //            }
        //        });
        //    }, null, null, 0, dc, ConnectionsManager.ConnectionTypeGeneric, true);
        //    ConnectionsManager.getInstance(accountId).bindRequestToGuid(reqId, classGuid);
        //}
        //}
    }
}
