param([string]$OutputDirectory = '')
$ErrorActionPreference = 'Stop'
if (!$OutputDirectory) { $OutputDirectory = Join-Path $PSScriptRoot '../../_chat_archives/desktop-icons' }
$names = @('Profile','Appearance','Privacy','Notifications','Data','PowerSaving','Folders','Devices','Language','Advanced','Business','AskQ','FAQ','Tips','PrivacyPolicy')
$files = @((Join-Path $PSScriptRoot 'DesktopIconSnapshot.cs')) + @($names | ForEach-Object { Join-Path $PSScriptRoot "upstream/unigram-desktop-current/Telegram/Assets/Icons/$_.cs" })
$imports = [Collections.Generic.HashSet[string]]::new()
$bodies = foreach ($file in $files) {
    $source = [IO.File]::ReadAllText($file)
    foreach ($match in [regex]::Matches($source, '(?m)^using [^\r\n]+;')) { [void]$imports.Add($match.Value) }
    [regex]::Replace($source, '(?m)^using [^\r\n]+;\r?\n', '')
}
$definition = ($imports -join "`n") + "`n" + ($bodies -join "`n")
$types = Add-Type -TypeDefinition $definition -PassThru -WarningAction SilentlyContinue
$snapshot = $types | Where-Object FullName -eq 'IconSnapshot'
[void][IO.Directory]::CreateDirectory($OutputDirectory)
foreach ($name in $names) {
    $svg = $snapshot::Export($snapshot.Assembly, $name)
    [IO.File]::WriteAllText((Join-Path $OutputDirectory "$name.svg"), $svg, [Text.UTF8Encoding]::new($false))
    "Exported original normal frame: $name"
}
