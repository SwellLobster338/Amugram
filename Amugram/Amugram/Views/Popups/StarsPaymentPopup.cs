using System;
using Telegram.Td.Api;
using Amugram.Services;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed class StarsPaymentPopup : ModernFeaturePopup
    {
        public StarsPaymentPopup(IProtoService service, long chatId, long messageId) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText333"))
        {
            Opened += async (s, e) =>
            {
                try
                {
                    var invoice = new InputInvoiceMessage(chatId, messageId);
                    var form = await Request(new GetPaymentForm(invoice, null)) as PaymentForm;
                    if (IsClosed) return;
                    if (!(form?.Type is PaymentFormTypeStars stars)) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText334"));
                    Panel.Children.Add(new TextBlock { Text = form.ProductInfo.Title + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText335") + stars.StarCount + " Stars", TextWrapping = Windows.UI.Xaml.TextWrapping.Wrap });
                    var consent = new CheckBox { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText336") + stars.StarCount + " Stars" }; Panel.Children.Add(consent);
                    Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText337"), async () =>
                    {
                        if (consent.IsChecked != true) return;
                        var result = await Request(new SendPaymentForm(invoice, form.Id, "", "", null, 0)) as PaymentResult;
                        if (result?.Success == true) { consent.IsChecked = false; consent.IsEnabled = false; Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText338"); }
                        else Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText339");
                    });
                }
                catch (Exception ex) { if (!IsClosed) Status.Text = ex.Message; }
            };
        }
    }
}
