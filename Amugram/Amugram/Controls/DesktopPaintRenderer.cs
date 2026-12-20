//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using System;
using System.Collections.Generic;
using System.Numerics;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;
namespace Amugram.Controls.DesktopMedia {
    public sealed partial class PaintTextVisual : IDisposable
    {
        private readonly string _text;
        private readonly float _size;
        private readonly PaintTextAlignment _alignment;
        private readonly PaintTextFont _font;

        public PaintTextVisual(string text, float size, PaintTextAlignment alignment, PaintTextFont font, CanvasTextLayout layout, CanvasGeometry frame, Rect bounds)
        {
            _text = text;
            _size = size;
            _alignment = alignment;
            _font = font;

            Layout = layout;
            Frame = frame;
            Bounds = bounds;
        }

        public CanvasTextLayout Layout { get; }

        /// <summary>
        /// The background behind the lines, or null when there is no text to put one behind.
        /// </summary>
        public CanvasGeometry Frame { get; }

        /// <summary>
        /// What the object covers, in the renderer's units.
        /// </summary>
        public Rect Bounds { get; }

        public bool Matches(PaintEntity entity, string placeholder)
        {
            return _text == PaintEntityRenderer.GetDisplayText(entity, placeholder)
                && _size == entity.TextSize
                && _alignment == entity.Alignment
                && _font == entity.Font;
        }

        public void Dispose()
        {
            Layout.Dispose();
            Frame?.Dispose();
        }
    }

    /// <summary>
    /// Draws text objects, for the editor and for the sent photo alike.
    /// </summary>
    public static class PaintEntityRenderer
    {
        /// <summary>
        /// Text is laid out in a fixed space this many units across the upright image, so it
        /// wraps the same in the editor and in an export of any size.
        /// </summary>
        public const float Reference = 1000;

        public const float MaxWidth = Reference * (1 - 20f / 1280);

        private const float BaseFontSize = Reference / 9;

        public static float GetFontSize(PaintEntity entity)
        {
            return BaseFontSize * entity.TextSize;
        }

        /// <summary>
        /// The Windows fonts the typefaces are set in. None is bundled: the text is drawn into the
        /// sent photo, so whoever receives it never needs the font.
        /// </summary>
        public static void GetFont(PaintTextFont font, out string family, out FontWeight weight, out FontStyle style, out FontStretch stretch)
        {
            family = font == PaintTextFont.Serif ? "Times New Roman"
                : font == PaintTextFont.Condensed ? "Bahnschrift"
                : font == PaintTextFont.Mono ? "Consolas"
                : font == PaintTextFont.Display ? "Georgia" : "Segoe UI";

            weight = (font == PaintTextFont.Regular || font == PaintTextFont.Italic)
                ? FontWeights.SemiBold
                : FontWeights.Bold;

            style = font == PaintTextFont.Italic
                ? FontStyle.Italic
                : FontStyle.Normal;

            stretch = font == PaintTextFont.Condensed
                ? FontStretch.Condensed
                : FontStretch.Normal;
        }

        public static string GetDisplayText(PaintEntity entity, string placeholder)
        {
            return string.IsNullOrEmpty(entity.Text) ? placeholder ?? string.Empty : entity.Text;
        }

