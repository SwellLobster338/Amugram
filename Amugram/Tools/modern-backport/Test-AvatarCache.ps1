$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Common/PlaceholderHelper.cs'
$protoPath = Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$protoSource = [IO.File]::ReadAllText((Resolve-Path $protoPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Extract-Method([string]$Source, [string]$Signature) {
    $start = $Source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find production method '$Signature'." }
    $open = $Source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find body for '$Signature'." }
    $depth = 0
    for ($i = $open; $i -lt $Source.Length; $i++) {
        if ($Source[$i] -eq '{') { $depth++ }
        elseif ($Source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Source.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed production method '$Signature'."
}

$cacheStart = $source.IndexOf('        private static readonly object AvatarGate', [StringComparison]::Ordinal)
$cacheEnd = $source.IndexOf('        private static ImageSource GetCachedAvatar', $cacheStart, [StringComparison]::Ordinal)
if ($cacheStart -lt 0 -or $cacheEnd -lt 0) { throw 'Could not isolate the production avatar cache implementation.' }
$cache = $source.Substring($cacheStart, $cacheEnd - $cacheStart)
$chatKey = Extract-Method $source 'private static string GetChatAvatarCacheKey('
$chatColorIndex = Extract-Method $source 'private static int GetChatAvatarColorIndex('
$fileKey = Extract-Method $source 'private static string GetAvatarFileCacheKey('
$cachedFile = Extract-Method $source 'private static ImageSource GetCachedAvatar('

Require ($source.Contains('CacheSmallAvatar(cacheKey, side')) 'Chat placeholders must use their complete render cache key.'
Require ($source.Contains('GetChatAvatarCacheKey(chat.Id, chat.Type?.GetType().FullName, colorIndex, initials)')) 'Chat cache keys must distinguish chat type and generated color across sessions.'
Require ($source.Contains('var colorIndex = GetChatAvatarColorIndex(chat);') -and $source.Contains('_colors[colorIndex], initials')) 'Chat keys must use the same color input as the generated placeholder.'
Require ($source.Contains('GetAvatarFileCacheKey(file.Id, file.Local.Path)')) 'Downloaded-photo cache keys must include the current file ID and local path.'
Require ($source.Contains('if (side > 64) return create();')) 'Images larger than 64 logical pixels must bypass the shared small-avatar cache.'
Require ($source.Contains('DecodePixelWidth = side') -and $source.Contains('DecodePixelHeight = side') -and $source.Contains('DecodePixelType = DecodePixelType.Logical')) 'Cached photo and generated-avatar decodes must use their requested logical dimensions.'
Require ($source.Contains('private static Color[] _colors = new Color[7]')) 'Generated avatar colors are no longer a stable, theme-independent palette.'
Require ($protoSource.Contains('PlaceholderHelper.ClearAvatarCache();')) 'Closing a TDLib account must clear its process-wide avatar cache generation.'

$code = @"
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
public class ImageSource { }
public class Color { }
public enum DecodePixelType { Logical }
public sealed class BitmapImage : ImageSource
{
    public int DecodePixelWidth { get; set; }
    public int DecodePixelHeight { get; set; }
    public DecodePixelType DecodePixelType { get; set; }
    public Uri UriSource { get; private set; }
    public BitmapImage(Uri uri) { UriSource = uri; }
}
public sealed class FileLocal { public string Path; }
public sealed class File { public int Id; public FileLocal Local; }
public sealed class Chat { public object Type; }
public sealed class ChatTypePrivate { public long UserId; }
public sealed class ChatTypeSecret { public long UserId; }
public sealed class ChatTypeBasicGroup { public long BasicGroupId; }
public sealed class ChatTypeSupergroup { public long SupergroupId; }
public static class AvatarCacheProbe {
private static Color[] _colors = new Color[7];
$cache
$cachedFile
$chatKey
$chatColorIndex
$fileKey
public static void Run() {
    int made = 0;
    Func<ImageSource> create = () => { made++; return new ImageSource(); };

    var first = CacheSmallAvatar("a", 48, create);
    if (!object.ReferenceEquals(first, CacheSmallAvatar("a", 48, create)) || made != 1)
        throw new Exception("Repeated avatar decoded instead of reusing the cached image.");
    CacheSmallAvatar("a", 36, create);
    if (made != 2) throw new Exception("Decode sizes shared a cache entry.");
    Task.Run(() => CacheSmallAvatar("a", 48, create)).GetAwaiter().GetResult();
    if (made != 3) throw new Exception("ImageSource was shared across managed UI threads.");
    CacheSmallAvatar("large", 96, create);
    CacheSmallAvatar("large", 96, create);
    if (made != 5) throw new Exception("Large images were retained in the small-avatar cache.");

    var sessionOneChat = new Chat { Type = new ChatTypePrivate { UserId = 10 } };
    var sessionTwoChat = new Chat { Type = new ChatTypePrivate { UserId = 12 } };
    var colorOne = GetChatAvatarColorIndex(sessionOneChat);
    var colorTwo = GetChatAvatarColorIndex(sessionTwoChat);
    if (colorOne != 3 || colorTwo != 5) throw new Exception("Chat placeholder color selection changed.");
    var sameChat = GetChatAvatarCacheKey(22, sessionOneChat.Type.GetType().FullName, colorOne, "AB");
    if (sameChat != GetChatAvatarCacheKey(22, "ChatTypePrivate", 3, "AB"))
        throw new Exception("Equivalent chat placeholders did not receive a stable cache key.");
    if (sameChat == GetChatAvatarCacheKey(22, sessionTwoChat.Type.GetType().FullName, colorTwo, "AB"))
        throw new Exception("Different account/session render colors aliased for the same chat ID and initials.");
    if (sameChat == GetChatAvatarCacheKey(22, "ChatTypeBasicGroup", 3, "AB"))
        throw new Exception("Different chat types aliased for the same chat ID, color, and initials.");

    var file = new File { Id = 17, Local = new FileLocal { Path = @"C:/account-1/files/photo" } };
    var avatar = GetCachedAvatar(file, 48) as BitmapImage;
    if (avatar == null || avatar.DecodePixelWidth != 48 || avatar.DecodePixelHeight != 48 || avatar.DecodePixelType != DecodePixelType.Logical)
        throw new Exception("Downloaded avatars no longer decode at the requested logical dimensions.");
    if (!object.ReferenceEquals(avatar, GetCachedAvatar(file, 48)))
        throw new Exception("The same file generation and decode size did not reuse its bitmap.");
    var changedPath = new File { Id = 17, Local = new FileLocal { Path = @"C:/account-2/files/photo" } };
    var changedId = new File { Id = 18, Local = new FileLocal { Path = @"C:/account-1/files/photo" } };
    if (object.ReferenceEquals(avatar, GetCachedAvatar(changedPath, 48)) || object.ReferenceEquals(avatar, GetCachedAvatar(changedId, 48)))
        throw new Exception("A changed file path or TDLib file ID reused a stale avatar key.");
    var oversizedA = (BitmapImage)GetCachedAvatar(file, 96);
    var oversizedB = (BitmapImage)GetCachedAvatar(file, 96);
    if (object.ReferenceEquals(oversizedA, oversizedB) || oversizedA.DecodePixelWidth != 96 || oversizedA.DecodePixelHeight != 96)
        throw new Exception("Oversized avatar requests were cached or decoded at the wrong dimensions.");

    ClearAvatarCache();
    for (int i = 0; i < 64; i++) CacheSmallAvatar("order-" + i, 48, create);
    var oldestKey = AvatarOrder.Peek();
    var secondKey = AvatarOrder.Skip(1).First();
    var oldestImage = AvatarCache[oldestKey];
    if (!object.ReferenceEquals(oldestImage, CacheSmallAvatar("order-0", 48, create)))
        throw new Exception("A cache hit replaced an existing avatar.");
    CacheSmallAvatar("order-new", 48, create);
    if (AvatarCache.Count != 64 || AvatarOrder.Count != 64 || AvatarCache.ContainsKey(oldestKey) || AvatarOrder.Peek() != secondKey)
        throw new Exception("The 64-entry FIFO eviction order or dictionary/queue synchronization broke.");

    ClearAvatarCache();
    Parallel.For(0, 512, i => CacheSmallAvatar("parallel-" + i, 48, create));
    if (AvatarCache.Count != 64 || AvatarOrder.Count != 64 || AvatarOrder.Distinct().Count() != 64)
        throw new Exception("Concurrent insertion corrupted the bounded cache or eviction order.");
    foreach (var key in AvatarOrder)
        if (!AvatarCache.ContainsKey(key)) throw new Exception("Eviction order retained a key missing from the cache.");

    ClearAvatarCache();
    var beforeAccountChange = CacheSmallAvatar("account-avatar", 48, create);
    var previousGeneration = _avatarGeneration;
    ClearAvatarCache();
    var afterAccountChange = CacheSmallAvatar("account-avatar", 48, create);
    if (_avatarGeneration == previousGeneration || object.ReferenceEquals(beforeAccountChange, afterAccountChange))
        throw new Exception("Cache clear did not isolate the next account generation.");

    ClearAvatarCache();
    CacheSmallAvatar("stale", 48, () => { ClearAvatarCache(); return create(); });
    if (AvatarCache.Count != 0 || AvatarOrder.Count != 0)
        throw new Exception("A stale in-flight image repopulated the cache after account cleanup.");
}
}
"@

Add-Type -TypeDefinition $code -WarningAction SilentlyContinue
[AvatarCacheProbe]::Run()
'PASS: chat render keys include type/color; file keys include ID/path; decode sizes and >64 bypass are bounded; 64-entry FIFO remains synchronized under parallel inserts; logout/account generations prevent stale repopulation.'
