using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    internal static class ForwardTopicPicker
    {
        internal sealed class Selection { internal bool Canceled; internal MessageTopic Topic; }

        internal static async Task<Selection> PickAsync(IProtoService service, Chat chat)
        {
            var group = service.GetSupergroup(chat);
            if (group == null && chat.Type is ChatTypeSupergroup supergroup)
            {
                var response = await service.SendAsync(new GetSupergroup(supergroup.SupergroupId));
                if (response is Error error) throw new InvalidOperationException(error.Message);
                group = response as Supergroup;
                if (group == null) throw new InvalidOperationException(Strings.Resources.UnknownError);
            }
            if (group?.IsForum != true) return new Selection();
            var picker = new ContentPopup { Title = chat.Title, PrimaryButtonText = Strings.Resources.Send,
                SecondaryButtonText = Strings.Resources.Cancel, IsPrimaryButtonEnabled = false };
            var panel = new StackPanel();
            var search = new TextBox { PlaceholderText = Strings.Additional.Resource.GetString("ForwardChooseTopic") };
            var list = new ListView { SelectionMode = ListViewSelectionMode.Single, MaxHeight = 360,
                DisplayMemberPath = "Name", MinHeight = 100 };
            var more = new Button { Content = Strings.Additional.Resource.GetString("ForwardMoreTopics"),
                HorizontalAlignment = HorizontalAlignment.Stretch };
            var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
            panel.Children.Add(search); panel.Children.Add(list); panel.Children.Add(more); panel.Children.Add(status);
            picker.Content = panel;
            list.SelectionChanged += (s, e) => picker.IsPrimaryButtonEnabled = list.SelectedItem is ForumTopicInfo;
            int date = 0, topicOffset = 0, generation = 0;
            long messageOffset = 0;
            bool loading = false, closed = false;
            var seen = new HashSet<int>();
            Func<bool, Task> load = async reset =>
            {
                if (loading || closed) return;
                loading = true; more.IsEnabled = false;
                int request = generation;
                if (reset) { date = 0; topicOffset = 0; messageOffset = 0; seen.Clear(); list.Items.Clear(); }
                try
                {
                    var response = await service.SendAsync(new GetForumTopics(chat.Id, search.Text ?? string.Empty, 0, false, false, date, messageOffset, topicOffset, 50));
                    if (closed || request != generation) return;
                    if (response is Error error) throw new InvalidOperationException(error.Message);
                    if (!(response is ForumTopics topics)) return;
                    foreach (var topic in topics.Topics)
                        if (topic?.Info != null && seen.Add(topic.Info.ForumTopicId)) list.Items.Add(topic.Info);
                    bool advanced = topics.NextOffsetDate != date || topics.NextOffsetMessageId != messageOffset || topics.NextOffsetForumTopicId != topicOffset;
                    date = topics.NextOffsetDate; messageOffset = topics.NextOffsetMessageId; topicOffset = topics.NextOffsetForumTopicId;
                    more.Visibility = advanced && topics.Topics.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                    status.Text = list.Items.Count == 0 ? Strings.Resources.NoResult : string.Empty;
                }
                catch (Exception ex) { status.Text = ex.Message; more.Visibility = Visibility.Visible; }
                finally { loading = false; if (!closed) more.IsEnabled = true; }
            };
            more.Click += async (s, e) => await load(false);
            var debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            search.TextChanged += (s, e) => { generation++; debounce.Stop(); debounce.Start(); };
            debounce.Tick += async (s, e) => { if (loading) return; debounce.Stop(); await load(true); };
            picker.Opened += async (s, e) => await load(true);
            picker.Closed += (s, e) => { closed = true; generation++; debounce.Stop(); };
            var result = await picker.ShowQueuedAsync();
            if (result != ContentDialogResult.Primary || !(list.SelectedItem is ForumTopicInfo selected))
                return new Selection { Canceled = true };
            return new Selection { Topic = new MessageTopicForum(selected.ForumTopicId) };
        }
    }
}
