"""Port the pinned cropper and rotation dial, without touching the old editor.

The geometry/gesture implementation is the original. Substitutions cover C# 7.3,
old cursor APIs and orientation enums, not a separately invented crop algorithm.
"""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
original = (source / 'Controls/ImageCropper.cs').read_text(encoding='utf-8-sig')
body = original[original.index('    public sealed partial class ImageCropperThumb'):]
body = re.sub(r'\bImageCropper(Thumb|State)?\b', lambda m: 'Desktop' + m.group(0), body)
body = body.replace('ImageRotation', 'DesktopImageRotation').replace('ImageFlip', 'DesktopImageFlip')
body = body.replace('Dictionary<uint, Point> m_pointers = new();', 'Dictionary<uint, Point> m_pointers = new Dictionary<uint, Point>();')
body = body.replace('private Point AreaCenter => new(', 'private Point AreaCenter => new Point(')
body = body.replace('Math.Clamp(', 'DesktopImageOrientation.Clamp(')
body = body.replace('ImageHelper.GetOrientationMatrix(', 'DesktopImageOrientation.GetMatrix(')
body = body.replace('if (e is not RenderingEventArgs args)', 'if (!(e is RenderingEventArgs args))')
body = body.replace('sender is not FrameworkElement { Tag: Edges edges }', '(!(sender is FrameworkElement element) || !(element.Tag is Edges edges))')
body = body.replace('m_animationStart ??= args.RenderingTime;', 'if (!m_animationStart.HasValue) m_animationStart = args.RenderingTime;')
def old_switch(match):
    cases = []
    for key, value in re.findall(r'([A-Za-z0-9_.]+)\s*=>\s*([A-Za-z0-9_.]+)', match.group(1)):
        cases.append(('default' if key == '_' else 'case ' + key) + ': return ' + value + ';')
    return 'switch (proportions) { ' + ' '.join(cases) + ' }'
body = re.sub(r'return proportions switch\s*\{(.*?)\};', old_switch, body, flags=re.S)
body = body.replace('? new RectangleGeometry()\n                : new EllipseGeometry()', '? (Geometry)new RectangleGeometry()\n                : new EllipseGeometry()')
body = re.sub(r'this.SetPointerCursor\(PointerCursorType\.([A-Za-z]+)\);', r'Window.Current.CoreWindow.PointerCursor = new CoreCursor(CoreCursorType.\1, 1);', body)
body = body.replace('            using var fileStream = await ImageHelper.OpenReadAsync(file);', '            using (var fileStream = await ImageHelper.OpenReadAsync(file))\n            {')
anchor = 'return await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);'
body = body.replace(anchor, anchor + '\n            }')
body = body.replace('''            catch
            {
                // TODO: decide how to handle failures in opening the image
            }''', '''            catch (Exception error)
            {
                MediaTrace.Write("editor.crop.decode", error.ToString());
            }''')
header = original[:original.index('using System;')]
imports = '''using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Amugram.Common;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using XamlPath = Windows.UI.Xaml.Shapes.Path;
namespace Amugram.Controls {
'''
(root / 'Controls/DesktopImageCropper.cs').write_text(header + imports + body, encoding='utf-8-sig')

wheel = (source / 'Controls/CropRotationWheel.cs').read_text(encoding='utf-8-sig')
wheel = wheel.replace('namespace Telegram.Controls', 'namespace Amugram.Controls').replace('CropRotationWheel', 'DesktopCropRotationWheel').replace('Math.Clamp(', 'DesktopImageOrientation.Clamp(')
wheel = wheel.replace('using System;', 'using System;\nusing Windows.System;')
wheel = re.sub(r'var angle = e.Key switch\s*\{.*?\};', 'var angle = e.Key == VirtualKey.Left ? _angle - 1 : e.Key == VirtualKey.Right ? _angle + 1 : e.Key == VirtualKey.Home ? 0 : double.NaN;', wheel, flags=re.S)
(root / 'Controls/DesktopCropRotationWheel.cs').write_text(wheel, encoding='utf-8-sig')

generic = (source / 'Themes/Generic.xaml').read_text(encoding='utf-8-sig')
def extract_style(marker):
    start = generic.index(marker)
    depth = 0
    for match in re.finditer(r'<!--.*?-->|<Style\b[^>]*>|</Style>', generic[start:], re.S):
        token = match.group(0)
        if token.startswith('<!--'): continue
        depth += -1 if token == '</Style>' else 1
        if depth == 0: return generic[start:start + match.end()]
    raise RuntimeError('Unterminated style: ' + marker)

styles = []
for name in ['ImageCropper', 'CropRotationWheel']:
    style = extract_style('    <Style TargetType="local:' + name + '">')
    style = re.sub(r'local:(ImageCropper(?:Thumb)?|CropRotationWheel)\b', r'local:Desktop\1', style)
    style = re.sub(r'\s*BackgroundSizing="[^"]*"', '', style)
    styles.append(style)
path = root / 'Themes/Generic.xaml'
target = path.read_text(encoding='utf-8-sig')
marker, close = '<!-- Desktop cropper 2738a528: begin -->', '<!-- Desktop cropper 2738a528: end -->'
block = marker + '\n' + '\n'.join(styles) + '\n' + close
if marker in target:
    begin = target.index(marker); end = target.index(close, begin) + len(close)
    target = target[:begin] + block + target[end:]
else:
    target = target.rsplit('</ResourceDictionary>', 1)[0] + block + '\n</ResourceDictionary>\n'
path.write_text(target, encoding='utf-8-sig')
print('Imported original cropper geometry/gestures, rotation wheel and control templates.')
