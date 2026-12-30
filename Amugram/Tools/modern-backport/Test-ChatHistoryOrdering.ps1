$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.cs') -Raw
$start = $source.IndexOf('public async Task LoadMessageSliceAsync(')
$end = $source.IndexOf('await ProcessMessagesAsync(chat, replied);', $start)
if ($start -lt 0 -or $end -lt $start) { throw 'History slice not found' }
$slice = $source.Substring($start, $end - $start)
foreach ($token in @('messagesValue[i - 1].Id <= messagesValue[i].Id', 'descending = false', 'i = messagesValue.Count - 1; i >= 0; i--', 'replied.Add(_messageFactory.Create(this, messagesValue[i]))', 'messagesValue.OrderBy(x => x.Id).Select(x => _messageFactory.Create(this, x)).ToList()')) { if (-not $slice.Contains($token)) { throw "Missing $token" } }
'History ordering contract passed'