using System;
using System.Collections.Generic;
using Telegram.Td.Api;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls
{
    // Backported from ahorn42/UnigramMobile and kept intentionally small for W10M.
    public class MenuFlyoutReactionsBar : MenuFlyoutSeparator
    {
        private StackPanel Presenter;
        private IList<ReactionType> _reactions;
        private const double ButtonWidth = 40;
        private const double BarPadding = 8;
        private const double VisibleButtons = 5.5;

        public MenuFlyoutReactionsBar()
        {
            DefaultStyleKey = typeof(MenuFlyoutReactionsBar);
            MaxWidth = BarPadding + VisibleButtons * ButtonWidth;
        }

        public event EventHandler<ReactionType> ReactionSelected;

        public void SetReactions(IList<ReactionType> reactions)
        {
            _reactions = reactions;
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

            foreach (var item in _reactions)
            {
                if (!(item is ReactionTypeEmoji emoji)) continue;
                var button = new Button { Content = emoji.Emoji, Tag = item, AllowFocusOnInteraction = false, IsTabStop = false };
                button.Click += Reaction_Click;
                Presenter.Children.Add(button);
            }
        }

        private void Reaction_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is ReactionType reaction)
                ReactionSelected?.Invoke(this, reaction);
        }
    }
}
