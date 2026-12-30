"""Bundle the signed Mobile payload, ARM dependencies and reviewable limitations."""
from pathlib import Path
import hashlib
import sys
import zipfile

here = Path(__file__).resolve().parent
version = sys.argv[1]
packages = here.parents[1] / 'Amugram/AppPackages'
folder = packages / f'Amugram_26.10.6012.{version}_Test'
output = packages / f'Amugram_26.10.6012.{version}_ARM32_Release.zip'
if output.exists():
    raise FileExistsError('A packaged revision already exists. Use a new revision instead of overwriting it: ' + str(output))
payload = folder / f'Amugram_26.10.6012.{version}_arm.appxbundle'
certificate = folder / f'Amugram_26.10.6012.{version}_arm.cer'
files = [(payload, payload.name), (certificate, certificate.name)]
for path in sorted((folder / 'Dependencies/arm').glob('*.appx')):
    files.append((path, 'Dependencies/ARM/' + path.name))
assert len(files) >= 7, 'ARM framework dependencies missing'
for name in ['DESKTOP-PORT-STATUS.md', 'DESKTOP-DEVICE-CHECKLIST.md']:
    files.append((here / name, name))
readme = f'''# Amugram 26.10.6012.{version} — ARM32 Release

Windows 10 Mobile 15063 и новее. Одна сборка со всеми накопленными изменениями.

Для установки используются сертификат издателя, зависимости из Dependencies/ARM
и файл .appxbundle. Если сертификат и зависимости уже установлены, повторно
устанавливать их обычно не требуется. Приложение и сертификат подписаны
CN=SwellLobster338; приватного ключа в архиве нет.

В этой сборке продолжается перенос интерфейса актуального Unigram Desktop:
Business, редактор историй, профиль и конфиденциальность, энергосбережение,
устройства, данные и память, язык и управление ключами доступа.
Это промежуточная сборка переноса, полной совместимости пока нет.

Оставшиеся ограничения перечислены в DESKTOP-PORT-STATUS.md.
Проверки на телефоне — DESKTOP-DEVICE-CHECKLIST.md; покупки и Premium не нужны.
Сборка и проверки пакета не заменяют проверку плавности и нагрева на Lumia.
Существующие ARM32-библиотеки звонков/WebRTC сохранены.
'''
if version == '282':
    readme += '''
В .282 изменён порядок создания страницы настроек после вылета в .281:
страница создаётся явно, модель аккаунта и навигация присоединяются после
инициализации. Для проверки открыть настройки свайпом и через боковое меню,
затем любой вложенный раздел. При повторении ошибки новый лог содержит
отдельную границу SettingsPage.xaml.
'''
checksums = []
with zipfile.ZipFile(output, 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
    for path, name in files:
        assert path.is_file(), path
        assert not name.lower().endswith(('.pfx', '.p12')), name
        archive.write(path, name)
        checksums.append(hashlib.sha256(path.read_bytes()).hexdigest() + '  ' + name)
    archive.writestr(f'README-{version}.md', readme)
    archive.writestr('SHA256.txt', '\n'.join(checksums) + '\n')
with zipfile.ZipFile(output) as archive:
    assert archive.testzip() is None
    for line in archive.read('SHA256.txt').decode().splitlines():
        digest, name = line.split('  ', 1)
        assert hashlib.sha256(archive.read(name)).hexdigest() == digest, name
print('Created and verified:', output)
print('ZIP SHA256:', hashlib.sha256(output.read_bytes()).hexdigest())