        public static PaintTextVisual CreateText(ICanvasResourceCreator creator, PaintEntity entity, string placeholder = null)
        {
            var text = GetDisplayText(entity, placeholder);
            var fontSize = GetFontSize(entity);

            GetFont(entity.Font, out string family, out FontWeight weight, out FontStyle style, out FontStretch stretch);

            CanvasTextLayout layout;

            using (var format = new CanvasTextFormat
            {
                FontFamily = family,
                FontWeight = weight,
                FontStyle = style,
                FontStretch = stretch,
                FontSize = fontSize,
                WordWrapping = CanvasWordWrapping.Wrap,
                Options = CanvasDrawTextOptions.EnableColorFont,
                HorizontalAlignment = entity.Alignment == PaintTextAlignment.Center ? CanvasHorizontalAlignment.Center
                    : entity.Alignment == PaintTextAlignment.Right ? CanvasHorizontalAlignment.Right : CanvasHorizontalAlignment.Left
            })
            {
                layout = new CanvasTextLayout(creator, text, format, MaxWidth, 0);
            }

            var lines = GetLines(layout, fontSize / 3);
            var frame = CreateFrame(creator, lines, fontSize / 3);

            double left = double.MaxValue;
            double top = double.MaxValue;
            double right = double.MinValue;
            double bottom = double.MinValue;

            foreach (var line in lines)
            {
                if (line is Rect rect)
                {
                    left = Math.Min(left, rect.Left);
                    top = Math.Min(top, rect.Top);
                    right = Math.Max(right, rect.Right);
                    bottom = Math.Max(bottom, rect.Bottom);
                }
            }

            Rect bounds;

            if (right > left)
            {
                bounds = new Rect(left, top, right - left, bottom - top);
            }
            else
            {
                var layoutBounds = layout.LayoutBounds;
                bounds = new Rect(layoutBounds.X, layoutBounds.Y, Math.Max(layoutBounds.Width, fontSize / 2), Math.Max(layoutBounds.Height, fontSize));
            }

            return new PaintTextVisual(text, entity.TextSize, entity.Alignment, entity.Font, layout, frame, bounds);
        }

        // Each line's ink widened by the padding, or null for a line with nothing visible on it.
        private static Rect?[] GetLines(CanvasTextLayout layout, float padding)
        {
            var metrics = layout.LineMetrics;
            var lines = new Rect?[metrics.Length];

            var start = 0;
            var top = 0f;

            for (int i = 0; i < metrics.Length; i++)
            {
                var line = metrics[i];
                var visible = line.CharacterCount - line.TrailingWhitespaceCount;

                if (visible > 0)
                {
                    var left = double.MaxValue;
                    var right = double.MinValue;

                    foreach (var region in layout.GetCharacterRegions(start, visible))
                    {
                        left = Math.Min(left, region.LayoutBounds.Left);
                        right = Math.Max(right, region.LayoutBounds.Right);
                    }

                    if (right > left)
                    {
                        lines[i] = new Rect(left - padding, top, right - left + padding * 2, line.Height);
                    }
                }

                start += line.CharacterCount;
                top += line.Height;
            }

            return lines;
        }

        // One rounded outline around each run of consecutive lines, its inner corners rounded too.
        // Edges closer than one and a half radii are evened out first, so ragged lines read as one
        // block.
        private static CanvasGeometry CreateFrame(ICanvasResourceCreator creator, Rect?[] lines, float radius)
        {
            CanvasPathBuilder builder = null;
            var block = new List<Rect>(lines.Length);

            for (int i = 0; i <= lines.Length; i++)
            {
                if (i < lines.Length && lines[i] is Rect line)
                {
                    block.Add(line);
                    continue;
                }

                if (block.Count > 0)
                {
                    if (builder == null) builder = new CanvasPathBuilder(creator);

                    AlignEdges(block, radius * 1.5);
                    AddOutline(builder, block, radius);

                    block.Clear();
                }
            }

            try { return builder != null ? CanvasGeometry.CreatePath(builder) : null; }
            finally { builder?.Dispose(); }
        }

        private static void AlignEdges(List<Rect> block, double tolerance)
        {
            bool changed;

            do
            {
                changed = false;

                for (int i = 1; i < block.Count; i++)
                {
                    var above = block[i - 1];
                    var below = block[i];

                    if (above.Left != below.Left && Math.Abs(above.Left - below.Left) < tolerance)
                    {
                        var left = Math.Min(above.Left, below.Left);

                        block[i - 1] = above = WithEdges(above, left, above.Right);
                        block[i] = below = WithEdges(below, left, below.Right);
                        changed = true;
                    }

                    if (above.Right != below.Right && Math.Abs(above.Right - below.Right) < tolerance)
                    {
                        var right = Math.Max(above.Right, below.Right);

                        block[i - 1] = WithEdges(above, above.Left, right);
                        block[i] = WithEdges(below, below.Left, right);
                        changed = true;
                    }
                }
            }
            while (changed);
        }

