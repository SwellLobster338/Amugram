using System;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed class SpeechRecognitionPopup : ModernFeaturePopup
    {
        private readonly TextBlock _text;
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private readonly long _chatId;
        private readonly long _messageId;
        private bool _loading;
        private int _polls;
        public SpeechRecognitionPopup(IProtoService service, long chatId, long messageId, bool contentProtected) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText329"))
        {
            _chatId = chatId; _messageId = messageId;
            _text = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = !contentProtected }; Panel.Children.Add(_text);
            Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText330"), async () => { await Request(new RecognizeSpeech(chatId, messageId)); _polls = 0; _timer.Start(); await RefreshAsync(); });
            _timer.Tick += async (s, e) => await RefreshAsync();
            Closed += (s, e) => _timer.Stop();
            Opened += async (s, e) =>
            {
                try { await Request(new RecognizeSpeech(chatId, messageId)); _timer.Start(); await RefreshAsync(); }
                catch (Exception ex) { if (!IsClosed) Status.Text = ex.Message; }
            };
        }
        private async Task RefreshAsync()
        {
            if (_loading || IsClosed) return;
            _loading = true;
            try
            {
                var message = await Request(new GetMessage(_chatId, _messageId)) as Message;
                if (IsClosed) return;
                var result = message?.Content is MessageVoiceNote voice ? voice.VoiceNote.SpeechRecognitionResult
                    : (message?.Content as MessageVideoNote)?.VideoNote.SpeechRecognitionResult;
                if (result is SpeechRecognitionResultText text) { _text.Text = text.Text; Status.Text = ""; _timer.Stop(); }
                else if (result is SpeechRecognitionResultError error) { Status.Text = error.Error.Message; _timer.Stop(); }
                else { _text.Text = (result as SpeechRecognitionResultPending)?.PartialText ?? ""; Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText331"); }
                if (++_polls >= 60) { _timer.Stop(); Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText332"); }
            }
            catch (Exception ex) { _timer.Stop(); if (!IsClosed) Status.Text = ex.Message; }
            finally { _loading = false; }
        }
    }
}
