$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
[xml]$page = Get-Content -LiteralPath (Join-Path $project 'Amugram/Views/ChatView.xaml') -Raw
$source = Get-Content -LiteralPath (Join-Path $project 'Amugram/Views/ChatView.xaml.cs') -Raw
$ns = [System.Xml.XmlNamespaceManager]::new($page.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$states = @{
    PinnedEmpty = 'type == DialogType.Pinned && itemCount == 0 && !isLoading'
    PinnedLoading = 'type == DialogType.Pinned && itemCount == 0 && isLoading'
    ScheduledEmpty = 'type == DialogType.ScheduledMessages && itemCount == 0 && !isLoading && isLastSliceLoaded == true'
    ScheduledLoading = 'type == DialogType.ScheduledMessages && itemCount == 0 && isLoading'
}
foreach ($state in $states.Keys) {
    $node = $page.SelectSingleNode("//*[@x:Name='${state}State']", $ns)
    if (!$node -or $node.GetAttribute('Load', $ns.LookupNamespace('x')) -notmatch "Is${state}Visible\(") {
        throw "$state must be loaded on demand."
    }
    if ($source -notmatch [regex]::Escape("return $($states[$state]);")) {
        throw "$state condition changed."
    }
}
'PASS: pinned and scheduled state trees load only when needed.'
