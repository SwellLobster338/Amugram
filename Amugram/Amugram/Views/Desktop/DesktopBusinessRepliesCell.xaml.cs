// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0. Unigram 2738a528.
using System;
using System.Collections.Generic;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopBusinessRepliesCell : Grid
    {
        public DesktopBusinessRepliesCell() { InitializeComponent(); }
        public void UpdateContent(IProtoService service, QuickReplyShortcut shortcut)
        {
            var me = service.GetUser(service.Options.MyId);
            Photo.Source = me == null ? null : PlaceholderHelper.GetUser(service, me, 36);
            FromLabel.Text = "/" + shortcut.Name + " ";
            BriefLabel.Inlines.Clear(); MinithumbnailPanel.Visibility = Visibility.Collapsed;
            var content = shortcut.FirstMessage?.Content;
            var text = content is MessageText message ? message.Text : content is MessagePhoto photo ? photo.Caption : content is MessageVideo video ? video.Caption : null;
            if (text == null || string.IsNullOrEmpty(text.Text)) text = ModernMessageHelper.Text(content == null ? string.Empty : ModernMessageHelper.Summary(content));
            AddPreview(service, BriefLabel.Inlines, text);
            More.Text = shortcut.MessageCount > 1 ? Locale.Declension("Desktop.BusinessRepliesMore", shortcut.MessageCount - 1) : string.Empty;
            if (More.Parent is FrameworkElement morePanel) morePanel.Visibility = shortcut.MessageCount > 1 ? Visibility.Visible : Visibility.Collapsed;
        }
        internal static void AddPreview(IProtoService service, InlineCollection output, FormattedText formatted)
        {
            var value = formatted.Text ?? string.Empty; int previous = 0;
            var targets = new Dictionary<long, List<ContentControl>>();
            foreach (var entity in (formatted.Entities ?? new TextEntity[0]).Where(x => x?.Type is TextEntityTypeCustomEmoji).OrderBy(x => x.Offset))
            {
                if (entity.Offset < previous || entity.Length <= 0 || entity.Offset > value.Length || entity.Length > value.Length - entity.Offset) continue;
                var end = entity.Offset + entity.Length;
                if (entity.Offset > 0 && entity.Offset < value.Length && char.IsLowSurrogate(value[entity.Offset]) || end < value.Length && char.IsLowSurrogate(value[end])) continue;
                if (entity.Offset > previous) output.Add(new Run { Text = value.Substring(previous, entity.Offset - previous) });
                var id = ((TextEntityTypeCustomEmoji)entity.Type).CustomEmojiId;
                var holder = CustomEmojiInlineHelper.CreateInlinePlaceholder(16, value.Substring(entity.Offset, entity.Length));
                output.Add(new InlineUIContainer { Child = holder });
                if (!targets.TryGetValue(id, out var list)) targets[id] = list = new List<ContentControl>();
                list.Add(holder); previous = end;
            }
            if (previous < value.Length) output.Add(new Run { Text = value.Substring(previous) });
            if (targets.Count > 0) CustomEmojiInlineHelper.LoadAsync(service, targets, 16, false);
        }
    }
}
