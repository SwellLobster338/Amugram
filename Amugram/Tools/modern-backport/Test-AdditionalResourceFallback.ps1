$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot '../../Amugram'

function Get-Method([string]$path, [string]$signature) {
    $source = [IO.File]::ReadAllText((Join-Path $app $path))
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing production method '$signature' in $path." }
    $brace = $source.IndexOf('{', $start)
    $depth = 1
    for ($end = $brace + 1; $end -lt $source.Length; $end++) {
        if ($source[$end] -eq '{') { $depth++ }
        if ($source[$end] -eq '}') { $depth-- }
        if ($depth -eq 0) { return $source.Substring($start, $end - $start + 1) }
    }
    throw "Unclosed production method '$signature' in $path."
}

function Read-Additional([string]$culture, [string]$key) {
    $xml = New-Object System.Xml.XmlDocument
    $xml.Load((Join-Path $app "Strings/$culture/Additional.resw"))
    $entries = $xml.SelectNodes("/root/data[@name='$key']/value")
    if ($entries.Count -ne 1 -or [string]::IsNullOrWhiteSpace($entries[0].InnerText)) {
        throw "Expected one nonempty $culture Additional.resw string '$key'."
    }
    return $entries[0].InnerText
}

$getString = Get-Method 'Services/LocaleService.cs' 'public string GetString(string key)'
$converter = Get-Method 'Views/Settings/SettingsDataAndStoragePage.xaml.cs' 'private string ConvertFilesDirectory(string path)'
$test = @'
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Amugram.Services;
using Windows.ApplicationModel.Resources.Core;

namespace Windows.ApplicationModel.Resources.Core
{
    class ResourceContext
    {
        public IList<string> Languages { get; set; }
        public static ResourceContext GetForViewIndependentUse() { return new ResourceContext(); }
        public ResourceContext Clone() { return new ResourceContext(); }
    }

    class ResourceCandidate { public string ValueAsString { get; set; } }
    class ResourceMap
    {
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
        public ResourceCandidate GetValue(string path, ResourceContext context)
        {
            foreach (var language in context.Languages)
            {
                string text;
                if (Values.TryGetValue(language + ":" + path, out text))
                    return new ResourceCandidate { ValueAsString = text };
            }
            return null;
        }
    }

    class ResourceManager
    {
        public static readonly ResourceManager Current = new ResourceManager();
        public ResourceMap MainResourceMap { get; set; } = new ResourceMap();
    }
}

namespace Amugram.Services
{
    class ResourceLoader
    {
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
        public string GetString(string key) { string text; return Values.TryGetValue(key, out text) ? text : null; }
    }
    class GetLanguagePackString { public GetLanguagePackString(params string[] args) {} }
    class LanguagePackStringValueOrdinary { public string Value { get; set; } }
    static class Client { public static object Execute(object request) { return null; } }
    static class Constants { public const string AppDisplayName = "Amugram"; }

    class LocaleService
    {
        public static LocaleService Current = new LocaleService();
        public string _languageCode, _languagePlural;
        private readonly string _languagePath = "test";
        private readonly ResourceLoader _loader = new ResourceLoader();
        public readonly ResourceLoader _loaderAdditional = new ResourceLoader();
        private readonly ConcurrentDictionary<string, string> _additionalStrings = new ConcurrentDictionary<string, string>();
        private readonly ConcurrentDictionary<string, ResourceContext> _additionalContexts = new ConcurrentDictionary<string, ResourceContext>();
        private Dictionary<string, string> GetLanguagePack(string code) { return new Dictionary<string, string>(); }
        private string GetValue(string value) { return value; }
        __GET_STRING__
    }
}

namespace Strings { static class Resources { public const string Default = "Default badge"; } }

public class AdditionalResourceProbe
{
    __CONVERTER__

    public static void Run(string passkeysRu, string folderRu, string passkeysEn, string folderEn)
    {
        var probe = new AdditionalResourceProbe();
        var service = LocaleService.Current;
        var map = ResourceManager.Current.MainResourceMap.Values;
        map["ru:Additional/LoginPasskeys"] = passkeysRu;
        map["en:Additional/LoginPasskeys"] = passkeysEn;
        map["ru:Additional/DesktopTemporaryFolder"] = folderRu;
        map["en:Additional/DesktopTemporaryFolder"] = folderEn;
        service._languageCode = "ru-Custom";
        service._languagePlural = "ru";
        Check(service.GetString("Additional.LoginPasskeys") == passkeysRu, "selected Russian language fallback");
        Check(probe.ConvertFilesDirectory(null) == folderRu, "Russian download folder badge");
        Check(service.GetString("Desktop.TemporaryFolder") == folderRu, "desktop fallback into Additional map");
        service._languageCode = "unavailable";
        service._languagePlural = null;
        Check(service.GetString("Additional.LoginPasskeys") == passkeysEn, "English fallback after changing language");
        Check(probe.ConvertFilesDirectory("") == folderEn, "English download folder badge");
        service._loaderAdditional.Values["Unqualified"] = "Named loader";
        Check(service.GetString("Additional.Unqualified") == "Named loader", "default loader fallback after missing candidate");
        Check(service.GetString("Additional.Absent") == "", "absent candidate must return an empty string without throwing");
        ResourceManager.Current.MainResourceMap = null;
        service._languageCode = "another-language";
        Check(service.GetString("Additional.Unqualified") == "Named loader", "default loader fallback after missing map");
        Check(probe.ConvertFilesDirectory(null) == Strings.Resources.Default, "badge fails safely without an available map or value");
        Check(probe.ConvertFilesDirectory(@"D:\Media") == @"D:\Media", "stored path display must survive unchanged");
    }

    private static void Check(bool success, string scenario)
    {
        if (!success) throw new Exception(scenario);
    }
}
'@

Add-Type -TypeDefinition ($test.Replace('__GET_STRING__', $getString).Replace('__CONVERTER__', $converter)) -CompilerOptions '/langversion:7.3'
[AdditionalResourceProbe]::Run((Read-Additional 'ru' 'LoginPasskeys'), (Read-Additional 'ru' 'DesktopTemporaryFolder'),
                               (Read-Additional 'en' 'LoginPasskeys'), (Read-Additional 'en' 'DesktopTemporaryFolder'))
Write-Output 'PASS: actual resource lookup and download badge converter with EN/RU strings, language changes, missing candidates/map, default loader, and stored path.'
