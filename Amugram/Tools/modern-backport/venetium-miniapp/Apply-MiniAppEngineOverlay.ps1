[CmdletBinding(SupportsShouldProcess=$true)]
param(
    [Parameter(Mandatory=$true)][string]$SourceRoot,
    [switch]$Apply,
    [string]$BackupDirectory
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $SourceRoot).Path
$version = Get-Content -LiteralPath (Join-Path $root 'chrome\VERSION') -Raw
foreach ($part in @('MAJOR=150','MINOR=0','BUILD=7871','PATCH=222')) {
    if ($version -notmatch "(?m)^$part\r?$") { throw "Unexpected Chromium version: missing $part" }
}
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
$files = @()
foreach ($entry in $manifest.PSObject.Properties) {
    $relative = $entry.Name
    if (($relative -notmatch '^venetium_w10m/[a-zA-Z0-9_./-]+$' -and
         $relative -notin @('media/gpu/windows/d3d11_video_decoder_wrapper.cc','media/gpu/windows/d3d11_copying_texture_wrapper.cc','gpu/command_buffer/service/gr_shader_cache.cc','components/viz/service/frame_sinks/external_begin_frame_source_w10m.cc','components/subresource_filter/core/common/document_subresource_filter.cc','media/renderers/video_renderer_impl.cc','base/process/process_win.cc','base/debug/debugger_win.cc','build/toolchain/win/setup_toolchain.py','build/config/win/visual_studio_version.gni','third_party/blink/renderer/core/scroll/scrollbar_theme_aura.cc','net/proxy_resolution/win/windows_system_proxy_resolution_service.cc','cc/BUILD.gn','cc/resources/resource_pool.cc','cc/resources/resource_pool_memory_stats.h','services/network/public/cpp/loading_params.cc','net/http/http_network_transaction.cc','cc/tiles/image_decode_cache_utils.cc','base/threading/platform_thread_win.cc','services/viz/public/cpp/gpu/context_provider_command_buffer.cc','components/discardable_memory/client/client_discardable_shared_memory_manager.cc','base/memory/platform_shared_memory_mapper_win.cc','base/memory/platform_shared_memory_mapper_stats.h','third_party/blink/public/web/web_image_cache.h','third_party/blink/renderer/core/exported/web_image_cache.cc','gpu/command_buffer/client/cmd_buffer_helper.cc','gpu/command_buffer/client/implementation_base.cc')) -or
        $relative.Contains('..')) { throw "Invalid manifest path: $relative" }
    $source = Join-Path (Join-Path $PSScriptRoot 'overlay') $relative
    $target = Join-Path $root $relative
    if ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $entry.Value) { throw "Hash mismatch: $relative" }
    $same = (Test-Path -LiteralPath $target -PathType Leaf) -and ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -eq $entry.Value)
    if ($relative -eq 'base/threading/platform_thread_win.cc' -and !$same) {
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne '3559EC4A2E8FA53F1F2B0D0E1EA59CAB4545E7CB3F2B869974B89866AE19F375') {
            throw 'Unexpected upstream Windows thread implementation revision.'
        }
    }
    if ($relative -in @('third_party/blink/public/web/web_image_cache.h','third_party/blink/renderer/core/exported/web_image_cache.cc') -and !$same) {
        $upstreamHashes = @{
            'third_party/blink/public/web/web_image_cache.h' = 'BF8A5B456F4B2D4A200885E689CA586DD83EC899B7F0C30FD079443197980B36'
            'third_party/blink/renderer/core/exported/web_image_cache.cc' = '9EB4A70F7783C46D24505EB7B42EE56C1F6BCDA6B2A038F6BBBAD2EC3FC27763'
        }
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $upstreamHashes[$relative]) {
            throw "Unexpected upstream Blink image cache revision: $relative"
        }
    }
    if ($relative -eq 'base/process/process_win.cc','base/debug/debugger_win.cc' -and !$same) {
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne '175EF8F9F750EEA5C81CDE40AA184B8D1AB74C4ACAC451361612350CC6D348E3') {
            throw 'Unexpected upstream debugger revision.'
        }
    }
    if ($relative -eq 'cc/tiles/image_decode_cache_utils.cc' -and !$same) {
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -notin @('ABF7014CDB989FAC642357B53C14EA1E3CFEBA4365ACCE1E7865412351074D6E','C84F243D49A997EB3B3291ADB1FFF790780582686B59F92B2192CFBEA767188A')) {
            throw 'Unexpected upstream image decode cache revision.'
        }
    }
    if ($relative -eq 'net/http/http_network_transaction.cc' -and !$same) {
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -notin @('B6DFF5F1B41DB920A95492F855976A6513EA413DB1D22CB06B07CC4F1969AC99','81AD916352D027472F99904A156C1CBE16F75D60F2719847147463CA8123F7EB')) {
            throw 'Unexpected upstream HTTP transaction revision.'
        }
    }
    if ($relative -eq 'services/network/public/cpp/loading_params.cc' -and !$same) {
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne 'BCD5AAA68616604CAD9F31F7C63E4D91A0818E990CA8895869F3C9EB5C6E2B55') {
            throw 'Unexpected upstream network loading parameters revision.'
        }
    }
    if ($relative -in @('cc/BUILD.gn','cc/resources/resource_pool.cc','cc/resources/resource_pool_memory_stats.h') -and !$same) {
        $upstreamHashes = @{
            'cc/BUILD.gn' = '05B4D702F25ED85061B9BC1898B96C9D64E83C7CE4A599D12F49B4C7343BD148'
            'cc/resources/resource_pool.cc' = '31B67035706DA2649EB7783741DAD78AAEADB47A241A00350F0CF6075F51ECF8'
        }
        if ($relative -eq 'cc/resources/resource_pool_memory_stats.h') {
            if (Test-Path -LiteralPath $target) { throw 'Unexpected resource pool stats header.' }
        } elseif (!(Test-Path -LiteralPath $target -PathType Leaf) -or
                  (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $upstreamHashes[$relative]) {
            throw "Unexpected upstream revision: $relative"
        }
    }
    if ($relative -eq 'net/proxy_resolution/win/windows_system_proxy_resolution_service.cc' -and !$same) {
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne '7639F385556AF8098B4DE3E413A8BB8EC81A36D56C39511D4B6E8E4C242AF0D7') {
            throw 'Unexpected upstream Windows proxy resolution service revision.'
        }
    }
    if ($relative -eq 'third_party/blink/renderer/core/scroll/scrollbar_theme_aura.cc' -and !$same) {
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne '1DD543BBCAD3968DD5DA0ADE6312C9F2E9527B2237E9942E2A406F7A9CC99EBE') {
            throw 'Unexpected upstream scrollbar theme revision.'
        }
    }
    if ($relative -eq 'gpu/command_buffer/client/cmd_buffer_helper.cc' -and !$same) {
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne 'A2DFAE2845FBAED16705A5D5B6951F724D467911AB6417854ADCEB145EBB0A98') {
            throw 'Unexpected upstream GPU buffer revision.'
        }
    }
    if ($relative -eq 'gpu/command_buffer/client/implementation_base.cc' -and !$same) {
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne 'E3D04FAF950ED99C71C9D6CCB68402AC4813DB0DF5A58341AE8DF383CD6695B7') {
            throw 'Unexpected upstream GPU buffer revision.'
        }
    }
    if ($relative -eq 'media/renderers/video_renderer_impl.cc' -and !$same) {
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne '905145816EAF74818ABD0A2DA2AE189CC857008DC0A02066A8D84C3AC75A2A5D') {
            throw 'Unexpected Windows Mobile video renderer revision.'
        }
    }
    if ($relative -in @('media/gpu/windows/d3d11_video_decoder_wrapper.cc','media/gpu/windows/d3d11_copying_texture_wrapper.cc','gpu/command_buffer/service/gr_shader_cache.cc','components/viz/service/frame_sinks/external_begin_frame_source_w10m.cc','components/subresource_filter/core/common/document_subresource_filter.cc') -and !$same) {
        $upstreamHashes = @{
            'media/gpu/windows/d3d11_video_decoder_wrapper.cc' = '11640890DA365B542A6B357FF64043D7CD9BF8683AF9B361ED238A748CBBA875'
            'media/gpu/windows/d3d11_copying_texture_wrapper.cc' = '515568A5B0210ED1119E07157CDBB7A53EA5E1E8AB9C0A76B9835ED2E530B676'
            'gpu/command_buffer/service/gr_shader_cache.cc' = 'D680616A5E30DCB95B47A9248E95565F1E1FCCBD7423988C84F051F3CD23B946'
            'components/viz/service/frame_sinks/external_begin_frame_source_w10m.cc' = '5652DFC213A20290FA4EB7B488CF7C8EA443735D456656318D396452DEE22F0A'
            'components/subresource_filter/core/common/document_subresource_filter.cc' = '6C8A9B39F9A48594054D5FBCB9B2B6A0A3BAD762374FD15AFC460280A2C72B77'
        }
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $upstreamHashes[$relative]) {
            throw "Unexpected upstream diagnostics revision: $relative"
        }
    }
    $files += [pscustomobject]@{ Relative=$relative; Source=$source; Target=$target; Same=$same }
}
if (-not $Apply) {
    $files | Select-Object Relative,Same
    return
}
if (-not $BackupDirectory) { throw 'Specify a new backup directory before applying.' }
$backup = [IO.Path]::GetFullPath($BackupDirectory)
if (Test-Path -LiteralPath $backup) { throw 'Backup directory already exists.' }
if ($PSCmdlet.ShouldProcess($root, 'Back up and apply Mini App engine sources')) {
    New-Item -ItemType Directory -Path $backup | Out-Null
    foreach ($file in $files | Where-Object { -not $_.Same }) {
        if (Test-Path -LiteralPath $file.Target -PathType Leaf) {
            $saved = Join-Path $backup $file.Relative
            New-Item -ItemType Directory -Force -Path (Split-Path $saved) | Out-Null
            Copy-Item -LiteralPath $file.Target -Destination $saved
        }
        New-Item -ItemType Directory -Force -Path (Split-Path $file.Target) | Out-Null
        Copy-Item -LiteralPath $file.Source -Destination $file.Target -Force
    }
}
