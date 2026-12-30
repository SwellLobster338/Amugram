$ErrorActionPreference='Stop'
$stream=(Resolve-Path "$PSScriptRoot/../../Amugram/Common/RemoteFileStream.cs").Path
$stubs=(Resolve-Path "$PSScriptRoot/RemoteStreamTestStubs.cs.txt").Path
$real=[IO.File]::ReadAllText($stream)
$fake=[IO.File]::ReadAllText($stubs)
$imports=[regex]::Matches($real+"`n"+$fake,'(?m)^using [^\r\n]+;') | ForEach-Object Value | Select-Object -Unique
$body=[regex]::Replace($real+"`n"+$fake,'(?m)^using [^\r\n]+;','')
Add-Type -TypeDefinition (($imports -join "`n")+"`n"+$body)
[RemoteStreamTests]::Run().GetAwaiter().GetResult()
'PASS: actual RemoteFileStream cursor, independent clones, input-at, EOF, synchronous download completion, covering partial range, cancellation, disposal and failed download.'
