$ErrorActionPreference = 'Stop'

# Compatibility alias retained for existing focused-check scripts.
& (Join-Path $PSScriptRoot 'Test-DeviceStorageCapacityDisplay.ps1')
