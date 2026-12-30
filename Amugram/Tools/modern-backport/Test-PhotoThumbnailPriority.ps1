$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/PhotoContent.xaml.cs')
$start = $source.IndexOf('private void UpdateThumbnail(')
$end = $source.IndexOf('public bool IsValid(', $start)
$method = $source.Substring($start, $end - $start)
$guard = $method.IndexOf('if (_textureFileId != 0 && HasTextureImage()) return;')
$assignment = $method.IndexOf('Texture.Background = new ImageBrush')
if ($guard -lt 0 -or $assignment -lt $guard) { throw 'Late thumbnail can overwrite the full photo.' }
if (-not $source.Contains('_textureFileId = 0;')) { throw 'Rebinding must clear full-image ownership.' }
'Photo thumbnail priority contracts passed.'
