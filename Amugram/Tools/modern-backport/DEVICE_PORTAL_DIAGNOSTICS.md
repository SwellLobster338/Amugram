# Диагностика Lumia через Windows Device Portal

## Подключение и адрес

На этой рабочей станции Device Portal Lumia доступен по адресу http://127.0.0.1:10080 при подключённом WpMirror. Проверь доступность:

```powershell
$base = 'http://127.0.0.1:10080'
Invoke-RestMethod "$base/api/app/packagemanager/packages" -TimeoutSec 10
```

Если запрос не проходит, проверь соединение через WpMirror командой `E:\amugram\Tools\LumiaControl.ps1 -Action Info` и доступность Device Portal. Не выдумывай другой адрес и не переключай устройство без необходимости.

## Получить установленный package full name

```powershell
$packages = (Invoke-RestMethod "$base/api/app/packagemanager/packages" -TimeoutSec 15).InstalledPackages
$app = $packages | Where-Object { $_.Name -eq 'Amugram' } | Sort-Object { $_.Version.Revision } -Descending | Select-Object -First 1
$app | Select-Object Name, PackageFullName, Version | Format-List
$package = $app.PackageFullName
```

Не подставляй старый package name, если установлена другая ревизия. В журнал записывай полный package name и время UTC.

## Проверить включение сбора дампов

Для текущего установленного пакета включи сбор user-mode dumps:

```powershell
$encodedPackage = [Uri]::EscapeDataString($package)
Invoke-WebRequest -Method Post "$base/api/debug/dump/usermode/crashcontrol?packageFullName=$encodedPackage" -TimeoutSec 15
Invoke-RestMethod "$base/api/debug/dump/usermode/crashcontrol?packageFullName=$encodedPackage" -TimeoutSec 15
```

Windows Mobile может вернуть 4xx/501 для части API. Запиши код и endpoint, продолжай с доступными журналами, не утверждай, что дампы включены, если GET это не подтвердил.

## После падения приложения

Сначала сохрани старые данные и список дампов. Сразу после падения выполни:

```powershell
$dumps = Invoke-RestMethod "$base/api/debug/dump/usermode/dumps" -TimeoutSec 15
$dumps | ConvertTo-Json -Depth 8 | Set-Content 'E:\amugram\Logs\device-dumps.json' -Encoding UTF8
$dumps
```

Найди в ответе объект для `$package`, запиши имя дампа и размер. Скачай нужный дамп:

```powershell
$fileName = '<точное имя файла из ответа Device Portal>'
$encodedFile = [Uri]::EscapeDataString($fileName)
$uri = "$base/api/debug/dump/usermode/crashdump?packageFullName=$encodedPackage&fileName=$encodedFile"
Invoke-WebRequest $uri -OutFile "E:\amugram\Logs\$fileName" -TimeoutSec 120
```

Открой `.dmp` в WinDbg или Visual Studio. Сопоставь timestamp, package version, exception, thread и stack с `PortLastUnhandled.txt`, `PortStartup.txt`, `tdlib_log.txt`, `tgcalls.txt` или `tgcalls_group.txt`. Не удаляй дамп с телефона после скачивания, пока анализ не завершён.

## Скачать журнал приложения

Список файлов LocalState:

```powershell
$encodedPackage = [Uri]::EscapeDataString($package)
$filesUri = "$base/api/filesystem/apps/files?knownfolderid=LocalAppData&packagefullname=$encodedPackage&path=%5CLocalState"
$files = Invoke-RestMethod $filesUri -TimeoutSec 20
$files.Items | Select-Object Name, FileSize, DateCreated, Type
```

Скачай выбранный файл:

```powershell
$name = 'PortLastUnhandled.txt'
$encodedName = [Uri]::EscapeDataString($name)
$fileUri = "$base/api/filesystem/apps/file?knownfolderid=LocalAppData&packagefullname=$encodedPackage&path=%5CLocalState&filename=$encodedName"
Invoke-WebRequest $fileUri -OutFile "E:\amugram\Logs\device-$($app.Version.Revision)-$name" -TimeoutSec 30
```

Для startup trace используй готовый скрипт:

```powershell
& 'E:\amugram\Projects\UnigramMobile\Amugram\Tools\modern-backport\Get-DeviceStartupTrace.ps1' -PackageFullName $package -Launch -OutputPath "E:\amugram\Logs\device-$($app.Version.Revision)-startup.txt"
```

В trace проверяй `Main.xaml.done`, `Main.initialize.done`, `Conn:Ready`, `UnhandledException`, `trace=failure` и HRESULT. Отсутствие crash dump не означает, что приложение не падало. Проверь `PortLastUnhandled.txt` и время обновления файла.

## Установка и кадры

Перед развёртыванием ARM bundle проверь идентичность пакета. Не удаляй приложение и не очищай LocalState:

```powershell
& 'E:\amugram\Projects\UnigramMobile\Amugram\Tools\modern-backport\Get-LumiaDeployPreflight.ps1' -BundlePath '<абсолютный путь к ARM appxbundle>'
```

`update` допустим только при `Action=update`: PFN установленного пакета совпадает с целевым. При `Action=install` это отдельная установка, она не переносит данные старого PFN и может быть отклонена устройством. Проверь причину различия до развёртывания. При ошибке preflight остановись; не заменяй проверку удалением старого пакета.

Для совпадающего PFN:

```powershell
& 'C:\Program Files (x86)\Windows Kits\10\bin\10.0.18362.0\x86\WinAppDeployCmd.exe' update -file '<абсолютный путь к ARM appxbundle>' -ip 127.0.0.1
```

После установки снова получи package full name и startup trace. Для скриншотов и касаний используй существующий `E:\amugram\Tools\LumiaControl.ps1`. Он управляет WpMirror. Не называй его снимок скриншотом Device Portal.

Не записывай в общие логи пароль или учётные данные Device Portal, push-секреты, содержимое личных сообщений или токены Mini Apps. Перед передачей журналов проверь их на секреты.

## Live WebView / EdgeHTML diagnostics

The Windows Phone Device Portal exposes ETW provider metadata at `GET /api/etw/providers` and live ETW events through the WebSocket endpoint `/api/etw/session/realtime`. This Lumia returned 609 registered providers, including `Microsoft-WindowsPhone-IE-WebBrowserControl-Provider` and `Microsoft-JScript`; a bounded 10-second WebSocket probe connected successfully. ETW is live-only: it cannot recover the Alius `.19` navigation after it has already happened.

For the next reproduction, start `Capture-MiniAppWebViewEtw.ps1` before opening Alius. It listens only to those two providers and retains event identity, timestamp, PID and numeric status/error fields. Free-form payloads are discarded to keep URLs, Mini App start parameters, page text and script contents out of the output. A zero-event capture is inconclusive; the providers may not report the failure class, or the event may predate the subscription.

`GET /api/resourcemanager/processes` currently reports `Amugram.exe` but no separate browser process. WER report endpoints are documented for Desktop/HoloLens/IoT, not Windows Mobile; this Lumia returned 404 for `/api/wer/reports` and `/api/wer/report/files`. The user-mode dump list is available, but at the `.19` check it contained only old Amugram dumps for `.2` and `.1`, not `.19`. Do not treat those old dumps as evidence for the current navigation.
