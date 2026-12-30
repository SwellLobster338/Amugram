"""Retire the obsolete form builders once source-based views own their routes."""
from pathlib import Path

path = Path(__file__).resolve().parents[2] / 'Amugram/Views/Popups/BusinessSettingsPopup.cs'
text = path.read_text(encoding='utf-8-sig')

def remove_method(text, signature):
    start = text.find(signature)
    if start < 0:
        return text
    open_at = text.index('{', start)
    depth, end = 1, open_at + 1
    while depth:
        if text[end] == '{': depth += 1
        elif text[end] == '}': depth -= 1
        end += 1
    return text[:start] + text[end:]

for signature in ['        private async Task LoadAsync()', '        private ComboBox Shortcut(', '        private Func<BusinessRecipients> Recipients(']:
    text = remove_method(text, signature)
text = text.replace('        private bool _loaded;\n', '').replace('        private readonly int _section;\n', '').replace('            _section = section;\n', '')
end = text.index('        private Task OpenDesktopFeatureAsync')
start = text.find('            Opened += async (s, e) =>', 0, end)
if start >= 0:
    assert end > start
    text = text[:start] + '            throw new ArgumentOutOfRangeException(nameof(section));\n        }\n\n' + text[end:]
start = text.index('    public sealed class BusinessLinksPopup : ModernFeaturePopup')
end = text.index('    public sealed class BusinessBotPopup', start)
text = text[:start] + '''    public sealed class BusinessLinksPopup : ModernFeaturePopup
    {
        public BusinessLinksPopup(IProtoService service) : base(service, LocaleService.Current.GetString("Desktop.BusinessLinks"))
        {
            Content = new Amugram.Views.Desktop.DesktopBusinessLinksView(Service);
        }
    }

''' + text[end:]
start = text.index('    public sealed class BusinessBotPopup : ModernFeaturePopup')
open_at = text.index('{', start)
depth, end = 1, open_at + 1
while depth:
    if text[end] == '{': depth += 1
    elif text[end] == '}': depth -= 1
    end += 1
text = text[:start] + '''    public sealed class BusinessBotPopup : ModernFeaturePopup
    {
        public BusinessBotPopup(IProtoService service) : base(service, LocaleService.Current.GetString("Desktop.BusinessBots"))
        {
            Content = new Amugram.Views.Desktop.DesktopBusinessBotsView(Service, Hide);
        }
    }''' + text[end:]
text = text.replace('private static readonly string[] SectionKeys = { "019", "025", "029", "035", "043" };', 'private static readonly string[] SectionKeys = { "BusinessIntro", "BusinessLocation", "BusinessHours", "BusinessGreet", "BusinessAway" };')
text = text.replace('LocaleService.Current.GetString("Additional.BackportText" + SectionKeys[index])', 'LocaleService.Current.GetString("Desktop." + SectionKeys[index])')
assert 'private async Task LoadAsync()' not in text
path.write_text(text, encoding='utf-8-sig')
print('Retired legacy Business forms and routed links to the Desktop view.')
