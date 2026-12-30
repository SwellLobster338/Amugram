$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/Settings/AutoDownloadSettings.cs'))
$vmSource = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsDataAutoViewModel.cs'))
$enumStart = $source.IndexOf('    public enum AutoDownloadMode')
$enumEnd = $source.IndexOf('    public enum AutoDownloadChat')
$enumSource = $source.Substring($enumStart, $enumEnd - $enumStart)
$fieldsStart = $source.IndexOf('        private bool _disabled;')
$fieldsEnd = $source.IndexOf('        public bool ShouldDownload(', $fieldsStart)
$fieldsAndMethods = $source.Substring($fieldsStart, $fieldsEnd - $fieldsStart)
$saveStart = $vmSource.IndexOf('            var mode = _type ==')
$saveEnd = $vmSource.IndexOf('            Settings.AutoDownload = preferences;', $saveStart)
$saveBody = $vmSource.Substring($saveStart, $saveEnd - $saveStart)
# Compile actual immutable update methods and actual Wi-Fi save logic, without
# loading ARM32/Windows.Storage assemblies. The constructor only seeds test data.
$code = 'using System; ' + $enumSource + 'public class AutoDownloadSettings {' + $fieldsAndMethods + @'
public AutoDownloadSettings() {}
public static AutoDownloadSettings Seed() {
    return new AutoDownloadSettings {
        _disabled = true, _photos = AutoDownloadMode.All,
        _videos = AutoDownloadMode.All, VoiceMessages = AutoDownloadMode.All,
        _documents = AutoDownloadMode.All, _maximumVideoSize = 123,
        _maximumDocumentSize = 456
    };
}
}
public static class AutoDownloadCheck {
public static AutoDownloadSettings Save(AutoDownloadSettings preferences, AutoDownloadType _type,
    bool _contacts, bool _privateChats, bool _groups, bool _channels, int _limit) {
'@ + $saveBody + @'
return preferences;
}
public static void Run() {
    var cellular = AutoDownloadMode.CellularContacts | AutoDownloadMode.CellularPrivateChats
        | AutoDownloadMode.CellularGroups | AutoDownloadMode.CellularChannels;
    var expected = cellular | AutoDownloadMode.WifiGroups;
    foreach (AutoDownloadType type in Enum.GetValues(typeof(AutoDownloadType))) {
        var value = Save(AutoDownloadSettings.Seed(), type, false, false, true, false, 789);
        var actual = type == AutoDownloadType.Photos ? value.Photos
            : type == AutoDownloadType.Videos ? value.Videos
            : type == AutoDownloadType.Documents ? value.Documents : value.VoiceMessages;
        if (actual != expected) throw new Exception("Cellular/Wi-Fi flags: " + type);
        if (!value.Disabled) throw new Exception("Disabled flag lost: " + type);
        if (type != AutoDownloadType.Photos && value.Photos != AutoDownloadMode.All) throw new Exception("Photo preferences changed");
        if (type != AutoDownloadType.Videos && value.Videos != AutoDownloadMode.All) throw new Exception("Video preferences changed");
        if (type != AutoDownloadType.Documents && value.Documents != AutoDownloadMode.All) throw new Exception("Document preferences changed");
        if (type != AutoDownloadType.VoiceMessages && value.VoiceMessages != AutoDownloadMode.All) throw new Exception("Voice preferences changed");
        if (value.MaximumVideoSize != (type == AutoDownloadType.Videos ? 789 : 123)) throw new Exception("Video limit changed");
        if (value.MaximumDocumentSize != (type == AutoDownloadType.Documents ? 789 : 456)) throw new Exception("Document limit changed");
    }
    if (AutoDownloadSettings.Seed().UpdateDisabled(false).Disabled) throw new Exception("Enable failed");
}
}
'@
Add-Type -TypeDefinition $code
[AutoDownloadCheck]::Run()
Write-Output 'PASS: all four categories preserve cellular flags, disabled state, other categories and size limits'