        private static Rect WithEdges(Rect rect, double left, double right)
        {
            return new Rect(left, rect.Y, right - left, rect.Height);
        }

        private static void AddOutline(CanvasPathBuilder builder, List<Rect> block, float radius)
        {
            var points = new List<Vector2>(block.Count * 4);
            var last = block.Count - 1;

            // Clockwise: across the top, down the right side, back along the bottom and up the left.
            points.Add(new Vector2((float)block[0].Left, (float)block[0].Top));
            points.Add(new Vector2((float)block[0].Right, (float)block[0].Top));

            for (int i = 0; i < last; i++)
            {
                points.Add(new Vector2((float)block[i].Right, (float)block[i].Bottom));
                points.Add(new Vector2((float)block[i + 1].Right, (float)block[i].Bottom));
            }

            points.Add(new Vector2((float)block[last].Right, (float)block[last].Bottom));
            points.Add(new Vector2((float)block[last].Left, (float)block[last].Bottom));

            for (int i = last; i > 0; i--)
            {
                points.Add(new Vector2((float)block[i].Left, (float)block[i].Top));
                points.Add(new Vector2((float)block[i - 1].Left, (float)block[i].Top));
            }

            RemoveStraightPoints(points);

            if (points.Count < 3)
            {
                return;
            }

            for (int i = 0; i < points.Count; i++)
            {
                var previous = points[(i + points.Count - 1) % points.Count];
                var point = points[i];
                var next = points[(i + 1) % points.Count];

                var incoming = point - previous;
                var outgoing = next - point;

                var round = Math.Min(radius, Math.Min(incoming.Length(), outgoing.Length()) / 2);

                incoming = Vector2.Normalize(incoming);
                outgoing = Vector2.Normalize(outgoing);

                var from = point - incoming * round;
                var to = point + outgoing * round;

                // Turning right is an outer corner, turning left an inner one.
                var direction = incoming.X * outgoing.Y - incoming.Y * outgoing.X > 0
                    ? CanvasSweepDirection.Clockwise
                    : CanvasSweepDirection.CounterClockwise;

                if (i == 0)
                {
                    builder.BeginFigure(from);
                }
                else
                {
                    builder.AddLine(from);
                }

                builder.AddArc(to, round, round, 0, direction, CanvasArcSize.Small);
            }

            builder.EndFigure(CanvasFigureLoop.Closed);
        }

        // Drops repeated points and points in the middle of a straight run, which have no corner
        // to round.
        private static void RemoveStraightPoints(List<Vector2> points)
        {
            bool removed;

            do
            {
                removed = false;

                for (int i = 0; i < points.Count && points.Count > 2; i++)
                {
                    var previous = points[(i + points.Count - 1) % points.Count];
                    var point = points[i];
                    var next = points[(i + 1) % points.Count];

                    var incoming = point - previous;
                    var outgoing = next - point;

                    if (incoming.LengthSquared() < 0.0001f || outgoing.LengthSquared() < 0.0001f || Math.Abs(incoming.X * outgoing.Y - incoming.Y * outgoing.X) < 0.0001f)
                    {
                        points.RemoveAt(i);
                        removed = true;
                        break;
                    }
                }
            }
            while (removed);
        }

        /// <summary>
        /// The text's colour and its frame's, for its frame style. Light colours get dark
        /// partners and dark ones light, by perceived brightness.
        /// </summary>
        public static void GetColors(PaintEntity entity, out Color foreground, out Color? background)
        {
            var color = entity.Color;
            var brightness = (color.R * 0.2126 + color.G * 0.7152 + color.B * 0.0722) / 255;

            switch (entity.Frame)
            {
                case PaintTextFrame.Filled:
                    foreground = brightness >= 0.721 ? Colors.Black : Colors.White;
                    background = color;
                    break;
                case PaintTextFrame.Translucent:
                    foreground = color;
                    background = brightness >= 0.25 ? Color.FromArgb(0x99, 0, 0, 0) : Color.FromArgb(0x99, 255, 255, 255);
                    break;
                case PaintTextFrame.Solid:
                    foreground = color;
                    background = brightness >= 0.25 ? Colors.Black : Colors.White;
                    break;
                default:
                    foreground = color;
                    background = null;
                    break;
            }
        }

