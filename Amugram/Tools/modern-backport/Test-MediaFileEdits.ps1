$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$factory = Get-Content -Raw (Join-Path $root 'Services/Factories/MessageFactory.cs')
$generation = Get-Content -Raw (Join-Path $root 'Services/GenerationService.cs')
foreach ($fragment in @('if (editState == null) return await CreateDocumentAsync(file, true);',
    'file.ToGeneratedAsync(ConversionType.Compress, JsonConvert.SerializeObject(editState))',
    'if (asFile && ttl == 0 && !animated && profile == null && transform == null)',
    'conversion.Transform = true;', 'conversion.Mute = true;')) {
    if (!$factory.Contains($fragment)) { throw "Missing media edit behavior $fragment" }
}
foreach ($fragment in @('!conversion.Transform && !conversion.Mute &&',
    'profile.Audio == null && conversion.Mute && !conversion.Transform')) {
    if (!$generation.Contains($fragment)) { throw "Unsafe video copy shortcut $fragment" }
}
Write-Output 'Media file edit checks passed'