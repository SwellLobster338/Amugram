$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
$start = $source.IndexOf('private static async System.Threading.Tasks.Task<UIElement> BuildPreparedMiniAppContentAsync(')
$end = $source.IndexOf('private static UIElement BuildPreparedMediaLabel(', $start)
if ($start -lt 0) { throw 'Prepared message handler missing' }
if ($end -lt 0) { $end = $source.Length }
$slice = $source.Substring($start, $end - $start)
foreach ($token in @('message.Content is MessageText text', 'IsHitTestVisible = false', 'TextBlockHelper.SetFormattedText(block, text.Text)')) { if (-not $slice.Contains($token)) { throw "Missing $token" } }
foreach ($token in @('BuildPreparedMiniAppPreviewAsync(preview, service, Current, cancellation.Token)', 'Content = formattedPreview', 'confirmation.ShowAsync()')) { if (-not $source.Contains($token)) { throw "Missing $token" } }
'Formatted preview contract passed'
