//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;

using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;

namespace Amugram.Controls
{
    public partial class DesktopSettingsExpander : ContentControl
    {
        private DesktopSettingsButton ActionButton;
        private Border PopupHost;
        private ContentPresenter PopupRoot;

        public DesktopSettingsExpander()
        {
            DefaultStyleKey = typeof(DesktopSettingsExpander);
        }

        protected override void OnApplyTemplate()
        {
            if (ActionButton != null) ActionButton.Click -= OnClick;
            ActionButton = GetTemplateChild(nameof(ActionButton)) as DesktopSettingsButton;
            ActionButton.Click += OnClick;
            ActionButton.ChevronGlyph = IsExpanded ? "\uEAF3" : "\uEA16";
            ActionButton.Radius = new CornerRadius(Radius.TopLeft, Radius.TopRight, IsExpanded ? 0 : Radius.BottomRight, IsExpanded ? 0 : Radius.BottomLeft);

            PopupHost = GetTemplateChild(nameof(PopupHost)) as Border;
            PopupRoot = GetTemplateChild(nameof(PopupRoot)) as ContentPresenter;
            PopupHost.BorderThickness = new Thickness(BorderThickness.Left, 0, BorderThickness.Right, BorderThickness.Bottom);
            PopupHost.CornerRadius = new CornerRadius(0, 0, Radius.BottomRight, Radius.BottomLeft);



            OnExpandedChanged(IsExpanded, IsExpanded);
            base.OnApplyTemplate();
        }

        private void OnClick(object sender, RoutedEventArgs e)
        {
            IsExpanded = !IsExpanded;
        }

        // Control.CornerRadius/Translation are newer than Mobile 15063.
        public CornerRadius Radius { get => (CornerRadius)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
        public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(nameof(Radius), typeof(CornerRadius), typeof(DesktopSettingsExpander), new PropertyMetadata(default(CornerRadius)));
        public event EventHandler ExpandedChanged;

        #region IsExpanded

        public bool IsExpanded
        {
            get { return (bool)GetValue(IsExpandedProperty); }
            set { SetValue(IsExpandedProperty, value); }
        }

        public static readonly DependencyProperty IsExpandedProperty =
            DependencyProperty.Register("IsExpanded", typeof(bool), typeof(DesktopSettingsExpander), new PropertyMetadata(false, OnExpandedChanged));

        private static void OnExpandedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((DesktopSettingsExpander)d).OnExpandedChanged((bool)e.NewValue, (bool)e.OldValue);
        }

        private bool _expanded;
        private int _tracker;

        private void OnExpandedChanged(bool newValue, bool oldValue)
        {
            if (ActionButton == null || PopupHost == null)
            {
                return;
            }

            if (newValue != oldValue)
            {
                VisualStateManager.GoToState(this, newValue ? "Expanded" : "Normal", false);
                ExpandedChanged?.Invoke(this, EventArgs.Empty);
            }

            // Pre-increment: the batch below compares this against _tracker to ignore its own
            // completion once a newer toggle has started. Post-increment never matches.
            var tracker = ++_tracker;

            _expanded = newValue;
            ActionButton.ChevronGlyph = IsExpanded ? "\uEAF3" : "\uEA16";
            ActionButton.Radius = new CornerRadius(Radius.TopLeft, Radius.TopRight, IsExpanded ? 0 : Radius.BottomRight, IsExpanded ? 0 : Radius.BottomLeft);

            PopupHost.BorderThickness = new Thickness(BorderThickness.Left, 0, BorderThickness.Right, BorderThickness.Bottom);
            PopupHost.CornerRadius = new CornerRadius(0, 0, Radius.BottomRight, Radius.BottomLeft);
            PopupHost.Height = newValue ? double.NaN : 0;
            PopupRoot.Margin = new Thickness(0, 0, 0, newValue ? 0 : -PopupRoot.ActualHeight);
            PopupRoot.Visibility = Visibility.Visible;

            if (newValue == oldValue)
            {
                PopupRoot.Visibility = newValue ? Visibility.Visible : Visibility.Collapsed;
                return;
            }
            var visual = ElementCompositionPreview.GetElementVisual(PopupRoot);
            visual.Clip = visual.Compositor.CreateInsetClip();

            var clip = visual.Compositor.CreateScalarKeyFrameAnimation();
            clip.InsertKeyFrame(1, newValue ? 0 : 44);
            clip.Duration = TimeSpan.FromMilliseconds(120);

            var offset = visual.Compositor.CreateScalarKeyFrameAnimation();
            offset.InsertKeyFrame(1, newValue ? 0 : -44);
            offset.Duration = TimeSpan.FromMilliseconds(120);

            var opacity = visual.Compositor.CreateScalarKeyFrameAnimation();
            opacity.InsertKeyFrame(1, newValue ? 1 : 0);
            opacity.Duration = TimeSpan.FromMilliseconds(120);

            var batch = visual.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                if (_tracker == tracker)
                {
                    PopupRoot.Visibility = _expanded
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                }
            };

