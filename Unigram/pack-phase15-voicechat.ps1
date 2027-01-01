$Root = "C:\Projects\UnigramMobile\Unigram"
$Src  = Join-Path $Root "Unigram"
$Tmp  = Join-Path $env:TEMP "UnigramPhase15VoiceChat"
$Out  = Join-Path $Root "Unigram-phase15-voicechat-source.zip"

Remove-Item $Tmp -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $Tmp -Force | Out-Null

function Copy-SafeFile([string]$FullPath, [string]$Base, [string]$DestBase) {
    if (-not (Test-Path $FullPath -PathType Leaf)) { return }
    if ($FullPath -match '\\bin\\|\\obj\\|\\AppPackages\\|\\.vs\\') { return }
    $n = Split-Path $FullPath -Leaf
    if ($n -eq 'Constants.Secret.cs' -or $n -like '*.pfx' -or $n -like '*.key') { return }
    $rel = $FullPath.Substring($Base.Length).TrimStart('\')
    $dst = Join-Path $DestBase $rel
    New-Item -ItemType Directory -Path (Split-Path $dst) -Force | Out-Null
    Copy-Item $FullPath $dst -Force
}

$Dest = Join-Path $Tmp "Unigram"
New-Item -ItemType Directory -Path $Dest -Force | Out-Null

$Exact = @(
    'Views\ChatView.xaml','Views\ChatView.xaml.cs',
    'Views\VoIPPage.xaml','Views\VoIPPage.xaml.cs',
    'ViewModels\DialogViewModel.cs','ViewModels\ProfileViewModel.cs',
    'Services\ProtoService.cs','Services\IProtoService.cs',
    'Common\TdExtensions.cs','Unigram.csproj'
)
foreach ($r in $Exact) {
    $p = Join-Path $Src $r
    if (Test-Path $p) { Copy-SafeFile $p $Src $Dest }
}

Get-ChildItem $Src -Recurse -File -Include *.cs,*.xaml | Where-Object {
    $_.Name -match 'Call|VoIP|GroupCall|VideoChat|VoiceChat|Participant|Audio|Microphone|Speaker'
} | ForEach-Object { Copy-SafeFile $_.FullName $Src $Dest }

# Native/project-side libraries and wrappers used by calls.
$SolutionRoot = $Root
$NativeRoots = @(
    (Join-Path $SolutionRoot 'Unigram.Native'),
    (Join-Path $SolutionRoot 'Libraries\libtgvoip')
)
foreach ($nr in $NativeRoots) {
    if (-not (Test-Path $nr)) { continue }
    $name = Split-Path $nr -Leaf
    $dd = Join-Path $Tmp $name
    New-Item -ItemType Directory -Path $dd -Force | Out-Null
    Get-ChildItem $nr -Recurse -File | Where-Object {
        $_.FullName -notmatch '\\bin\\|\\obj\\|\\AppPackages\\|\\.vs\\' -and
        $_.Name -notlike '*.pfx' -and $_.Name -ne 'Constants.Secret.cs'
    } | ForEach-Object { Copy-SafeFile $_.FullName $nr $dd }
}

Remove-Item $Out -Force -ErrorAction SilentlyContinue
Compress-Archive -Path "$Tmp\*" -DestinationPath $Out -CompressionLevel Optimal
Remove-Item $Tmp -Recurse -Force
Write-Host "READY: $Out" -ForegroundColor Green
