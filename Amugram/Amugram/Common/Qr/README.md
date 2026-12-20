# Managed QR encoder used for login

Source: https://github.com/manuelbl/QrCodeGenerator/tree/871a390fc841b39ba020a2a6de11518be6850093
Version: v1.6.1, MIT license (Manuel Bleichenbacher and Project Nayuki).

Vendored encoding sources only; no new native binaries or runtime packages.
System.Drawing imports and image/SVG export methods were removed from QrCode.cs.
BitArray.Clone was replaced with its copy constructor for the UWP reference API.

Amugram.Controls.QrCode renders login tokens to an opaque black/white
WriteableBitmap with four modules of quiet zone and no center replacement.
Other kinds of QR links retain the previous renderer. Tokens are case sensitive.
The login logo overlay is disabled. Test-QrPixels.ps1 exercises the actual pixel
generation code; Test-QrDecode.py decodes its output independently using ZXing.
