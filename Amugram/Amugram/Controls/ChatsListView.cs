using System.Collections.Generic;
using System;
using System.Diagnostics;
using Amugram.Common;
using Telegram.Td.Api;
using Amugram.Controls.Cells;
using Amugram.Services;
using Amugram.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls
{
    public class ChatsListView : SelectListView
    {
        public ChatList DisplayedChatList { get; set; }

        public ChatsViewModel ViewModel => DataContext as ChatsViewModel;

        public MasterDetailState _viewState;
#if DEBUG || AMUGRAM_DIAGNOSTICS
        private int _startupPhase0Rows;
        private long _startupPhase0TotalTicks;
        private long _startupPhase0MaxTicks;
        private int _startupPhase2Rows;
        private long _startupPhase2TotalTicks;
        private long _startupPhase2MaxTicks;
        private bool _startupFirstPhase0Logged;
        private bool _startupFirstPhase0CompletedLogged;
        private bool _startupFirstPhase2Logged;
        private bool _startupFirstRowRenderLogged;
#endif
        private bool _startupFirstChatNotificationRaised;

        // Raised synchronously from phase 0, before the first chat row is
        // populated. MainPage uses it to give that row a frame before allowing
        // ItemsStackPanel to realize the rest of the initial viewport.
        public event EventHandler StartupFirstChatRowPopulating;

        public ChatsListView()
        {
            ContainerContentChanging += OnContainerContentChanging;
            RegisterPropertyChangedCallback(SelectionModeProperty, OnSelectionModeChanged);
            SizeChanged += OnListSizeChanged;
        }

        public static readonly DependencyProperty RowWidthProperty =
            DependencyProperty.Register(nameof(RowWidth), typeof(double), typeof(ChatsListView),
                new PropertyMetadata(double.NaN));

        public double RowWidth => (double)GetValue(RowWidthProperty);

        private void OnListSizeChanged(object sender, SizeChangedEventArgs e)
        {
            // ItemsStackPanel can measure rows wider than its viewport. Keep
            // long previews from moving the date and badges off-screen.
            SetValue(RowWidthProperty, e.NewSize.Width > 0 ? e.NewSize.Width : double.NaN);
        }

        #region Selection

        public ListViewSelectionMode SelectionMode2
        {
            get { return (ListViewSelectionMode)GetValue(SelectionMode2Property); }
            set { SetValue(SelectionMode2Property, value); }
        }

        public static readonly DependencyProperty SelectionMode2Property =
            DependencyProperty.Register("SelectionMode2", typeof(ListViewSelectionMode), typeof(ChatsListView), new PropertyMetadata(ListViewSelectionMode.None, OnSelectionModeChanged));

        private static void OnSelectionModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((ChatsListView)d).OnSelectionModeChanged((ListViewSelectionMode)e.NewValue, (ListViewSelectionMode)e.OldValue);
        }

        private void OnSelectionModeChanged(ListViewSelectionMode newValue, ListViewSelectionMode oldValue)
        {
            var panel = ItemsPanelRoot as ItemsStackPanel;
            if (panel == null)
            {
                return;
            }

            for (int i = panel.FirstCacheIndex; i <= panel.LastCacheIndex; i++)
            {
                var container = ContainerFromIndex(i) as ListViewItem;
                if (container == null)
                {
                    continue;
                }

                var content = container.ContentTemplateRoot as ChatCell;
                if (content != null)
                {
                    var item = ItemFromContainer(container);
                    content.UpdateViewState(item as Chat, SelectedItem2 == item && SelectionMode2 == ListViewSelectionMode.Single, _viewState == MasterDetailState.Compact, ViewModel.Settings.UseThreeLinesLayout);
                    content.SetSelectionMode(newValue, true);
                }
            }

            //if (newValue != oldValue)
            //{
            //    ViewModel.SelectedItems.Clear();
            //}
        }

        public object SelectedItem2
        {
            get { return (object)GetValue(SelectedItem2Property); }
            set { SetValue(SelectedItem2Property, value); }
        }

        public static readonly DependencyProperty SelectedItem2Property =
            DependencyProperty.Register("SelectedItem2", typeof(object), typeof(ChatsListView), new PropertyMetadata(ListViewSelectionMode.None, OnSelectedItemChanged));

        private static void OnSelectedItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((ChatsListView)d).OnSelectedItemChanged((object)e.NewValue, (object)e.OldValue);
        }

        private void OnSelectedItemChanged(object newValue, object oldValue)
        {
            var panel = ItemsPanelRoot as ItemsStackPanel;
            if (panel == null)
            {
                return;
            }

            for (int i = panel.FirstCacheIndex; i <= panel.LastCacheIndex; i++)
            {
                var container = ContainerFromIndex(i) as ListViewItem;
                if (container == null)
                {
                    continue;
                }

                var content = container.ContentTemplateRoot as ChatCell;
                if (content != null)
                {
                    var item = ItemFromContainer(container);
                    content.UpdateViewState(item as Chat, SelectedItem2 == item && SelectionMode2 == ListViewSelectionMode.Single, _viewState == MasterDetailState.Compact, ViewModel.Settings.UseThreeLinesLayout);
                    content.SetSelectionMode(SelectionMode2, false);
                }
            }

            //if (newValue != oldValue)
            //{
            //    ViewModel.SelectedItems.Clear();
            //}
        }

        public void SetSelectedItems(IList<Chat> chats)
        {
            var panel = ItemsPanelRoot as ItemsStackPanel;
            if (panel == null)
            {
                return;
            }

            for (int i = panel.FirstCacheIndex; i <= panel.LastCacheIndex; i++)
            {
                var container = ContainerFromIndex(i) as ListViewItem;
                if (container == null)
                {
                    continue;
                }

                var content = container.ContentTemplateRoot as ChatCell;
                if (content != null)
                {
                    content.SetSelectionMode(SelectionMode2, false);
                }
            }
        }

        #endregion

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                // Invalidate a pending phase-2 callback when this container is
                // recycled. The Tag is also used by the row context menu.
                args.ItemContainer.Tag = null;
                return;
            }

            var content = args.ItemContainer.ContentTemplateRoot as ChatCell;
            var chat = args.Item as Chat;
            if (chat == null)
            {
                if (args.Phase == 0)
                {
                    args.ItemContainer.Tag = args.Item;
                }
                return;
            }

            if (content == null)
            {
                return;
            }

            if (args.Phase == 0)
            {
                if (!_startupFirstChatNotificationRaised)
                {
                    _startupFirstChatNotificationRaised = true;
                    StartupFirstChatRowPopulating?.Invoke(this, EventArgs.Empty);
                    StartupFirstChatRowPopulating = null;
                }

#if DEBUG || AMUGRAM_DIAGNOSTICS
                if (!_startupFirstPhase0Logged)
                {
                    _startupFirstPhase0Logged = true;
                    StartupDiagnostics.Trace("chatlist.phase0.first.begin");
                }
#endif

#if DEBUG || AMUGRAM_DIAGNOSTICS
                var measureStartupRows = _startupPhase0Rows < 11;
                var updateStart = measureStartupRows ? Stopwatch.GetTimestamp() : 0;
#endif
                if (content.GetBindingExpression(WidthProperty) == null)
                {
                    content.SetBinding(WidthProperty, new Binding
                    {
                        Source = this,
                        Path = new PropertyPath(nameof(RowWidth))
                    });
                }

                args.ItemContainer.Tag = chat;
                // Show the useful, cheap parts of the row immediately. Rich
                // previews, forum topics and custom emoji composition are
                // finished in phase 2, after the list has had a chance to lay
                // out and accept input.
                content.UpdateService(ViewModel.ProtoService, ViewModel);
                content.UpdateChatFast(ViewModel.ProtoService, ViewModel, chat, DisplayedChatList ?? ViewModel.Items.ChatList);
                content.UpdateViewState(chat, SelectedItem2 == chat && SelectionMode2 == ListViewSelectionMode.Single, _viewState == MasterDetailState.Compact, ViewModel.Settings.UseThreeLinesLayout, false);
                content.SetSelectionMode(SelectionMode2, false);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                if (!_startupFirstPhase0CompletedLogged)
                {
                    _startupFirstPhase0CompletedLogged = true;
                    StartupDiagnostics.Trace("chatlist.phase0.first.end");

                    // Phase 0 confirms the row has data, but it runs before the
                    // compositor presents that row. Capture the next rendered
                    // frame to distinguish data readiness from visible startup.
                    if (!_startupFirstRowRenderLogged)
                    {
                        EventHandler<object> firstRowRendered = null;
                        firstRowRendered = (renderSender, renderArgs) =>
                        {
                            CompositionTarget.Rendering -= firstRowRendered;
                            _startupFirstRowRenderLogged = true;
                            StartupDiagnostics.Trace("chatlist.firstRow.rendering");
                        };
                        CompositionTarget.Rendering += firstRowRendered;
                    }
                }
                if (measureStartupRows)
                {
                    var elapsed = Stopwatch.GetTimestamp() - updateStart;
                    _startupPhase0Rows++;
                    _startupPhase0TotalTicks += elapsed;
                    _startupPhase0MaxTicks = Math.Max(_startupPhase0MaxTicks, elapsed);
                    if (_startupPhase0Rows == 11)
                    {
                        StartupDiagnostics.Trace("chatlist.phase0.first11.totalMs="
                            + (_startupPhase0TotalTicks * 1000 / Stopwatch.Frequency)
                            + ",maxMs=" + (_startupPhase0MaxTicks * 1000 / Stopwatch.Frequency));
                    }
                }
#endif
                args.RegisterUpdateCallback(2, OnContainerContentChanging);
                args.Handled = true;
                return;
            }

            // A recycled ListViewItem may have another phase-2 callback queued.
            // Never let that callback paint the old chat over its new owner.
            if (args.Phase == 2 && ReferenceEquals(args.ItemContainer.Tag, chat))
            {
#if DEBUG || AMUGRAM_DIAGNOSTICS
                if (!_startupFirstPhase2Logged)
                {
                    _startupFirstPhase2Logged = true;
                    StartupDiagnostics.Trace("chatlist.phase2.first.begin");
                }

                var measureStartupRows = _startupPhase2Rows < 11;
                var updateStart = measureStartupRows ? Stopwatch.GetTimestamp() : 0;
#endif
                content.UpdateService(ViewModel.ProtoService, ViewModel);
                content.UpdateChat(ViewModel.ProtoService, ViewModel, chat, DisplayedChatList ?? ViewModel.Items.ChatList);
                content.UpdateViewState(chat, SelectedItem2 == chat && SelectionMode2 == ListViewSelectionMode.Single, _viewState == MasterDetailState.Compact, ViewModel.Settings.UseThreeLinesLayout, false);
                content.SetSelectionMode(SelectionMode2, false);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                if (measureStartupRows)
                {
                    var elapsed = Stopwatch.GetTimestamp() - updateStart;
                    _startupPhase2Rows++;
                    _startupPhase2TotalTicks += elapsed;
                    _startupPhase2MaxTicks = Math.Max(_startupPhase2MaxTicks, elapsed);
                    if (_startupPhase2Rows == 11)
                    {
                        StartupDiagnostics.Trace("chatlist.phase2.first11.totalMs="
                            + (_startupPhase2TotalTicks * 1000 / Stopwatch.Frequency)
                            + ",maxMs=" + (_startupPhase2MaxTicks * 1000 / Stopwatch.Frequency));
                    }
                }
#endif
            }

            args.Handled = true;
        }

        private void OnSelectionModeChanged(DependencyObject sender, DependencyProperty dp)
        {
            UpdateVisibleChats();
        }

        public void UpdateViewState(MasterDetailState state)
        {
            _viewState = state;
            UpdateVisibleChats();
        }

        private void UpdateVisibleChats()
        {
            var panel = ItemsPanelRoot as ItemsStackPanel;
            if (panel == null)
            {
                return;
            }

            for (int i = panel.FirstCacheIndex; i <= panel.LastCacheIndex; i++)
            {
                var container = ContainerFromIndex(i) as ListViewItem;
                if (container == null)
                {
                    continue;
                }

                var content = container.ContentTemplateRoot as ChatCell;
                if (content != null)
                {
                    var item = ItemFromContainer(container);
                    content.UpdateViewState(item as Chat, SelectedItem2 == item && SelectionMode2 == ListViewSelectionMode.Single, _viewState == MasterDetailState.Compact, ViewModel.Settings.UseThreeLinesLayout);
                }
            }
        }

        protected override DependencyObject GetContainerForItemOverride()
        {
            return new ChatsListViewItem(this);
        }
    }

    public class ChatsListViewItem : ListViewItem
    {
        private ChatsListView _list;

        public ChatsListViewItem()
        {

        }

        protected override AutomationPeer OnCreateAutomationPeer()
        {
            return new ChatsListViewItemAutomationPeer(this);
        }

        public ChatsListViewItem(ChatsListView list)
        {
            _list = list;
            //RegisterPropertyChangedCallback(IsSelectedProperty, OnSelectedChanged);
        }

        private void OnSelectedChanged(DependencyObject sender, DependencyProperty dp)
        {
            var content = ContentTemplateRoot as ChatCell;
            if (content != null)
            {
                content.UpdateViewState(_list.ItemFromContainer(this) as Chat, this.IsSelected && _list.SelectionMode == ListViewSelectionMode.Single, _list._viewState == MasterDetailState.Compact, SettingsService.Current.UseThreeLinesLayout);
            }
        }
    }

    public class ChatsListViewItemAutomationPeer : ListViewItemAutomationPeer
    {
        private ChatsListViewItem _owner;

        public ChatsListViewItemAutomationPeer(ChatsListViewItem owner)
            : base(owner)
        {
            _owner = owner;
        }

        protected override string GetNameCore()
        {
            if (_owner.ContentTemplateRoot is ChatCell cell)
            {
                return cell.GetAutomationName() ?? base.GetNameCore();
            }

            return base.GetNameCore();
        }
    }
}
