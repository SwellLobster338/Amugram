$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
if ($source -notmatch 'private readonly TextBox _search = new TextBox \{[^}]*MinHeight = 44[^}]*Padding = new Thickness\(12, 6, 12, 6\)') {
    throw 'Topic History search field must have a phone-sized 44-DIP touch target and usable horizontal padding.'
}
if ($source -notmatch 'AutomationProperties\.SetName\(_search, _search\.PlaceholderText\)') {
    throw 'The Topic History search field must expose its localized purpose to screen readers.'
}
if ($source -notmatch 'Compact\(search, Symbol\.Find\); Compact\(refresh, Symbol\.Refresh\)') {
    throw 'The existing 48-DIP search and refresh touch actions must remain.'
}
if ($source -notmatch '_items\.ItemClick \+= async \(s, e\) => await OpenMessageAsync') {
    throw 'The history row tap-to-open route must remain separate from search controls.'
}
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') { throw 'The change uses syntax newer than C# 7.3.' }
'PASS: Topic History search has a 44-DIP accessible phone target; 48-DIP actions and message row navigation remain intact.'
