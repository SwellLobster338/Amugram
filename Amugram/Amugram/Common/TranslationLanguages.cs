using System;
using System.Globalization;

namespace Amugram.Common
{
    internal static class TranslationLanguages
    {
        internal static readonly string[] Codes = { "ar", "bg", "bs", "zh", "hr", "cs", "da", "nl", "en", "et", "fi", "fr", "de", "el", "he", "hi", "hu", "id", "it", "ja", "ko", "lv", "lt", "mk", "no", "pl", "pt", "ro", "ru", "sr", "sk", "sl", "es", "sv", "tr", "uk", "vi" };
        internal static string Name(string code)
        {
            // These neutral cultures are absent on some W10M installations.
            if (code == "bs") return "Bosanski";
            if (code == "hr") return "Hrvatski";
            if (code == "sr") return "Srpski / Српски";
            try { return new CultureInfo(code).NativeName; }
            catch (CultureNotFoundException) { return code; }
        }
    }
}
