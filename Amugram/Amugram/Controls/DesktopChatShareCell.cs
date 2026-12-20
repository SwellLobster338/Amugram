// ChatShareCell, Unigram 2738a528, GPL-3.0. Mobile photo/identity adapters.
using System;
using Amugram.Common;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;

namespace Amugram.Controls
{
    public sealed class DesktopChatShareCell : Control
    {
        private IProtoService _service;
        private Chat _chat;
        private ProfilePicture _photo;
        private RichTextBlock _title;
        private Rectangle _outline;
        private FrameworkElement _check;
        private TextBlock _glyph;
        private bool _selected;
        public DesktopChatShareCell() { DefaultStyleKey = typeof(DesktopChatShareCell); }
        public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(DesktopChatShareCell), new PropertyMetadata(null));
        public Brush SelectionStroke { get => (Brush)GetValue(SelectionStrokeProperty); set => SetValue(SelectionStrokeProperty, value); }
        public static readonly DependencyProperty SelectionStrokeProperty = DependencyProperty.Register(nameof(SelectionStroke), typeof(Brush), typeof(DesktopChatShareCell), new PropertyMetadata(null));
        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(DesktopChatShareCell), new PropertyMetadata(string.Empty, Changed));
        public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
        public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(DesktopChatShareCell), new PropertyMetadata(string.Empty, Changed));
        private static void Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((DesktopChatShareCell)sender).Bind();
        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _photo = GetTemplateChild("Photo") as ProfilePicture;
            _title = GetTemplateChild("TitleLabel") as RichTextBlock;
            _outline = GetTemplateChild("SelectionOutline") as Rectangle;
            _check = GetTemplateChild("SelectionBadge") as FrameworkElement;
            _glyph = GetTemplateChild("GlyphLabel") as TextBlock;
            Bind(); UpdateState(_selected, false, false);
        }
        public void UpdateChat(IProtoService service, Chat chat) { _service = service; _chat = chat; Bind(); }
        private void Bind()
        {
            if (_photo == null || _title == null) return;
            if (_chat != null && _service != null)
            {
                _photo.SetChat(_service, _chat, 36);
                CustomEmojiInlineHelper.UpdateNameStatus(_service, (object)_service.GetUser(_chat) ?? _chat, _title, _chat.Title, 14);
            }
            else
            {
                _photo.SetChat(null, null, 36);
                _title.Blocks.Clear();
                var paragraph = new Windows.UI.Xaml.Documents.Paragraph();
                paragraph.Inlines.Add(new Windows.UI.Xaml.Documents.Run { Text = Title ?? string.Empty });
                _title.Blocks.Add(paragraph);
            }
            if (_glyph != null) { _glyph.Text = Glyph; _glyph.Visibility = string.IsNullOrEmpty(Glyph) ? Visibility.Collapsed : Visibility.Visible; }
            _photo.Visibility = string.IsNullOrEmpty(Glyph) ? Visibility.Visible : Visibility.Collapsed;
        }
        public void UpdateState(bool selected, bool animate, bool multiple)
        {
            _selected = selected;
            if (_photo == null) return;
            _outline.Visibility = _check.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            // Same 28/36 source selection scale, without Composition Shapes
            // (unavailable on 15063). Native XAML keeps the circle touch-safe.
            _photo.RenderTransform = new ScaleTransform { CenterX = 18, CenterY = 18, ScaleX = selected ? 28d / 36 : 1, ScaleY = selected ? 28d / 36 : 1 };
        }
    }
}
