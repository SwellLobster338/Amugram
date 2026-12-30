using System;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Views.Popups;
using Windows.Storage;
using Windows.UI.Xaml;

namespace Amugram.Views
{
    public sealed partial class ChatView
    {
        private static readonly TimeSpan ModernTranslationActiveInterval = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan ModernTranslationIdleInterval = TimeSpan.FromSeconds(15);
        private DispatcherTimer _modernTranslationTimer;
        private bool _modernTranslationBusy;
        private bool _modernTranslationActive;
        private DateTimeOffset _modernTranslationRetry;
        private int _translationGeneration;

        private void StartModernTranslations()
        {
            _modernTranslationActive = true;
            RefreshModernTranslations();
        }
        private void RefreshModernTranslations()
        {
            var chat = ViewModel?.Chat;
            var enabled = _modernTranslationActive && chat != null && !(chat.Type is ChatTypeSecret)
                && !string.IsNullOrEmpty(ApplicationData.Current.LocalSettings.Values[ChatTranslationPopup.Key(ViewModel.ProtoService, chat.Id)] as string);
            if (!enabled)
            {
                _modernTranslationTimer?.Stop();
                _modernTranslationTimer = null;
                return;
            }
            if (_modernTranslationTimer != null) return;
            _modernTranslationTimer = new DispatcherTimer { Interval = ModernTranslationActiveInterval };
            _modernTranslationTimer.Tick += TranslateNextMessage;
            _modernTranslationTimer.Start();
        }
        private void StopModernTranslations()
        {
            _modernTranslationActive = false;
            ++_translationGeneration;
            _modernTranslationTimer?.Stop(); _modernTranslationTimer = null;
        }
        private void ResetModernTranslations()
        {
            ++_translationGeneration;
            _modernTranslationRetry = DateTimeOffset.MinValue;
            RefreshModernTranslations();
            foreach (var message in ViewModel.Items.ToArray()) ViewModel.SetMessageTranslation(message.Id, null, null, null);
        }
        private async void TranslateNextMessage(object sender, object args)
        {
            var vm = ViewModel;
            var chat = vm?.Chat;
            if (_modernTranslationBusy)
            {
                SetModernTranslationPolling(false);
                return;
            }
            if (chat == null || chat.Type is ChatTypeSecret) return;
            if (DateTimeOffset.UtcNow < _modernTranslationRetry)
            {
                SetModernTranslationPolling(false);
                return;
            }
            var key = ChatTranslationPopup.Key(vm.ProtoService, chat.Id);
            var language = ApplicationData.Current.LocalSettings.Values[key] as string;
            if (string.IsNullOrEmpty(language)) { RefreshModernTranslations(); return; }
            var message = vm.Items.Reverse().FirstOrDefault(x => !x.IsOutgoing && x.SendingState == null && x.SchedulingState == null
                && !string.IsNullOrWhiteSpace(x.Content.GetCaption()?.Text) && (x.TranslatedText == null || x.TranslationLanguage != language)
                && !(x.TranslationFailedLanguage == language && x.TranslationFailedSource == x.Content.GetCaption()?.Text && x.TranslationRetryAfter > DateTimeOffset.UtcNow));
            if (message == null)
            {
                SetModernTranslationPolling(false);
                return;
            }
            SetModernTranslationPolling(true);
            _modernTranslationBusy = true;
            var generation = _translationGeneration;
            var original = message.Content.GetCaption().Text;
            try
            {
                var targetId = message.Content is MessageAlbum album
                    ? album.Messages.FirstOrDefault(x => x.Content.GetCaption()?.Text == original)?.Id ?? message.Id : message.Id;
                var result = await vm.ProtoService.SendAsync(new TranslateMessageText(message.ChatId, targetId, language, ""));
                if (generation != _translationGeneration || !ReferenceEquals(vm, ViewModel) || vm.Chat?.Id != chat.Id
                    || (ApplicationData.Current.LocalSettings.Values[key] as string) != language) return;
                // A message may have been edited while TDLib was translating it.
                // Never attach an old translation or failure backoff to the new text.
                if (message.Content?.GetCaption()?.Text != original) return;
                if (result is FormattedText text) vm.SetMessageTranslation(message.Id, original, language, text);
                else
                {
                    message.TranslationFailedLanguage = language; message.TranslationFailedSource = original;
                    message.TranslationRetryAfter = DateTimeOffset.UtcNow.AddMinutes(5);
                    if (result is Error error && error.Code == 429) _modernTranslationRetry = DateTimeOffset.UtcNow.AddSeconds(60);
                }
            }
            catch
            {
                if (generation == _translationGeneration && ReferenceEquals(vm, ViewModel) && vm.Chat?.Id == chat.Id)
                    _modernTranslationRetry = DateTimeOffset.UtcNow.AddSeconds(15);
            }
            finally
            {
                _modernTranslationBusy = false;
                SetModernTranslationPolling(true);
            }
        }

        private void SetModernTranslationPolling(bool active)
        {
            if (_modernTranslationTimer != null)
                _modernTranslationTimer.Interval = active ? ModernTranslationActiveInterval : ModernTranslationIdleInterval;
        }
    }
}
