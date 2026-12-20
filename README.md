# Amugram

Amugram is an independent, open-source Telegram client for Windows 10 Mobile, targeting build 15063 and ARM32. It is based on Unigram Mobile, Unigram, and TDLib. It is not an official Telegram application and is not endorsed by Telegram.

## Project layout

- `Amugram/Amugram/` — UWP application, UI, resources, and package manifest.
- `Amugram/Amugram.Native*` — native media and helper components.
- `Amugram/Telegram.Native.Calls/` — native calling integration.
- `Unigram/` — upstream Unigram Mobile source and supporting projects.

## Build

Open `Amugram/Amugram.sln` in Visual Studio with the UWP and ARM32 C++ components installed. This solution includes the app, native media, and calling projects. See [BUILD.md](BUILD.md) for prerequisites and the batch build workflow.

Before building, copy `Amugram/Amugram/Constants.Secret.cs.example` to `Constants.Secret.cs` in the same folder and enter the Telegram API credentials for your application. Keep that local file private; it is excluded by `.gitignore`.

## Privacy

See the [Amugram Privacy Policy](PRIVACY-POLICY.md) for the data handled by the app and its third-party services.

## Upstream and license

Amugram retains the upstream license and attribution notices. See [LICENSE](LICENSE), [Unigram Mobile](https://github.com/SwellLobster338/UnigramMobile), and [Unigram](https://github.com/UnigramDev/Unigram).
