//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls
{
    public partial class DesktopSettingsFooter : Control
    {
        public DesktopSettingsFooter()
        {
            DefaultStyleKey = typeof(DesktopSettingsFooter);
        }

        #region Text

        public string Text
        {
            get { return (string)GetValue(TextProperty); }
            set { SetValue(TextProperty, value); }
        }

        public static readonly DependencyProperty TextProperty =
            DependencyProperty.Register("Text", typeof(string), typeof(DesktopSettingsFooter), new PropertyMetadata(string.Empty));

        #endregion

        #region TextAlignment

        public TextAlignment TextAlignment
        {
            get { return (TextAlignment)GetValue(TextAlignmentProperty); }
            set { SetValue(TextAlignmentProperty, value); }
        }

        public static readonly DependencyProperty TextAlignmentProperty =
            DependencyProperty.Register("TextAlignment", typeof(TextAlignment), typeof(DesktopSettingsFooter), new PropertyMetadata(TextAlignment.Left));

        #endregion

        #region TextStyle

        public Style TextStyle
        {
            get { return (Style)GetValue(TextStyleProperty); }
            set { SetValue(TextStyleProperty, value); }
        }

        public static readonly DependencyProperty TextStyleProperty =
            DependencyProperty.Register("TextStyle", typeof(Style), typeof(DesktopSettingsFooter), new PropertyMetadata(null));

        #endregion

        #region IsLink

        public bool IsLink
        {
            get { return (bool)GetValue(IsLinkProperty); }
            set { SetValue(IsLinkProperty, value); }
        }

        public static readonly DependencyProperty IsLinkProperty =
            DependencyProperty.Register("IsLink", typeof(bool), typeof(DesktopSettingsFooter), new PropertyMetadata(false));

        #endregion

        public event EventHandler<DesktopTextUrlClickEventArgs> Click;

        // Used by TextBlockHelper
        public bool OnClick(string url)
        {
            if (Click != null)
            {
                Click.Invoke(this, new DesktopTextUrlClickEventArgs(url));
                return true;
            }

            return false;
        }

        protected override AutomationPeer OnCreateAutomationPeer()
        {
            return new DesktopSettingsFooterAutomationPeer(this);
        }
    }

    public partial class DesktopSettingsFooterAutomationPeer : FrameworkElementAutomationPeer
    {
        private readonly DesktopSettingsFooter _owner;

        public DesktopSettingsFooterAutomationPeer(DesktopSettingsFooter owner)
            : base(owner)
        {
            _owner = owner;
        }

        protected override string GetClassNameCore()
        {
            return "TextBlock";
        }

        protected override string GetNameCore()
        {
            return _owner.Text;
        }

        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return AutomationControlType.Text;
        }
    }
}
