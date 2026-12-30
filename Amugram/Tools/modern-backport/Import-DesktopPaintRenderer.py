"""Backport the actual text/shape model and renderer without replacing ARM binaries."""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[2] / 'Amugram'
upstream = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
model = (upstream / 'Entities/ImageGeneration.cs').read_text(encoding='utf-8-sig')
header = model[:model.index('using System;')]
model = model[model.index('    public enum PaintEntityType'):model.index('    public partial class ImageGeneration')]
model = model.replace('? new ReactionTypeCustomEmoji(', '? (ReactionType)new ReactionTypeCustomEmoji(')
(root / 'Controls/DesktopPaintModels.cs').write_text(header + '''using System;
using System.Numerics;
using Newtonsoft.Json;
using Telegram.Td.Api;
using Windows.Foundation;
using Windows.UI;
namespace Amugram.Controls.DesktopMedia {
''' + model + '}\n', encoding='utf-8-sig')

source = (upstream / 'Controls/PaintEntityLayer.xaml.cs').read_text(encoding='utf-8-sig')
start = source.index('    public sealed partial class PaintTextVisual')
end = source.index('        public static async Task<bool> LoadFilesAsync(', start)
renderer = source[start:end]
# Remove the comment describing the next, not-yet-imported asynchronous file loader.
renderer = renderer[:renderer.rfind('        /// <summary>')] + '    }\n'
renderer = re.sub(r'family = font switch\s*\{.*?\};', '''family = font == PaintTextFont.Serif ? "Times New Roman"
                : font == PaintTextFont.Condensed ? "Bahnschrift"
                : font == PaintTextFont.Mono ? "Consolas"
                : font == PaintTextFont.Display ? "Georgia" : "Segoe UI";''', renderer, count=1, flags=re.S)
renderer = renderer.replace('font is PaintTextFont.Regular or PaintTextFont.Italic', '(font == PaintTextFont.Regular || font == PaintTextFont.Italic)')
renderer = re.sub(r'HorizontalAlignment = entity.Alignment switch\s*\{.*?\}', '''HorizontalAlignment = entity.Alignment == PaintTextAlignment.Center ? CanvasHorizontalAlignment.Center
                    : entity.Alignment == PaintTextAlignment.Right ? CanvasHorizontalAlignment.Right : CanvasHorizontalAlignment.Left''', renderer, count=1, flags=re.S)
renderer = re.sub(r'return style switch\s*\{.*?\};', '''return style == PaintWidgetStyle.Translucent ? Color.FromArgb(0x4C, 0, 0, 0)
                : style == PaintWidgetStyle.White ? Colors.White : Colors.Black;''', renderer, count=1, flags=re.S)
renderer = renderer.replace('builder ??= new CanvasPathBuilder(creator);', 'if (builder == null) builder = new CanvasPathBuilder(creator);')
renderer = renderer.replace('entity.Shape is PaintShapeKind.Circle or PaintShapeKind.Star', '(entity.Shape == PaintShapeKind.Circle || entity.Shape == PaintShapeKind.Star)')
renderer = re.sub(r'entity.Type is (PaintEntityType\.\w+(?: or PaintEntityType\.\w+)+)', lambda m: '(' + ' || '.join('entity.Type == ' + value for value in m[1].split(' or ')) + ')', renderer)
renderer = renderer.replace('MathF.', 'DesktopPaintMath.')
renderer = renderer.replace('PaintLinkVisual.Unit', '(Reference / 360)')
renderer = renderer.replace('''            return builder != null
                ? CanvasGeometry.CreatePath(builder)
                : null;''', '''            try { return builder != null ? CanvasGeometry.CreatePath(builder) : null; }
            finally { builder?.Dispose(); }''')
start = renderer.index('        public static void DrawShape(')
opening = renderer.index('{', start); depth = 1; ending = opening + 1
while depth:
    if renderer[ending] == '{': depth += 1
    if renderer[ending] == '}': depth -= 1
    ending += 1
method = renderer[start:ending]
method = method.replace('using var geometry = CreateShape(session, entity, out CanvasGeometry head);', 'using (var geometry = CreateShape(session, entity, out CanvasGeometry head))')
method = method.replace('using var style = new CanvasStrokeStyle', 'using (var style = new CanvasStrokeStyle')
method = method.replace('            };', '            })\n            {', 1)
method = method[:-1] + '    }\n        }'
renderer = renderer[:start] + method + renderer[ending:]
imports = '''using Microsoft.Graphics.Canvas;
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
'''
math = '''internal static class DesktopPaintMath {
 internal const float PI = (float)Math.PI;
 internal static float Sin(float value) => (float)Math.Sin(value);
 internal static float Cos(float value) => (float)Math.Cos(value);
 internal static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
}
'''
(root / 'Controls/DesktopPaintRenderer.cs').write_text(header + imports + renderer + math + '}\n', encoding='utf-8-sig')
path = root / 'Amugram.csproj'; text = path.read_text(encoding='utf-8-sig')
for file in ['DesktopPaintModels', 'DesktopPaintRenderer']:
    entry = f'    <Compile Include="Controls\\{file}.cs" />'
    if entry not in text: text = text.replace('    <Compile Include="Controls\\DesktopImageCropper.cs" />', entry + '\n    <Compile Include="Controls\\DesktopImageCropper.cs" />')
path.write_text(text, encoding='utf-8-sig')
print('Imported original text frames/layout, entity transforms and all five shape geometries.')
