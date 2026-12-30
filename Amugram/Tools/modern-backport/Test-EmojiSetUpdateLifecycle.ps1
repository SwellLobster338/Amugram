$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Services/EmojiSetService.cs')

function Assert-SourceMatch([string] $Pattern, [string] $Description) {
    if ($source -notmatch $Pattern) {
        throw "Missing $Description"
    }
}

Assert-SourceMatch 'lock \(_copyGate\)\s*\{\s*if \(!_copyingFiles.Add\(file.Id\)\)' 'per-file in-flight guard'
Assert-SourceMatch 'finally\s*\{\s*lock \(_copyGate\)\s*\{\s*_copyingFiles.Remove\(file.Id\)' 'in-flight guard release'
Assert-SourceMatch 'Messages response;\s*try\s*\{[^}]*CreateLegacySearchChatMessages[^}]*\}\s*finally\s*\{\s*_protoService.Send\(new CloseChat\(chatId\)\)' 'chat closure on search failure'
Write-Output 'Emoji set update lifecycle source checks passed.'
