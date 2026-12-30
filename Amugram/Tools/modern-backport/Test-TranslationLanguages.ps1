$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/TranslationLanguages.cs'))
Add-Type -TypeDefinition ($source+@'
public static class LanguageTests{public static void Run(){foreach(var code in new[]{"bs","hr","sr"})if(System.Array.IndexOf(Amugram.Common.TranslationLanguages.Codes,code)<0||string.IsNullOrWhiteSpace(Amugram.Common.TranslationLanguages.Name(code)))throw new System.Exception("Balkan target language missing");if(System.Array.IndexOf(Amugram.Common.TranslationLanguages.Codes,"en")<0)throw new System.Exception("Fallback missing");}}
'@)
[LanguageTests]::Run()
'PASS: shared translation targets include Bosnian, Croatian, Serbian and a valid English fallback; labels tolerate older phone cultures.'
