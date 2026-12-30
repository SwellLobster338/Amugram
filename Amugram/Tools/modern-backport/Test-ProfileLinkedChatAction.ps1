$ErrorActionPreference = 'Stop'

$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$xaml = [xml][IO.File]::ReadAllText((Join-Path $projectRoot 'Views/ProfilePage.xaml'))
$pageCode = [IO.File]::ReadAllText((Join-Path $projectRoot 'Views/ProfilePage.xaml.cs'))
$viewModel = [IO.File]::ReadAllText((Join-Path $projectRoot 'ViewModels/ProfileViewModel.cs'))

function Get-MethodBody([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Method was not found: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Method body was not found: $signature" }
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($open, $i - $open + 1) }
        }
    }
    throw "Unclosed method body: $signature"
}

$ns = [Xml.XmlNamespaceManager]::new($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$action = $xaml.SelectSingleNode("//*[@x:Name='SendMessage']", $ns)
if ($null -eq $action -or $null -eq $action.SelectSingleNode(".//*[@Command='{x:Bind ViewModel.SendMessageCommand}']")) {
    throw 'The profile action must retain its SendMessageCommand route.'
}

$visibility = Get-MethodBody $pageCode 'private void UpdateSendMessageVisibility(Chat chat, SupergroupFullInfo knownFullInfo = null)'
foreach ($required in @('!ViewModel.IsMyProfile && chat != null', 'fullInfo.LinkedChatId != 0', 'Visibility.Visible : Visibility.Collapsed')) {
    if (-not $visibility.Contains($required)) { throw "Profile linked-chat visibility contract is missing: $required" }
}

$execute = Get-MethodBody $viewModel 'private void SendMessageExecute()'
if ($execute -notmatch 'if\s*\(chat\.Type is ChatTypeSupergroup super && super\.IsChannel\)[\s\S]*?fullInfo\.LinkedChatId != 0[\s\S]*?NavigateToChat\(fullInfo\.LinkedChatId\)[\s\S]*?return;[\s\S]*?NavigateToChat\(chat\)') {
    throw 'A channel with a linked discussion must open that chat; a channel without one must not navigate. Regular chat profiles must preserve their normal route.'
}

Write-Output 'PASS: profile discussion action is visible only with a linked chat and follows the linked-chat route.'
