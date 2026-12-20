// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0. Unigram 2738a528.
using System;
using Windows.Foundation;
using Windows.UI.Xaml.Controls;
namespace Amugram.Views.Desktop {
    public partial class DesktopBusinessRepliesPanel : Panel
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            var text1 = Children[0] as RichTextBlock;
            var more1 = Children[1];
            var text2 = Children[2];

            text1.Measure(availableSize);
            more1.Measure(availableSize);

            text2.Measure(new Size(Math.Max(0, availableSize.Width - more1.DesiredSize.Width), availableSize.Height));

            return new Size(availableSize.Width, text1.DesiredSize.Height * 2);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var text1 = Children[0] as RichTextBlock;
            var more1 = Children[1];
            var text2 = Children[2];

            text1.Arrange(new Rect(0, 0, text1.DesiredSize.Width, text1.DesiredSize.Height));
            text2.Arrange(new Rect(0, text1.DesiredSize.Height, text2.DesiredSize.Width, text2.DesiredSize.Height));

            if (text2.DesiredSize.Width > 0)
            {
                more1.Arrange(new Rect(text2.DesiredSize.Width, text1.DesiredSize.Height, more1.DesiredSize.Width, more1.DesiredSize.Height));
            }
            else if (text1.DesiredSize.Width < finalSize.Width - more1.DesiredSize.Width)
            {
                more1.Arrange(new Rect(text1.DesiredSize.Width, 0, more1.DesiredSize.Width, more1.DesiredSize.Height));
            }
            else
            {
                more1.Arrange(new Rect(-8, text1.DesiredSize.Height, more1.DesiredSize.Width, more1.DesiredSize.Height));
            }

            return finalSize;
        }
    }

}
