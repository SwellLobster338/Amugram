# Bundled emoji font and picker validation

Run `py -m pip install fonttools` once, then run `py Tools/Validate-BundledEmojiFonts.py` from the `Amugram` directory. The validator checks the bundled Google Noto and Microsoft Fluent font family names, color tables, selected standalone emoji, family and modifier-sequence GSUB entries, and that ordinary Latin letters remain unmapped for normal UI-font fallback.

`EmojiPickerAdditions-15-to-17.json` records additions derived from Unicode Consortium `emoji-test.txt` 17.0. It contains fully-qualified Unicode 15.0–17.0 picker sequences supported by bundled Noto and the matching skin-tone bases registered for the picker. Current automated coverage is 64 additions and 33 skin-tone bases. The validator checks those additions against the picker source and font cmap/GSUB, including Unicode 17 scalars U+1FAE9 and U+1FAEA.

The check validates font tables and declared sequence coverage. It cannot prove that the Windows 10 Mobile 15063 XAML text renderer applies fallback or shapes every sequence correctly. The bundled Fluent release has less sequence coverage than Noto, so an emoji absent from Fluent may require Noto fallback. Unicode support is tied to the bundled font releases. Final acceptance still needs a Lumia render check with mixed prose, the Gamee description emoji, and representative ZWJ/modifier sequences.
