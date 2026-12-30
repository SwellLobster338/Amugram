using System;
using System.Threading;
using System.Threading.Tasks;
using Amugram.Common;
using Telegram.Td.Api;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Services
{
    internal static class MiniAppStarsCheckout
    {
        private static int _active;

        // Called on the UI thread. A submitted payment is never retried here.
        internal static async Task<string> ShowAsync(IProtoService service, string slug, CancellationToken cancellation = default(CancellationToken))
        {
            if (service == null || string.IsNullOrWhiteSpace(slug) || slug.Length > 256) return "failed";
            if (cancellation.IsCancellationRequested) return "cancelled";
            if (Interlocked.CompareExchange(ref _active, 1, 0) != 0) return "failed";
            bool submitted = false;
            try
            {
                var invoice = new InputInvoiceName(slug);
                var form = await service.SendAsync(new GetPaymentForm(invoice, null)) as PaymentForm;
                if (cancellation.IsCancellationRequested) return "cancelled";
                if (!(form?.Type is PaymentFormTypeStars stars) || stars.StarCount <= 0) return "failed";

                var locale = LocaleService.Current;
                var bot = service.GetUser(form.SellerBotUserId);
                var botName = bot?.GetFullName() ?? form.SellerBotUserId.ToString();
                var dialog = new ContentDialog
                {
                    Title = locale.GetString("Additional.BackportText337"),
                    Content = new TextBlock
                    {
                        Text = form.ProductInfo?.Title + "\n" + botName + "\n" +
                            locale.GetString("Additional.BackportText335") + stars.StarCount + " Stars",
                        TextWrapping = TextWrapping.Wrap
                    },
                    PrimaryButtonText = locale.GetString("Additional.BackportText337"),
                    CloseButtonText = Strings.Resources.Cancel
                };
                var dispatcher = Window.Current?.Dispatcher;
                using (cancellation.Register(() =>
                {
                    if (dispatcher != null)
                        _ = dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => dialog.Hide());
                }))
                {
                    if (cancellation.IsCancellationRequested) return "cancelled";
                    var choice = await dialog.ShowAsync();
                    if (choice != ContentDialogResult.Primary || cancellation.IsCancellationRequested) return "cancelled";
                }

                submitted = true;
                var result = await service.SendAsync(new SendPaymentForm(invoice, form.Id, "", "", null, 0)) as PaymentResult;
                return result?.Success == true ? "paid" : "failed";
            }
            catch (Exception)
            {
                return !submitted && cancellation.IsCancellationRequested ? "cancelled" : "failed";
            }
            finally { Interlocked.Exchange(ref _active, 0); }
        }
    }
}
