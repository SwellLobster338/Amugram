# TDLib 1.8.72 ARM32 / UWP

## English

The upstream TDLib revision is `13dc0eb1222c037858df722cb0141ec436bb23b2`. Build the native library separately from the client. The tested configuration used Visual Studio 2022 C++/CX, Windows SDK 10.0.18362.0, CMake 4.5.1 and vcpkg revision `5ddd7f02689b7c5aab78711d77f61db5d2e5e79c` with the `arm-uwp` triplet. Install ARM C++ tools and UWP support through Visual Studio Installer.

From a directory chosen for dependencies, prepare clean checkouts:

```powershell
git clone https://github.com/tdlib/td.git td
git -C td checkout 13dc0eb1222c037858df722cb0141ec436bb23b2
git clone https://github.com/microsoft/vcpkg.git vcpkg
git -C vcpkg checkout 5ddd7f02689b7c5aab78711d77f61db5d2e5e79c
& .\vcpkg\bootstrap-vcpkg.bat
& .\vcpkg\vcpkg.exe install openssl:arm-uwp zlib:arm-uwp
```

From the client repository, run the script with absolute paths:

```powershell
& .\Amugram\Tools\modern-backport\Build-TdlibArm72.ps1 -SourceDirectory 'C:\deps\td' -BuildDirectory 'C:\deps\td-build-arm' -VcpkgDirectory 'C:\deps\vcpkg' -CMake 'cmake'
```

The script configures WindowsStore ARM and builds the Release `tddotnet` target. Inspect the resulting DLL architecture with `dumpbin /headers` and compare the generated WinMD and API schema with the managed client before packaging. Preserve upstream licenses and dependency notices. This script has not been run from a clean checkout yet. Native calls, media libraries and signing are separate build inputs.

TDLib database version 15 cannot be safely downgraded to the previous version 14 runtime. Validate migration and recovery using a disposable copy and a cold backup before updating an existing account.

## Русский

Используйте Visual Studio 2022 с C++/CX, ARM32 и UWP, Windows SDK 10.0.18362.0, CMake 4.5.1 и PowerShell 7.2+. В командах выше указаны точные ревизии TDLib и vcpkg. Установите зависимости и запустите скрипт с абсолютными путями. Он проверит ревизию TDLib, настроит сборку WindowsStore ARM и соберёт Release `tddotnet`.

Проверьте архитектуру DLL через `dumpbin /headers`, сравните WinMD и схему API с клиентом. Чистая сборка по этому скрипту ещё не проверена. Библиотеки звонков, медиа и подпись готовятся отдельно. Сохраните лицензии и уведомления зависимостей.

Перед обновлением существующего аккаунта сделайте холодную резервную копию и проверьте миграцию и восстановление на отдельной копии. Версия базы TDLib 15 несовместима с безопасным откатом на runtime версии базы 14.