        /// <summary>
        /// The renderer's units to the image's pixels. The text is flipped back when the image is
        /// mirrored, so it always reads the right way.
        /// </summary>
        public static Matrix3x2 GetTransform(PaintEntity entity, Rect bounds, Vector2 imageSize, bool mirrored)
        {
            // A shape turns about its own origin, so reshaping it never moves what is left alone.
            var center = entity.Type == PaintEntityType.Shape
                ? Vector2.Zero
                : new Vector2((float)(bounds.X + bounds.Width / 2), (float)(bounds.Y + bounds.Height / 2));

            var scale = entity.Scale * imageSize.X / Reference;

            // A reaction's flip turns its bubble, which the bubble draws itself.
            var mirror = entity.Mirror && entity.Type != PaintEntityType.Reaction;

            return Matrix3x2.CreateTranslation(-center)
                * Matrix3x2.CreateScale(mirrored != mirror ? -1 : 1, 1)
                * Matrix3x2.CreateScale(scale)
                * Matrix3x2.CreateRotation(entity.Rotation)
                * Matrix3x2.CreateTranslation(entity.Position * imageSize);
        }

        public static void Draw(CanvasDrawingSession session, PaintEntity entity, PaintTextVisual visual, Vector2 imageSize, bool mirrored, bool glyphs = true)
        {
            var previous = session.Transform;
            session.Transform = GetTransform(entity, visual.Bounds, imageSize, mirrored) * previous;

            DrawContent(session, entity, visual, glyphs);

            session.Transform = previous;
        }

        /// <summary>
        /// Draws a text in the renderer's units, through whatever transform the session has.
        /// </summary>
        public static void DrawContent(CanvasDrawingSession session, PaintEntity entity, PaintTextVisual visual, bool glyphs = true)
        {
            GetColors(entity, out Color foreground, out Color? background);

            if (background is Color fill && visual.Frame != null)
            {
                session.FillGeometry(visual.Frame, fill);
            }

            if (glyphs)
            {
                session.DrawTextLayout(visual.Layout, 0, 0, foreground);
            }
        }

        // Every colour white, every alpha kept.
        private static ColorMatrixEffect CreateWhite(ICanvasImage source)
        {
            return new ColorMatrixEffect
            {
                Source = source,
                ColorMatrix = new Matrix5x4
                {
                    M44 = 1,
                    M51 = 1,
                    M52 = 1,
                    M53 = 1
                }
            };
        }

        /// <summary>
        /// A sticker, a custom emoji or a GIF: drawn from a file.
        /// </summary>
        public static bool IsSticker(PaintEntity entity)
        {
            return (entity.Type == PaintEntityType.Sticker || entity.Type == PaintEntityType.Animation);
        }

        private const float ShapeRounding = Reference * 0.04f;

        // A star's inner points, as a share of its outer ones.
        private const float StarInner = 0.4316f;

        /// <summary>
        /// Half the width of a shape's line, in the renderer's units: the drawing tools' width for
        /// the same weight, the line being drawn twice as wide, centred on the edge.
        /// </summary>
        public static float GetShapeThickness(PaintEntity entity)
        {
            return (8 + 90 * entity.ShapeWeight) / 2048 * Reference;
        }

