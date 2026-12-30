# TDLib source branch preparation

A local independent TDLib checkout is prepared at
`E:/amugram/staging/amugram-tdlib-source` on branch
`amugram/tdlib-1.8.72`, pointing to upstream
`13dc0eb1222c037858df722cb0141ec436bb23b2`. It is clean and has
not been published. The existing dirty TDLib development checkout was left intact.

The branch contains upstream source and its license. Client integration and
build wrappers are in this repository under `Amugram/Tools/modern-backport`.
The ARM 1.8.72 procedure and vcpkg pin are in `TDLIB-ARM72-BUILD.md`.
The x64 CI producer currently targets 1.8.67, as documented in
`X64_TDLIB_BUILD.md`. These are distinct runtime versions. Do not mix
their generated WinMD and DLL files or downgrade an existing database.

To reproduce the source checkout from upstream on a new machine:

    git clone https://github.com/tdlib/td.git td
    git -C td checkout -b amugram/tdlib-1.8.72 13dc0eb1222c037858df722cb0141ec436bb23b2
    git -C td status --short

Before release, validate the generated ARM runtime and wrapper against the
client and run the native and application integration checks. Source checkout
preparation alone does not establish a successful release build. Preserve
upstream license and attribution when hosting the separate branch.

# Подготовка ветки TDLib

Создана отдельная локальная копия с веткой `amugram/tdlib-1.8.72` на
ревизии `13dc0eb1222c037858df722cb0141ec436bb23b2`. Ветка содержит
исходники и лицензию upstream. Публикация не выполнялась. Обёртки и
инструкции сборки находятся в основном репозитории. ARM и x64 сейчас
используют разные версии, см. документы выше. Проверка готовности
сгенерированных DLL и WinMD выполняется отдельно.
