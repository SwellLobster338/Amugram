param([string]$Pattern)
Add-Type -AssemblyName System.Reflection.Metadata
$stream = [IO.File]::OpenRead((Join-Path $PSScriptRoot '../../Amugram/bin/ARM/Debug/Telegram.Td.winmd'))
$pe = [System.Reflection.PortableExecutable.PEReader]::new($stream)
try {
    $reader = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
    foreach ($handle in $reader.TypeDefinitions) {
        $type = $reader.GetTypeDefinition($handle)
        $name = $reader.GetString($type.Name)
        if ($name.StartsWith('__') -or $name -notmatch $Pattern) { continue }
        $properties = foreach ($property in $type.GetProperties()) { $reader.GetString($reader.GetPropertyDefinition($property).Name) }
        $constructors = foreach ($methodHandle in $type.GetMethods()) {
            $method = $reader.GetMethodDefinition($methodHandle)
            if ($reader.GetString($method.Name) -ne '.ctor') { continue }
            $parameters = foreach ($parameter in $method.GetParameters()) { $reader.GetString($reader.GetParameter($parameter).Name) }
            $parameters -join ','
        }
        "$name properties: $($properties -join ',') ctor: $($constructors -join ';')"
    }
} finally { $pe.Dispose(); $stream.Dispose() }
