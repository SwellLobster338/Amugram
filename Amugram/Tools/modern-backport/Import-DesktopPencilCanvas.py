"""Import all source drawing tools and recognizer against retained Win2D/ARM32."""
from pathlib import Path
import re
import shutil
from CSharpBackport import scoped_using_declarations

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
code = (source / 'Controls/PencilCanvas.cs').read_text(encoding='utf-8-sig')
code = code.replace('namespace Telegram.Controls', 'namespace Amugram.Controls.DesktopMedia').replace('using Telegram.Entities;', 'using Amugram.Common;')
code = re.sub(r'public static double GetDefaultWeight\(PencilTool tool\) => tool switch\s*\{.*?\};', '''public static double GetDefaultWeight(PencilTool tool)
            => tool == PencilTool.Pen || tool == PencilTool.Arrow || tool == PencilTool.Shape ? 0.25
                : tool == PencilTool.Marker || tool == PencilTool.Neon ? 0.5 : 1;''', code, count=1, flags=re.S)
code = re.sub(r'public static Color GetDefaultColor\(PencilTool tool\) => tool switch\s*\{.*?\};', '''public static Color GetDefaultColor(PencilTool tool)
            => tool == PencilTool.Arrow ? Color.FromArgb(0xFF, 0xFF, 0x8A, 0x00)
                : tool == PencilTool.Marker ? Color.FromArgb(0xFF, 0xFF, 0xD6, 0x0A)
                : tool == PencilTool.Neon ? Color.FromArgb(0xFF, 0x34, 0xC7, 0x59)
                : tool == PencilTool.Text ? Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF)
                : Color.FromArgb(0xFF, 0xFF, 0x45, 0x3A);''', code, count=1, flags=re.S)
code = re.sub(r'private static double GetScale\(PencilTool tool\) => tool switch\s*\{.*?\};', '''private static double GetScale(PencilTool tool)
            => tool == PencilTool.Arrow ? 0.5 : tool == PencilTool.Marker ? 1.4 : tool == PencilTool.Neon ? 1.45 : 1;''', code, count=1, flags=re.S)
code = code.replace('tool is not PencilTool.Blur and not PencilTool.Eraser', '(tool != PencilTool.Blur && tool != PencilTool.Eraser)')
code = code.replace('tool is PencilTool.Pen or PencilTool.Marker &&', '(tool == PencilTool.Pen || tool == PencilTool.Marker) &&')
code = code.replace('id is not uint pointerId', '!(id is uint pointerId)').replace('other is not Point anchor', '!(other is Point anchor)')
code = code.replace('Math.Clamp(', 'DesktopImageOrientation.Clamp(').replace('MathF.', 'DesktopPaintMath.')
code = code.replace('_growingStart ??= time;', 'if (!_growingStart.HasValue) _growingStart = time;')
code = code.replace('_templates ??= LoadTemplates();', 'if (_templates == null) _templates = LoadTemplates();')
code = code.replace('get; init;', 'get; set;')
code = code.replace('_path[^1]', '_path[_path.Count - 1]')
code = code.replace('AppPaths.InstalledPath', 'Windows.ApplicationModel.Package.Current.InstalledLocation.Path')
code = code.replace('"shapes.dat"', '"DesktopShapes.dat"')
code = code.replace('PencilTools.HasColor(tool) ? Stroke : null', 'PencilTools.HasColor(tool) ? (Color?)Stroke : null')
for name, type in [('_strokes', 'List<SmoothPathBuilder>'), ('_history', 'List<SmoothPathBuilder>'), ('_touches', 'Dictionary<uint, Point>'), ('_recognitionPoints', 'List<Vector2>')]:
    code = code.replace(name + ' = new();', name + ' = new ' + type + '();')
code = code.replace('            DefaultStyleKey = typeof(PencilCanvas);', '            DefaultStyleKey = typeof(PencilCanvas);\n            InitializeMobileLifetime();')
code = scoped_using_declarations(code)
(root / 'Controls/DesktopPencilCanvas.cs').write_text(code, encoding='utf-8-sig')
generic = (source / 'Themes/Generic.xaml').read_text(encoding='utf-8-sig')
start = generic.index('    <Style TargetType="local:PencilCanvas">'); end = generic.index('    </Style>', start) + len('    </Style>')
style = generic[start:end].replace('local:PencilCanvas', 'desktopMedia:PencilCanvas')
path = root / 'Themes/Generic.xaml'; text = path.read_text(encoding='utf-8-sig')
if 'xmlns:desktopMedia=' not in text: text = text.replace('xmlns:local="using:Amugram.Controls"', 'xmlns:local="using:Amugram.Controls"\n    xmlns:desktopMedia="using:Amugram.Controls.DesktopMedia"')
begin, close = '<!-- Desktop pencil canvas 2738a528: begin -->', '<!-- Desktop pencil canvas 2738a528: end -->'
block = begin + '\n' + style + '\n' + close
if begin in text:
    a = text.index(begin); b = text.index(close, a) + len(close); text = text[:a] + block + text[b:]
else: text = text.rsplit('</ResourceDictionary>', 1)[0] + block + '\n</ResourceDictionary>\n'
path.write_text(text, encoding='utf-8-sig')
path = root / 'Amugram.csproj'; text = path.read_text(encoding='utf-8-sig')
shutil.copyfile(source / 'Assets/shapes.dat', root / 'Assets/DesktopShapes.dat')
content = '    <Content Include="Assets\\DesktopShapes.dat" />'
if content not in text: text = text.replace('    <Compile Include="Controls\\DesktopImageCropper.cs" />', content + '\n    <Compile Include="Controls\\DesktopImageCropper.cs" />')
for file in ['DesktopPencilCanvas', 'DesktopPencilCanvas.Lifetime', 'DesktopEditorHistory']:
    entry = f'    <Compile Include="Controls\\{file}.cs" />'
    if entry not in text: text = text.replace('    <Compile Include="Controls\\DesktopImageCropper.cs" />', entry + '\n    <Compile Include="Controls\\DesktopImageCropper.cs" />')
path.write_text(text, encoding='utf-8-sig')
print('Imported actual source pen/arrow/marker/neon/blur/eraser renderer, gestures, fill and shape recognizer.')
