"""Inventory every pinned upstream XAML surface. A filename match is not a port.

The output is a worklist, never a feature-parity score. Explicit adapters can
still have limitations, recorded in DESKTOP-PORT-STATUS.md.
"""
from pathlib import Path
import json
import subprocess
import xml.etree.ElementTree as ET

here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
repo = here / 'upstream/unigram-desktop-v13.4'
upstream = repo / 'Telegram'
adapters = {
    'Views/Settings/SettingsBlockedChatsPage.xaml': 'Views/Settings/SettingsBlockedChatsPage.xaml',
    'Views/Settings/SettingsLanguagePage.xaml': 'Views/Settings/SettingsLanguagePage.xaml',
    'Views/Settings/SettingsSessionsPage.xaml': 'Views/Settings/SettingsSessionsPage.xaml',
    'Views/Settings/SettingsWebSessionsPage.xaml': 'Views/Settings/SettingsWebSessionsPage.xaml',
    'Views/Settings/Popups/SettingsSessionPopup.xaml': 'Views/Desktop/DesktopSessionPopup.xaml',
    'Views/Settings/SettingsDataAndStoragePage.xaml': 'Views/Settings/SettingsDataAndStoragePage.xaml',
    'Views/Settings/Popups/SettingsDataAutoView.xaml': 'Views/Desktop/DesktopDataAutoView.xaml',
    'Views/Settings/SettingsPasskeysPage.xaml': 'Views/Desktop/DesktopPasskeysPage.xaml',
    'Controls/Cells/SessionCell.xaml': 'Controls/Cells/SessionCell.xaml',
    'Controls/Cells/WebSessionCell.xaml': 'Controls/Cells/WebSessionCell.xaml',
    'Views/Business/BusinessPage.xaml': 'Views/Desktop/DesktopBusinessView.xaml',
    'Views/Business/BusinessLocationPage.xaml': 'Views/Desktop/DesktopBusinessLocationView.xaml',
    'Views/Business/BusinessHoursPage.xaml': 'Views/Desktop/DesktopBusinessHoursView.xaml',
    'Views/Business/BusinessIntroPage.xaml': 'Views/Desktop/DesktopBusinessIntroView.xaml',
    'Views/Business/BusinessGreetPage.xaml': 'Views/Desktop/DesktopBusinessMessagesView.xaml',
    'Views/Business/BusinessAwayPage.xaml': 'Views/Desktop/DesktopBusinessMessagesView.xaml',
    'Views/Business/BusinessBotsPage.xaml': 'Views/Desktop/DesktopBusinessBotsView.xaml',
    'Views/Business/BusinessChatLinksPage.xaml': 'Views/Desktop/DesktopBusinessLinksView.xaml',
    'Views/Business/BusinessRepliesPage.xaml': 'Views/Desktop/DesktopBusinessRepliesView.xaml',
    'Views/SettingsPage.xaml': 'Views/SettingsPage.xaml',
    'Views/Settings/SettingsProfilePage.xaml': 'Views/Desktop/DesktopSettingsProfilePage.xaml',
    'Views/Settings/SettingsPowerSavingPage.xaml': 'Views/Desktop/DesktopPowerSavingPage.xaml',
    'Views/Settings/SettingsPrivacyAndSecurityPage.xaml': 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml',
    'Views/Settings/SettingsAutoDeletePage.xaml': 'Views/Desktop/DesktopAutoDeleteView.xaml',
    'Views/Settings/Popups/SettingsArchivePopup.xaml': 'Views/Desktop/DesktopArchivePopup.xaml',
    'Views/Settings/Privacy/SettingsPrivacyShowBioPage.xaml': 'Views/Desktop/DesktopPrivacyShowBioPage.xaml',
    'Views/Settings/Privacy/SettingsPrivacyShowBirthdatePage.xaml': 'Views/Desktop/DesktopPrivacyShowBirthdatePage.xaml',
    'Views/Settings/Privacy/SettingsPrivacyShowProfileAudioPage.xaml': 'Views/Desktop/DesktopPrivacyShowProfileAudioPage.xaml',
    'Views/Settings/Privacy/SettingsPrivacyAutosaveGiftsPage.xaml': 'Views/Desktop/DesktopPrivacyGiftsPage.xaml',
    'Views/Settings/Privacy/SettingsPrivacyAllowPrivateVoiceAndVideoNoteMessagesPage.xaml': 'Views/Desktop/DesktopPrivacyVoicePage.xaml',
    'Views/Settings/Privacy/SettingsPrivacyNewChatPage.xaml': 'Views/Desktop/DesktopPrivacyNewChatPage.xaml',
    'Views/Settings/Privacy/SettingsPrivacyPhonePage.xaml': 'Views/Settings/Privacy/SettingsPrivacyShowPhonePage.xaml',
    'Views/Settings/Popups/SettingsBirthdatePopup.xaml': 'Views/Desktop/DesktopBirthdatePopup.xaml',
    'Views/Settings/Popups/SettingsPersonalChatPopup.xaml': 'Views/Desktop/DesktopPersonalChatPopup.xaml',
    'Views/Popups/ChatTtlPopup.xaml': 'Views/Desktop/DesktopChatTtlPopup.xaml',
    'Controls/ImageCropper.xaml': 'Controls/DesktopImageCropper.xaml',
    'Controls/Cells/StoryCell.xaml': 'Views/Desktop/DesktopStoryResources.xaml',
}
for name in ['AllowCalls', 'AllowP2PCalls', 'AllowChatInvites', 'ShowForwarded', 'ShowPhoto', 'ShowStatus']:
    adapters[f'Views/Settings/Privacy/SettingsPrivacy{name}Page.xaml'] = f'Views/Settings/Privacy/SettingsPrivacy{name}Page.xaml'
