$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Services/LiveTile.cs'
$source = [IO.File]::ReadAllText([IO.Path]::GetFullPath($sourcePath))
$marker = 'internal static class LiveTile'
$start = $source.IndexOf($marker, [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'LiveTile class not found.' }
$open = $source.IndexOf('{', $start)
$depth = 1
$end = $open + 1
while ($depth -gt 0 -and $end -lt $source.Length) {
    if ($source[$end] -eq '{') { $depth++ }
    elseif ($source[$end] -eq '}') { $depth-- }
    $end++
}
if ($depth -ne 0) { throw 'LiveTile class has unbalanced braces.' }
$liveTile = $source.Substring($start, $end - $start)
$liveTile = $liveTile.Replace('internal static class LiveTile', 'public static class LiveTile')

$stubs = @'
namespace Windows.Data.Xml.Dom {
 public sealed class XmlDocument { public void LoadXml(string value) {} }
}
namespace Windows.UI.Notifications {
 public enum TileTemplateType { TileMedium, TileWide, TileLarge }
 public sealed class TileNotification {
  public TileNotification(Windows.Data.Xml.Dom.XmlDocument document) {}
  public string Tag { get; set; }
  public System.DateTimeOffset ExpirationTime { get; set; }
 }
 public sealed class TileUpdater {
  public static int ClearCount, EnableCount, UpdateCount;
  public void Clear() { ClearCount++; }
  public void EnableNotificationQueue(bool value) { EnableCount++; }
  public void Update(TileNotification notification) { UpdateCount++; }
 }
 public static class TileUpdateManager {
  public static int CreateCount;
  public static TileUpdater CreateTileUpdaterForApplication(string id) { CreateCount++; return new TileUpdater(); }
 }
}
'@
$using = @'
using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;
'@
Add-Type -TypeDefinition ($using + $stubs + 'namespace Amugram.Services {' + $liveTile + '}')

[Amugram.Services.LiveTile]::HidePreviews()
[Amugram.Services.LiveTile]::HidePreviews()
if ([Windows.UI.Notifications.TileUpdateManager]::CreateCount -ne 1 -or
    [Windows.UI.Notifications.TileUpdater]::ClearCount -ne 1) {
    throw 'Repeated settings updates republished the already-cleared tile queue.'
}

[Amugram.Services.LiveTile]::Add(1, 42, 7, 'Chat', 'Preview')
[Amugram.Services.LiveTile]::HidePreviews()
[Amugram.Services.LiveTile]::HidePreviews()
if ([Windows.UI.Notifications.TileUpdateManager]::CreateCount -ne 3 -or
    [Windows.UI.Notifications.TileUpdater]::ClearCount -ne 3) {
    throw 'A newly added preview was not cleared exactly once.'
}

'PASS: initial persisted tile queue is cleared, repeated scope updates are no-ops, and newly added previews can be cleared once.'
