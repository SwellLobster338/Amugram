using Amugram.Common;
using Amugram.Converters;
using Amugram.Services;
using Amugram.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Automation;

namespace Amugram.Controls.Cells
{
    public sealed partial class CallCell : StackPanel
    {
        private TLCallGroup _call;

        public CallCell()
        {
            InitializeComponent();
        }

        public void UpdateCall(IProtoService protoService, TLCallGroup call)
        {
            _call = call;

            var displayName = ConvertCount(call);
            EmojiFontFallback.ApplySelectedEmoji(DisplayLabel, displayName);
            DateLabel.Text = BindConvert.Current.DateExtended(call.Message.Date);
            TypeLabel.Text = call.DisplayType;

            AutomationProperties.SetName(CallRowRoot, string.Join(", ", new[]
            {
                displayName,
                TypeLabel.Text,
                DateLabel.Text
            }));

            Photo.Source = PlaceholderHelper.GetUser(protoService, call.Peer, 48);

            VisualStateManager.GoToState(LayoutRoot, call.IsFailed ? "Missed" : "Default", false);
        }

        private string ConvertCount(TLCallGroup call)
        {
            var title = call.Peer.GetFullName();
            if (call.Items.Count > 1)
            {
                return $"{title} ({call.Items.Count})";
            }

            return title;
        }

        private void ToolTip_Opened(object sender, RoutedEventArgs e)
        {
            var tooltip = sender as ToolTip;
            if (tooltip != null && _call != null)
            {
                var date = BindConvert.Current.DateTime(_call.Message.Date);
                var text = $"{BindConvert.Current.LongDate.Format(date)} {BindConvert.Current.LongTime.Format(date)}";

                tooltip.Content = text;
            }
        }
    }
}
