$ErrorActionPreference = 'Stop'

$app = (Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')).Path
$sourcePath = Join-Path $app 'Views/Popups/ModernListsPopup.cs'
$projectPath = Join-Path $app 'Amugram.csproj'
$source = [IO.File]::ReadAllText($sourcePath)
$project = [IO.File]::ReadAllText($projectPath)

if ($project -notmatch '<LangVersion>7\.3</LangVersion>') {
    throw 'The Amugram project no longer declares C# 7.3.'
}
if ($source -match '\bDownloadFile\s*\(') {
    throw 'The direct messages list must never request photo downloads.'
}
if ($source -notmatch 'Where\(x => x\.ChatId == _chatId && x\.Order != 0\)\.OrderByDescending\(x => x\.Order\)') {
    throw 'Direct message filtering or ordering changed.'
}
if ($source -notmatch 'if \(!Matches\(text\)\) return;') {
    throw 'The shared row search filter changed.'
}
if ($source -notmatch 'new TopicHistoryPopup\(Service, topic, name, _openMessage\)\.ShowQueuedAsync\(\)') {
    throw 'Opening topic history changed.'
}
if ($source -notmatch 'ImageSubbadgeBadgeButtonStyle' -or $source -notmatch 'TextGlyphButtonStyle') {
    throw 'Avatar and fallback glyph row styles are not both present.'
}
if ($source -notmatch '_kind == ModernListKind\.DirectMessages \? Symbol\.Contact') {
    throw 'An unknown sender must retain the contact glyph fallback.'
}
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b|\b(?:switch\s*\{|\w+\s+switch\s*\{)') {
    throw 'The changed popup uses syntax newer than C# 7.3.'
}

function Get-MethodText([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find method: $Signature" }
    $open = $Text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find method body: $Signature" }
    $depth = 0
    for ($i = $open; $i -lt $Text.Length; $i++) {
        if ($Text[$i] -eq '{') { $depth++ }
        elseif ($Text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed method body: $Signature"
}

$resolve = Get-MethodText $source 'private string ResolveDirectMessageSender('
$avatar = Get-MethodText $source 'private ImageSource GetCachedSenderAvatar('
if (($resolve + $avatar) -match '\bDownloadFile\s*\(') {
    throw 'Sender avatar resolution must use only already-local files.'
}
$resolve = $resolve.Replace('private string ResolveDirectMessageSender(', 'public string ResolveDirectMessageSender(')
$avatar = $avatar.Replace('private ImageSource GetCachedSenderAvatar(', 'public ImageSource GetCachedSenderAvatar(')

$probe = @"
public sealed class DirectMessagesSenderProbe
{
    public IProtoService Service;
    $resolve
    $avatar
}
"@

$stubs = @'
namespace Windows.UI.Xaml.Media { public class ImageSource { public string Value; public ImageSource(string value) { Value = value; } } }
namespace Telegram.Td.Api {
    public class MessageSender { }
    public sealed class MessageSenderUser : MessageSender { public long UserId; public MessageSenderUser(long id) { UserId = id; } }
    public sealed class MessageSenderChat : MessageSender { public long ChatId; public MessageSenderChat(long id) { ChatId = id; } }
    public sealed class LocalFile { public bool IsDownloadingCompleted; public string Path; }
    public sealed class File { public LocalFile Local = new LocalFile(); }
    public sealed class Photo { public File Small; }
    public sealed class ProfilePhoto { public File Small; }
    public sealed class User { public long Id; public string FullName; public ProfilePhoto ProfilePhoto; public string GetFullName() { return FullName; } }
    public sealed class Chat { public long Id; public string Title; public Photo Photo; }
}
namespace Amugram.Services {
    using Telegram.Td.Api;
    public interface IProtoService { User GetUser(long id); Chat GetChat(long id); }
    public sealed class ProtoService : IProtoService {
        public User User; public Chat Chat; public File LatestFile;
        public User GetUser(long id) { return User != null && User.Id == id ? User : null; }
        public Chat GetChat(long id) { return Chat != null && Chat.Id == id ? Chat : null; }
        public File GetAvatarFile(File file) { return LatestFile ?? file; }
    }
}
namespace Amugram.Common {
    using Telegram.Td.Api;
    using Windows.UI.Xaml.Media;
    public static class PlaceholderHelper {
        public static ImageSource GetUser(User user, int side) { return new ImageSource("user-initials:" + user.Id); }
        public static ImageSource GetChat(Chat chat, int side) { return new ImageSource("chat-initials:" + chat.Id); }
        public static ImageSource GetAvatarFile(File file, int side) { return new ImageSource("file:" + file.Local.Path); }
    }
}
'@

$header = @'
using System;
using Telegram.Td.Api;
using Amugram.Services;
using Amugram.Common;
using Windows.UI.Xaml.Media;
'@
Add-Type -TypeDefinition ($header + "`n" + $stubs + "`n" + $probe)

$userPhoto = [Telegram.Td.Api.File]::new()
$userPhoto.Local.IsDownloadingCompleted = $true
$userPhoto.Local.Path = 'user-local.jpg'
$user = [Telegram.Td.Api.User]::new()
$user.Id = 42
$user.FullName = 'Ada Lovelace'
$user.ProfilePhoto = [Telegram.Td.Api.ProfilePhoto]::new()
$user.ProfilePhoto.Small = $userPhoto
$service = [Amugram.Services.ProtoService]::new()
$service.User = $user
$resolver = [DirectMessagesSenderProbe]::new()
$resolver.Service = $service
$avatarSource = $null
$name = $resolver.ResolveDirectMessageSender([Telegram.Td.Api.MessageSenderUser]::new(42), 'Unknown sender', [ref]$avatarSource)
if ($name -ne 'Ada Lovelace' -or $avatarSource.Value -ne 'file:user-local.jpg') {
    throw 'User sender did not produce its name and locally cached photo.'
}

$chatPhoto = [Telegram.Td.Api.File]::new()
$chatPhoto.Local.IsDownloadingCompleted = $true
$chatPhoto.Local.Path = 'chat-local.jpg'
$chat = [Telegram.Td.Api.Chat]::new()
$chat.Id = 73
$chat.Title = 'Support channel'
$chat.Photo = [Telegram.Td.Api.Photo]::new()
$chat.Photo.Small = $chatPhoto
$service.Chat = $chat
$avatarSource = $null
$name = $resolver.ResolveDirectMessageSender([Telegram.Td.Api.MessageSenderChat]::new(73), 'Unknown sender', [ref]$avatarSource)
if ($name -ne 'Support channel' -or $avatarSource.Value -ne 'file:chat-local.jpg') {
    throw 'Chat sender did not produce its title and locally cached photo.'
}
$chatPhoto.Local.IsDownloadingCompleted = $false
$chatPhoto.Local.Path = ''
$avatarSource = $null
$name = $resolver.ResolveDirectMessageSender([Telegram.Td.Api.MessageSenderChat]::new(73), 'Unknown sender', [ref]$avatarSource)
if ($name -ne 'Support channel' -or $avatarSource.Value -ne 'chat-initials:73') {
    throw 'Unavailable chat photo did not fall back to initials.'
}

$userPhoto.Local.IsDownloadingCompleted = $false
$userPhoto.Local.Path = ''
$avatarSource = $null
$name = $resolver.ResolveDirectMessageSender([Telegram.Td.Api.MessageSenderUser]::new(42), 'Unknown sender', [ref]$avatarSource)
if ($name -ne 'Ada Lovelace' -or $avatarSource.Value -ne 'user-initials:42') {
    throw 'Unavailable user photo did not fall back to initials.'
}

$avatarSource = [Windows.UI.Xaml.Media.ImageSource]::new('sentinel')
$name = $resolver.ResolveDirectMessageSender([Telegram.Td.Api.MessageSender]::new(), 'Unknown sender', [ref]$avatarSource)
if ($name -ne 'Unknown sender' -or $avatarSource -ne $null) {
    throw 'Unknown sender did not fall back to the row glyph.'
}

'PASS: user/chat cached photos, unavailable-photo initials, unknown-sender glyph fallback, no DownloadFile, and unchanged search/order/history navigation.'