        public static Rect GetShapeBounds(PaintEntity entity)
        {
            float left, top, right, bottom;
            var pad = GetShapeThickness(entity) + 1;

            if (entity.Shape == PaintShapeKind.Arrow)
            {
                left = Math.Min(entity.ArrowStart.X, Math.Min(entity.ArrowBend.X, entity.ArrowTip.X));
                top = Math.Min(entity.ArrowStart.Y, Math.Min(entity.ArrowBend.Y, entity.ArrowTip.Y));
                right = Math.Max(entity.ArrowStart.X, Math.Max(entity.ArrowBend.X, entity.ArrowTip.X));
                bottom = Math.Max(entity.ArrowStart.Y, Math.Max(entity.ArrowBend.Y, entity.ArrowTip.Y));

                pad += entity.ArrowHead / 2;
            }
            else
            {
                var size = Vector2.Abs(entity.ShapeSize);

                if ((entity.Shape == PaintShapeKind.Circle || entity.Shape == PaintShapeKind.Star))
                {
                    size = new Vector2(Math.Min(size.X, size.Y));
                }

                left = -size.X;
                top = -size.Y;
                right = size.X;
                bottom = size.Y;

                if (entity.Shape == PaintShapeKind.Bubble)
                {
                    left = Math.Min(left, entity.ShapeTail.X);
                    top = Math.Min(top, entity.ShapeTail.Y);
                    right = Math.Max(right, entity.ShapeTail.X);
                    bottom = Math.Max(bottom, entity.ShapeTail.Y);
                }
            }

            return new Rect(left - pad, top - pad, right - left + pad * 2, bottom - top + pad * 2);
        }

        /// <summary>
        /// A shape's outline, in its units around its origin, and an arrow's head beside it.
        /// </summary>
        public static CanvasGeometry CreateShape(ICanvasResourceCreator creator, PaintEntity entity, out CanvasGeometry head)
        {
            head = null;

            var size = Vector2.Abs(entity.ShapeSize);
            var radius = Math.Min(size.X, size.Y);

            switch (entity.Shape)
            {
                case PaintShapeKind.Circle:
                    return CanvasGeometry.CreateCircle(creator, Vector2.Zero, radius);

                case PaintShapeKind.Rectangle:
                    var rounding = Math.Min(ShapeRounding, radius);
                    return CanvasGeometry.CreateRoundedRectangle(creator, -size.X, -size.Y, size.X * 2, size.Y * 2, rounding, rounding);

                case PaintShapeKind.Star:
                    // Five points, the first straight up.
                    var points = new Vector2[10];

                    for (int i = 0; i < points.Length; i++)
                    {
                        var angle = -DesktopPaintMath.PI / 2 + i * DesktopPaintMath.PI / 5;
                        var distance = i % 2 == 0 ? radius : radius * StarInner;

                        points[i] = new Vector2(DesktopPaintMath.Cos(angle), DesktopPaintMath.Sin(angle)) * distance;
                    }

                    return CanvasGeometry.CreatePolygon(creator, points);

                case PaintShapeKind.Bubble:
                    // A tail as wide as half the shorter side, its base across the line to its tip.
                    var tail = entity.ShapeTail;
                    var across = DesktopPaintMath.Atan2(tail.X, -tail.Y);
                    var half = new Vector2(DesktopPaintMath.Cos(across), DesktopPaintMath.Sin(across)) * radius / 2;
                    var corner = Math.Min(ShapeRounding, radius);

                    using (var body = CanvasGeometry.CreateRoundedRectangle(creator, -size.X, -size.Y, size.X * 2, size.Y * 2, corner, corner))
                    using (var triangle = CanvasGeometry.CreatePolygon(creator, new[] { -half, half, tail }))
                    {
                        return body.CombineWith(triangle, Matrix3x2.Identity, CanvasGeometryCombine.Union);
                    }

                default:
                    var start = entity.ArrowStart;
                    var bend = entity.ArrowBend;
                    var tip = entity.ArrowTip;

                    // Its head is a triangle pointing along the curve's last direction.
                    var direction = DesktopPaintMath.Atan2(tip.Y - bend.Y, tip.X - bend.X);
                    var spread = DesktopPaintMath.PI / 6;
                    var length = DesktopPaintMath.Sin(spread) * entity.ArrowHead;
                    var apex = tip + new Vector2(DesktopPaintMath.Cos(direction), DesktopPaintMath.Sin(direction)) * length / 2;

                    head = CanvasGeometry.CreatePolygon(creator, new[]
                    {
                        apex,
                        apex + new Vector2(DesktopPaintMath.Cos(direction + DesktopPaintMath.PI - spread), DesktopPaintMath.Sin(direction + DesktopPaintMath.PI - spread)) * length,
                        apex + new Vector2(DesktopPaintMath.Cos(direction + DesktopPaintMath.PI + spread), DesktopPaintMath.Sin(direction + DesktopPaintMath.PI + spread)) * length
                    });

                    using (var builder = new CanvasPathBuilder(creator))
                    {
                        builder.BeginFigure(start);
                        builder.AddQuadraticBezier(bend, tip);
                        builder.EndFigure(CanvasFigureLoop.Open);

                        return CanvasGeometry.CreatePath(builder);
                    }
            }
        }