project = ET.parse(root / 'Amugram.csproj').getroot()
compiled = {element.attrib['Include'].replace('\\', '/') for element in project.iter() if element.tag.endswith('}Page') and 'Include' in element.attrib}
by_name = {}
for value in compiled:
    by_name.setdefault(Path(value).name, []).append(value)

rows = []
for folder in ['Views', 'Controls']:
    for path in sorted((upstream / folder).rglob('*.xaml')):
        key = path.relative_to(upstream).as_posix()
        target = adapters.get(key)
        candidates = sorted(by_name.get(path.name, []))
        if target and target in compiled:
            status = 'integrated_adapter_requires_device_verification'
            candidates = [target]
        elif candidates:
            status = 'existing_mobile_surface_requires_source_comparison'
        else:
            status = 'not_integrated'
        rows.append(dict(source=key, status=status, candidates=candidates))

document = dict(source_commit=subprocess.check_output(['git', '-C', str(repo), 'rev-parse', 'HEAD'], text=True).strip(),
    meaning='Inventory only: matching filenames do not establish GUI or feature parity.', surfaces=rows)
(here / 'DESKTOP-GUI-INVENTORY.json').write_text(json.dumps(document, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
groups = {}
for row in rows:
    section = '/'.join(row['source'].split('/')[:2])
    groups.setdefault(section, [0, 0, 0])
    index = ['integrated_adapter_requires_device_verification', 'existing_mobile_surface_requires_source_comparison', 'not_integrated'].index(row['status'])
    groups[section][index] += 1
lines = ['# Full Desktop GUI worklist', '', 'Source: `' + document['source_commit'] + '`.', '',
    'A Mobile filename match remains unreviewed until its layout, actions and data are compared with the pinned source. An integrated adapter is not a claim of complete source behavior or successful device testing.', '',
    '| Source section | Explicit adapter | Existing, comparison needed | Missing |', '|---|---:|---:|---:|']
for name, counts in sorted(groups.items()):
    lines.append('| ' + name + ' | ' + ' | '.join(map(str, counts)) + ' |')
lines += ['', 'Machine-readable per-screen worklist: [DESKTOP-GUI-INVENTORY.json](DESKTOP-GUI-INVENTORY.json).',
    'Known adapter gaps and device checks remain in DESKTOP-PORT-STATUS.md and DESKTOP-DEVICE-CHECKLIST.md.', '']
(here / 'DESKTOP-GUI-WORKLIST.md').write_text('\n'.join(lines), encoding='utf-8')
print(f'Inventoried {len(rows)} upstream XAML surfaces; unreviewed matches remain explicitly unreviewed.')
