$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\..\Amugram'
$model = Get-Content -Raw (Join-Path $root 'ViewModels\DialogViewModel.Messages.cs')
$view = Get-Content -Raw (Join-Path $root 'Views\ChatView.xaml.cs')
function Assert-Contract([string] $source, [string] $pattern, [string] $description) {
    if ($source -notmatch $pattern) { throw "Missing contract: $description" }
}
function Section([string] $source, [string] $start, [string] $end) {
    $a = $source.IndexOf($start)
    $b = if ($a -ge 0) { $source.IndexOf($end, $a) } else { -1 }
    if ($a -lt 0 -or $b -lt 0) { throw "Section not found: $start" }
    $source.Substring($a, $b - $a)
}
$keyboard = Section $model 'if (keyboard)' 'var response = await ProtoService.SendAsync(new OpenWebApp'
$main = Section $model 'public async System.Threading.Tasks.Task<bool> OpenBotMainWebAppAsync' 'public async System.Threading.Tasks.Task<bool> OpenBotMenuWebAppAsync'
$menu = Section $model 'public async System.Threading.Tasks.Task<bool> OpenBotMenuWebAppAsync' 'private async System.Threading.Tasks.Task ShowBotMenuOpenErrorAsync'
$click = Section $view 'private async void OpenBotMainApp_Click' 'private object _composerBotMenuService'
$update = Section $view 'private async void UpdateBotMainAppButton' 'private async void Commands_Click'
Assert-Contract $keyboard '(?s)GetWebAppUrl\(bot\.Id, url, parameters\).*?response is WebAppUrl webAppUrl.*?openedUrl = webAppUrl\.Url' 'keyboard URL response type'
Assert-Contract $main 'UserTypeBot bot\) \|\| !bot\.HasMainWebApp' 'confirmed main app bot'
Assert-Contract $main '(?s)GetMainWebApp\(chat\.Id, user\.Id.*?if \(!IsCurrent\(\)\) return true;.*?typeof\(MiniAppPage\)' 'guarded main app navigation'
Assert-Contract $main 'ReferenceEquals\(origin, NavigationService\.Content\)' 'navigation identity'
Assert-Contract $menu '(?s)InternalLinkTypeWebApp.*?InternalLinkTypeMainWebApp.*?MessageHelper\.OpenTelegramUrl.*?new OpenWebApp' 'internal links and ordinary HTTPS menu URLs'
if ($menu -match 'if \(linkType is Error\)') { throw 'Ordinary HTTPS menu URL rejected on classification error' }
Assert-Contract $click '(?s)OpenBotMenuWebAppAsync\(\).*?OpenBotMainWebAppAsync\(\)' 'composer menu then main app routing'
Assert-Contract $update '(?s)GetBotWebAppMenuAsync\(service, userId\).*?TryGetBotMenuWebAppUri\(menu.*?ButtonOpenBotMainApp\.Visibility = Visibility\.Visible' 'menu app visibility'
Assert-Contract $update 'bot\?\.HasMainWebApp == true' 'main app visibility'
Write-Output 'Bot Mini App open source contract passed.'