            visual.Clip.StartAnimation("TopInset", clip);
            visual.StartAnimation("Offset.Y", offset);
            visual.StartAnimation("Opacity", opacity);

            batch.End();
        }

        #endregion

        #region Header

        public object Header
        {
            get { return (object)GetValue(HeaderProperty); }
            set { SetValue(HeaderProperty, value); }
        }

        public static readonly DependencyProperty HeaderProperty =
            DependencyProperty.Register("Header", typeof(object), typeof(DesktopSettingsExpander), new PropertyMetadata(null));

        #endregion

        #region Badge

        public object Badge
        {
            get => GetValue(BadgeProperty);
            set => SetValue(BadgeProperty, value);
        }

        public static readonly DependencyProperty BadgeProperty =
            DependencyProperty.Register("Badge", typeof(object), typeof(DesktopSettingsExpander), new PropertyMetadata(null));

        #endregion

        #region BadgeTemplate

        public DataTemplate BadgeTemplate
        {
            get => (DataTemplate)GetValue(BadgeTemplateProperty);
            set => SetValue(BadgeTemplateProperty, value);
        }

        public static readonly DependencyProperty BadgeTemplateProperty =
            DependencyProperty.Register("BadgeTemplate", typeof(DataTemplate), typeof(DesktopSettingsExpander), new PropertyMetadata(null));

        #endregion

        #region BadgeVisibility

        public Visibility BadgeVisibility
        {
            get => (Visibility)GetValue(BadgeVisibilityProperty);
            set => SetValue(BadgeVisibilityProperty, value);
        }

        public static readonly DependencyProperty BadgeVisibilityProperty =
            DependencyProperty.Register("BadgeVisibility", typeof(Visibility), typeof(DesktopSettingsExpander), new PropertyMetadata(Visibility.Visible));

        #endregion

        #region BadgeLabel

        public string BadgeLabel
        {
            get => (string)GetValue(BadgeLabelProperty);
            set => SetValue(BadgeLabelProperty, value);
        }

        public static readonly DependencyProperty BadgeLabelProperty =
            DependencyProperty.Register("BadgeLabel", typeof(string), typeof(DesktopSettingsExpander), new PropertyMetadata(null));

        #endregion

        #region Description

        public object Description
        {
            get { return (object)GetValue(DescriptionProperty); }
            set { SetValue(DescriptionProperty, value); }
        }

        public static readonly DependencyProperty DescriptionProperty =
            DependencyProperty.Register("Description", typeof(object), typeof(DesktopSettingsExpander), new PropertyMetadata(null));

        #endregion

        #region Glyph
        public string Glyph
        {
            get => (string)GetValue(GlyphProperty);
            set => SetValue(GlyphProperty, value);
        }

        public static readonly DependencyProperty GlyphProperty =
            DependencyProperty.Register("Glyph", typeof(string), typeof(DesktopSettingsExpander), new PropertyMetadata(null));
        #endregion

        #region IsGlyphVisible

        public DesktopSettingsGlyphVisibility IsGlyphVisible
        {
            get { return (DesktopSettingsGlyphVisibility)GetValue(IsGlyphVisibleProperty); }
            set { SetValue(IsGlyphVisibleProperty, value); }
        }

        public static readonly DependencyProperty IsGlyphVisibleProperty =
            DependencyProperty.Register("IsGlyphVisible", typeof(DesktopSettingsGlyphVisibility), typeof(DesktopSettingsExpander), new PropertyMetadata(DesktopSettingsGlyphVisibility.Auto));

        #endregion

        #region IsPremiumVisible

        public bool IsPremiumVisible
        {
            get { return (bool)GetValue(IsPremiumVisibleProperty); }
            set { SetValue(IsPremiumVisibleProperty, value); }
        }

        public static readonly DependencyProperty IsPremiumVisibleProperty =
            DependencyProperty.Register("IsPremiumVisible", typeof(bool), typeof(DesktopSettingsExpander), new PropertyMetadata(false));

        #endregion
    }
}
