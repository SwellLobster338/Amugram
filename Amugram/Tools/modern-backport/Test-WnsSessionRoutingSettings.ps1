$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Services/SettingsService.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function ExtractBlock([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing production block: $signature" }
    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Missing block body: $signature" }
    $depth = 1
    $index = $open + 1
    while ($index -lt $text.Length -and $depth -gt 0) {
        if ($text[$index] -eq '{') { $depth++ }
        elseif ($text[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Unbalanced production block: $signature" }
    return $text.Substring($start, $index - $start)
}

$route = ExtractBlock $source 'private void UpdateSessionRoute('
$user = ExtractBlock $source 'public long UserId'
$receiver = ExtractBlock $source 'public long PushReceiverId'
$clear = ExtractBlock $source 'public new void Clear()'
$notificationsPath = Join-Path $PSScriptRoot '../../Amugram/Services/NotificationsService.cs'
$notifications = [IO.File]::ReadAllText((Resolve-Path $notificationsPath))
$register = ExtractBlock $notifications 'public async Task RegisterAsync()'
$restoreRoutes = ExtractBlock $notifications 'private static void RestoreSessionRoutes('
$restoreRoutesPublic = $restoreRoutes.Replace('private static void RestoreSessionRoutes', 'public static void RestoreSessionRoutes')

if (-not $user.Contains('UpdateSessionRoute("User", previousId, value)')) { throw 'UserId setter no longer updates the global activation route.' }
if (-not $receiver.Contains('UpdateSessionRoute("PushReceiverId", previousId, value)')) { throw 'PushReceiverId setter no longer updates the raw WNS route.' }
if ($clear.IndexOf('var userId = UserId;', [StringComparison]::Ordinal) -gt $clear.IndexOf('_container.Values.Clear()', [StringComparison]::Ordinal)) { throw 'Clear reads UserId after clearing its source values.' }
if ($clear.IndexOf('var pushReceiverId = PushReceiverId;', [StringComparison]::Ordinal) -gt $clear.IndexOf('_container.Values.Clear()', [StringComparison]::Ordinal)) { throw 'Clear reads PushReceiverId after clearing its source values.' }
if (-not $clear.Contains('UpdateSessionRoute("PushReceiverId", pushReceiverId, 0)')) { throw 'Logout clear does not remove the WNS receiver route.' }
if (-not $register.Contains('var sessionSettings = TLContainer.Current.ResolveAll<ISettingsService>().ToArray();') -or -not $register.Contains('RestoreSessionRoutes(sessionSettings);')) { throw 'WNS registration does not rebuild saved session routes before the channel fast path.' }
if ($register.IndexOf('RestoreSessionRoutes(sessionSettings);', [StringComparison]::Ordinal) -gt $register.IndexOf('if (channel.Uri != _settings.PushToken || _settings.PushReceiverId == 0 || registrationExpired)', [StringComparison]::Ordinal)) { throw 'Saved WNS route restoration occurs after the unchanged-channel registration gate.' }

$fixture = @'
using System;
using System.Collections.Generic;

public sealed class Values : Dictionary<string, object> { }
public sealed class Container { public Values Values = new Values(); }
public class SettingsServiceBase { public virtual void Clear() { } }
public interface ISettingsService { long UserId { get; set; } long PushReceiverId { get; set; } long PushRegisteredUnixTime { get; set; } }

public sealed class WnsSettingsProbe : SettingsServiceBase, ISettingsService
{
    private readonly Container _local;
    private readonly Container _own;
    private readonly Container _container;
    private readonly int _session;
    private long? _userId;
    private long? _pushReceiverId;
    private long? _pushRegisteredUnixTime;
    private string _pushToken;
    public int Session { get { return _session; } }
    public long PushRegisteredUnixTime
    {
        get { return _pushRegisteredUnixTime ?? GetValueOrDefault(_own, "PushRegisteredUnixTime", 0L); }
        set { _pushRegisteredUnixTime = value; AddOrUpdateValue(_own, "PushRegisteredUnixTime", value); }
    }

    public WnsSettingsProbe(Container local, Container own, int session)
    {
        _local = local;
        _own = own;
        _container = own;
        _session = session;
    }

    private T GetValueOrDefault<T>(Container container, string key, T fallback)
    {
        object value;
        return container != null && container.Values.TryGetValue(key, out value) ? (T)value : fallback;
    }

    private void AddOrUpdateValue(Container container, string key, object value)
    {
        if (container != null) container.Values[key] = value;
    }

'@ + $route + $user + $receiver + $clear + @'
    public long CachedUserId { get { return _userId ?? 0; } }
    public long CachedPushReceiverId { get { return _pushReceiverId ?? 0; } }
    public long CachedPushRegisteredUnixTime { get { return _pushRegisteredUnixTime ?? 0; } }
    public string CachedPushToken { get { return _pushToken; } }
}

public static class WnsRouteRestoreProbe
{
'@ + $restoreRoutesPublic + @'
}

public static class WnsSessionRoutingRegression
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Run()
    {
        var largeAccount = new Container();
        largeAccount.Values["UserId"] = 5000000123L;
        var largeAccountSettings = new WnsSettingsProbe(new Container(), largeAccount, 8);
        Check(largeAccountSettings.UserId == 5000000123L, "Stored 64-bit Telegram user ID did not round-trip.");

        var legacyLocal = new Container();
        var legacyOwn = new Container();
        legacyOwn.Values["UserId"] = 43L;
        legacyOwn.Values["PushReceiverId"] = 701L;
        var legacySettings = new WnsSettingsProbe(legacyLocal, legacyOwn, 6);
        WnsRouteRestoreProbe.RestoreSessionRoutes(new ISettingsService[] { legacySettings });
        Check((int)legacyLocal.Values["User43"] == 6, "A legacy account route was not restored from persisted session settings.");
        Check((int)legacyLocal.Values["PushReceiverId701"] == 6, "A legacy WNS receiver route was not restored from persisted session settings.");

        var local = new Container();
        var own = new Container();
        local.Values["User42"] = 5;
        local.Values["PushReceiverId700"] = 5;
        local.Values["Unrelated"] = 17;
        own.Values["UserId"] = 42L;
        own.Values["PushReceiverId"] = 700L;
        own.Values["ChannelUri"] = "mock-channel";
        var settings = new WnsSettingsProbe(local, own, 5);
        settings.PushRegisteredUnixTime = 12345;

        settings.Clear();
        Check(!local.Values.ContainsKey("User42"), "Clear left the account activation route after reading its ID too late.");
        Check(!local.Values.ContainsKey("PushReceiverId700"), "Clear left a stale receiver-to-session WNS route.");
        Check((int)local.Values["Unrelated"] == 17, "Clear removed routing data belonging to another session.");
        Check(settings.CachedUserId == 0 && settings.CachedPushReceiverId == 0 && settings.CachedPushToken == null && settings.CachedPushRegisteredUnixTime == 0,
            "Clear left cached routing credentials active after logout.");

        settings.UserId = 901;
        Check((int)local.Values["User901"] == 5 && !local.Values.ContainsKey("User42"), "New account route was not stored cleanly.");
        settings.UserId = 902;
        Check((int)local.Values["User902"] == 5 && !local.Values.ContainsKey("User901"), "Replaced account route was not removed.");
        settings.UserId = 0;
        Check(!local.Values.ContainsKey("User902") && !local.Values.ContainsKey("User0"), "Empty account route was retained or created.");

        settings.PushReceiverId = 801;
        Check((int)local.Values["PushReceiverId801"] == 5, "New receiver route was not stored.");
        settings.PushReceiverId = 802;
        Check((int)local.Values["PushReceiverId802"] == 5 && !local.Values.ContainsKey("PushReceiverId801"),
            "Rotated WNS receiver left its old raw-push route.");
        settings.PushReceiverId = 0;
        Check(!local.Values.ContainsKey("PushReceiverId802") && !local.Values.ContainsKey("PushReceiverId0"),
            "Receiver reset left or created a raw-push route.");
    }
}
'@

Add-Type -TypeDefinition $fixture -Language CSharp
[WnsSessionRoutingRegression]::Run()
Write-Output 'PASS: production WNS/account session-route helper restores legacy persisted mappings before the same-channel fast path; Clear removes captured routes, setters replace stale IDs, other sessions remain intact, 64-bit user IDs round-trip, and logout resets cached route state.'