        /// <summary>
        /// Draws a shape in its units around its origin, through whatever transform the session
        /// has.
        /// </summary>
        public static void DrawShape(CanvasDrawingSession session, PaintEntity entity)
        {
            using (var geometry = CreateShape(session, entity, out CanvasGeometry head))
            using (var style = new CanvasStrokeStyle
            {
                StartCap = CanvasCapStyle.Round,
                EndCap = CanvasCapStyle.Round,
                LineJoin = CanvasLineJoin.Round
            })
            {

            var width = GetShapeThickness(entity) * 2;
            var color = entity.Color;
            var opaque = Color.FromArgb(255, color.R, color.G, color.B);

            // One layer for a translucent colour, so the line does not darken where it overlaps
            // the fill or the head.
            using (color.A < 255 ? session.CreateLayer(color.A / 255f) : null)
            {
                if (entity.ShapeFilled && entity.Shape != PaintShapeKind.Arrow)
                {
                    session.FillGeometry(geometry, opaque);
                }

                session.DrawGeometry(geometry, opaque, width, style);

                if (head != null)
                {
                    session.FillGeometry(head, opaque);
                    session.DrawGeometry(head, opaque, width, style);
                    head.Dispose();
                }
            }
            }
        }

        /// <summary>
        /// A sticker sits in a square half the image wide, as large as its shape allows.
        /// </summary>
        public static Rect GetStickerBounds(PaintEntity entity)
        {
            const float Side = Reference / 2;

            var width = Math.Max(1f, entity.StickerWidth);
            var height = Math.Max(1f, entity.StickerHeight);

            return width >= height
                ? new Rect(0, 0, Side, Side * height / width)
                : new Rect(0, 0, Side * width / height, Side);
        }

        /// <summary>
        /// A reaction's bubble, without its tail: 84 dp on a phone 411 dp wide, as large as its
        /// story area.
        /// </summary>
        public static Rect GetReactionBounds()
        {
            const float Side = Reference * 84 / 411;

            return new Rect(0, 0, Side, Side);
        }

        /// <summary>
        /// A widget at the size it was measured at, in the renderer's units.
        /// </summary>
        public static Rect GetWidgetBounds(PaintEntity entity)
        {
            var unit = entity.Type == PaintEntityType.Link
                ? (Reference / 360)
                : Reference / 240;

            return new Rect(0, 0, entity.WidgetSize.X * unit, entity.WidgetSize.Y * unit);
        }

        public static Color GetWidgetBackground(PaintWidgetStyle style)
        {
            return style == PaintWidgetStyle.Translucent ? Color.FromArgb(0x4C, 0, 0, 0)
                : style == PaintWidgetStyle.White ? Colors.White : Colors.Black;
        }

        /// <summary>
        /// A story widget, which has no tools of its own.
        /// </summary>
        public static bool IsWidget(PaintEntity entity)
        {
            return (entity.Type == PaintEntityType.Reaction || entity.Type == PaintEntityType.Weather || entity.Type == PaintEntityType.Link || entity.Type == PaintEntityType.Location || entity.Type == PaintEntityType.Photo);
        }

        /// <summary>
        /// Left out of the posted image: viewers draw it from its story area.
        /// </summary>
        public static bool IsDrawnByViewers(PaintEntity entity)
        {
            return (entity.Type == PaintEntityType.Reaction || entity.Type == PaintEntityType.Weather);
        }

    }
internal static class DesktopPaintMath {
 internal const float PI = (float)Math.PI;
 internal static float Sin(float value) => (float)Math.Sin(value);
 internal static float Cos(float value) => (float)Math.Cos(value);
 internal static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
}
}
