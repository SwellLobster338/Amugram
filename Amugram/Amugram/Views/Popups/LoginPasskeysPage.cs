using System;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    internal sealed class LoginPasskeysPage : ModernFeaturePopup
    {
        private static string Label(string key) => Strings.Additional.Resource.GetString(key);

        internal LoginPasskeysPage(IProtoService service) : base(service, Label("LoginPasskeys"))
        {
            Opened += async (sender, args) =>
            {
                try { await LoadAsync(); }
                catch (Exception ex) { Status.Text = ex.Message; Status.Visibility = Visibility.Visible; }
            };
        }

        private async Task LoadAsync()
        {
            var keys = await Request(new GetLoginPasskeys()) as Passkeys;
            if (IsClosed || keys == null) return;
            while (Panel.Children.Count > 1) Panel.Children.RemoveAt(1);
            Status.Text = Label("PasskeyPlatformLimit");
            Status.Visibility = Visibility.Visible;
            foreach (var key in keys.PasskeysValue)
            {
                var text = key.Name + "\n" + DateTimeOffset.FromUnixTimeSeconds(key.AdditionDate).LocalDateTime.ToString("g");
                if (key.LastUsageDate != 0)
                    text += "\n" + Strings.Resources.LastSeen + ": " + DateTimeOffset.FromUnixTimeSeconds(key.LastUsageDate).LocalDateTime.ToString("g");
                Action(Symbol.Permissions, text, async () =>
                {
                    if (await Amugram.Controls.MessagePopup.ShowAsync(Label("PasskeyRemoveConfirm"), Title,
                        Strings.Resources.Delete, Strings.Resources.Cancel) != ContentDialogResult.Primary) return;
                    await Request(new RemoveLoginPasskey(key.Id));
                    await LoadAsync();
                });
            }
            if (keys.PasskeysValue.Count == 0)
                Panel.Children.Add(new TextBlock { Text = Label("PasskeyNone"), Margin = new Thickness(24, 16, 24, 16) });
        }
    }
}
