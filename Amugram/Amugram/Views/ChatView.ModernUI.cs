using System;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Views.Popups;
using Windows.Storage;
using Windows.UI.Xaml;

namespace Amugram.Views
{
    public sealed partial class ChatView
    {
        private bool CanUsePremiumComposerFeatures()
        {
            var service = ViewModel?.ProtoService;
            var userId = service?.Options?.MyId ?? 0;
            return userId != 0 && service.GetUser(userId)?.IsPremium == true;
        }

        private void UpdateModernChatTools()
        {
            if (ViewModel?.ProtoService == null) return;
            var chat = ViewModel?.Chat;
            RefreshModernTranslations();
            var price = PaidMessageHelper.Price(ViewModel.ProtoService, chat);
            ModernPaidMessageNotice.Visibility = price > 0 ? Visibility.Visible : Visibility.Collapsed;
            ModernPaidMessageNotice.Text = price > 0 ? "★ " + price + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText470") : string.Empty;
            if (price > 0) TextField.PlaceholderText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText471") + price + " Stars";
            else if (TextField.PlaceholderText?.StartsWith(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText471"), StringComparison.Ordinal) == true) TextField.PlaceholderText = Strings.Resources.TypeMessage;
        }

        private async Task ShowModernPopup(Func<ModernFeaturePopup> create)
        {
            try { await create().ShowQueuedAsync(ViewModel.NavigationService); }
            catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText472"), Strings.Resources.OK); }
        }
        private async Task ShowModernPopup(Func<ContentPopup> create)
        {
            try { await MessageDialogExtensions.ShowQueuedAsync(create()); }
            catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK); }
        }
        private async void ModernTranslation_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat == null || chat.Type is ChatTypeSecret) return;
            await ShowModernPopup(() => new ChatTranslationPopup(ViewModel.ProtoService, chat.Id, ResetModernTranslations));
            UpdateModernChatTools();
        }
        private async void ModernChecklist_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat == null || chat.Type is ChatTypeSecret) return;
            var me = await ViewModel.ProtoService.SendAsync(new GetMe()) as User;
            if (ViewModel.Chat?.Id != chat.Id) return;
            if (me?.IsPremium != true)
            {
                await MessagePopup.ShowAsync(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText473"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText474"), Strings.Resources.OK);
                return;
            }
            await ShowModernPopup(() => new ChecklistPopup(ViewModel.ProtoService, ViewModel.SendChecklistAsync));
        }
        private async void ModernGift_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat != null) await ShowModernPopup(() => new SendGiftPopup(ViewModel.ProtoService, chat.Id));
        }
        private async void ModernQuickReplies_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat != null && CanUsePremiumComposerFeatures()) await ShowModernPopup(() => new ModernListsPopup(ViewModel.ProtoService, ModernListKind.QuickReplies, chat.Id));
        }
    }
}
