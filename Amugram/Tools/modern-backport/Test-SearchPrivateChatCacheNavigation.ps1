$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs')))
$start = $source.IndexOf('if (item is User user)', $source.IndexOf('public async void Navigate(object item)'))
$end = $source.IndexOf('if (item is Chat chat)', $start)
if ($start -lt 0 -or $end -le $start) { throw 'User search navigation was not found.' }
$route = $source.Substring($start, $end - $start)
$cache = $route.IndexOf('_cacheService.TryGetChatFromUser(user.Id, out Chat cachedChat)')
$use = $route.IndexOf('item = cachedChat')
$request = $route.IndexOf('await ViewModel.ProtoService.SendAsync(new CreatePrivateChat(user.Id, false))')
if ($cache -lt 0 -or $use -le $cache -or $request -le $use -or -not $route.Contains('else')) {
    throw 'Cached private chats must be opened before requesting CreatePrivateChat on a miss.'
}
'PASS: user search opens cached private chats before requesting a new chat.'
