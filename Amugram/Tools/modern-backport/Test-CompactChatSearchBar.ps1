#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$x = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatSearchBar.xaml') -Raw
[xml]$doc = $x
$top = $doc.SelectSingleNode("//*[@*[local-name()='Name']='TopPanel']")
if (!$top) { throw 'Search panel missing.' }
foreach ($name in @('Field','SearchPrevious','SearchNext','CloseButton','QueryButton','ToolsPanel')) {
 if (!$top.SelectSingleNode(".//*[@*[local-name()='Name']='$name']")) { throw "Missing $name" }
}
$field = $top.SelectSingleNode(".//*[@*[local-name()='Name']='Field']")
$query = $top.SelectSingleNode(".//*[@*[local-name()='Name']='QueryButton']")
$panel = $top.SelectSingleNode(".//*[@*[local-name()='Name']='SearchPanel']")
if ($field.GetAttribute('Grid.Column') -ne '1' -or $query.GetAttribute('Grid.Column') -ne '0' -or $panel.GetAttribute('CornerRadius') -ne '20') { throw 'Search field alignment missing.' }
foreach ($command in @('FilterByMember_Click','FilterByMedia_Click','DateFilterItem')) {
 if ($x -notmatch $command) { throw "Missing filter $command" }
}
$c = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatSearchBar.xaml.cs') -Raw
if ($c -notmatch 'DateFilterItem.Command = viewModel.Dialog.JumpDateCommand' -or $c -notmatch 'MemberFilterItem.Visibility') { throw 'Filter state binding missing.' }
if ($x -notmatch '<MenuFlyout>' -or $x -match 'Target="SearchPanel\.\(Grid.Row\)"') { throw 'Single-row overflow missing.' }
if ([regex]::Matches($x,'Glyph="&#xE721;"').Count -ne 1) { throw 'Duplicate search icon.' }
$style = $doc.SelectSingleNode("//*[@*[local-name()='Key']='MobileChatSearchTextBoxStyle']")
if (!$style -or !$style.SelectSingleNode("./*[local-name()='Setter' and @Property='Padding' and @Value='2,6,4,6']")) { throw 'Text and placeholder must share symmetric vertical padding.' }
foreach ($name in @('QueryButton','SearchPrevious','SearchNext','CloseButton')) {
 $button=$top.SelectSingleNode(".//*[@*[local-name()='Name']='$name']")
 if ($button.GetAttribute('Height') -ne '40' -or $button.GetAttribute('Width') -ne '40' -or $button.GetAttribute('Radius') -ne '20') { throw "Inconsistent button bounds $name" }
}
Write-Output 'PASS: centered search text, equal button bounds and filter overflow.'
