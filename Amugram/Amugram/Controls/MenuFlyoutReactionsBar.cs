using System;
using System.Collections.Generic;
using Telegram.Td.Api;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls
{
    // Backported from ahorn42/UnigramMobile and kept intentionally small for W10M.
    public class MenuFlyoutReactionsBar : MenuFlyoutSeparator
    {
        private StackPanel Presenter;
        private IList<ReactionType> _reactions;
        private IProtoService _protoService;
        private const double ButtonWidth = 40;
        private const double BarPadding = 8;
        private const double VisibleButtons = 5.5;

        public MenuFlyoutReactionsBar()
        {
            DefaultStyleKey = typeof(MenuFlyoutReactionsBar);
            MaxWidth = BarPadding + VisibleButtons * ButtonWidth;
        }

        public event EventHandler<ReactionType> ReactionSelected;

        public void SetReactions(IList<ReactionType> reactions, IProtoService protoService)
        {
            _reactions = reactions;
            _protoService = protoService;
            UpdateReactions();
        }

        protected override void OnApplyTemplate()
        {
            Presenter = GetTemplateChild(nameof(Presenter)) as StackPanel;
            UpdateReactions();
            base.OnApplyTemplate();
        }

        private void UpdateReactions()
        {
            if (Presenter == null) return;
            Presenter.Children.Clear();
            if (_reactions == null) return;

            var targets = new Dictionary<long, List<ContentControl>>();
            foreach (var item in _reactions)
            {
                object content;
                if (item is ReactionTypeEmoji emoji) content = emoji.Emoji;
                else if (item is ReactionTypeCustomEmoji custom && custom.CustomEmojiId != 0 && _protoService != null)
                {
                    var holder = CustomEmojiInlineHelper.CreatePlaceholder("★", 24);
                    content = holder;
                    if (!targets.TryGetValue(custom.CustomEmojiId, out var holders))
                        targets[custom.CustomEmojiId] = holders = new List<ContentControl>();
                    holders.Add(holder);
                }
                else continue;
                var button = new Button { Content = content, Tag = item, AllowFocusOnInteraction = false, IsTabStop = false };
                if (item is ReactionTypeCustomEmoji)
                    Windows.UI.Xaml.Automation.AutomationProperties.SetName(button, "★");
                button.Click += Reaction_Click;
                Presenter.Children.Add(button);
            }
            if (targets.Count > 0) CustomEmojiInlineHelper.LoadAsync(_protoService, targets, 24);
        }

        private void Reaction_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is ReactionType reaction)
                ReactionSelected?.Invoke(this, reaction);
        }
    }
}
