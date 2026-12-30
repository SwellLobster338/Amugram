$ErrorActionPreference = 'Stop'
function Read-Method([string]$source, [string]$name) {
    $start = $source.IndexOf($name)
    if ($start -lt 0) { throw "Missing method: $name" }
    $opening = $source.IndexOf('{', $start)
    $depth = 1
    $end = $opening + 1
    while ($depth -gt 0 -and $end -lt $source.Length) {
        if ($source[$end] -eq '{') { $depth++ }
        elseif ($source[$end] -eq '}') { $depth-- }
        $end++
    }
    return $source.Substring($start, $end - $start)
}
$notifications = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsNotificationsViewModel.cs'))
$privacy = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/Privacy/SettingsPrivacyViewModelBase.cs'))
$factory = Read-Method $notifications 'internal static ScopeNotificationSettings CreateUpdatedSettings('
$merge = Read-Method $privacy 'internal static List<UserPrivacySettingRule> MergeUneditedRules('
$primary = Read-Method $privacy 'private static bool IsPrimaryRule('
# Run actual methods with minimal shape stubs, avoiding ARM32 WinRT loading.
$code = @'
using System;
using System.Collections.Generic;
public class ScopeNotificationSettings {
    public int MuteFor;
    public long SoundId, StorySoundId;
    public bool ShowPreview, UseDefaultMuteStories, MuteStories, ShowStoryPoster,
        DisablePinnedMessageNotifications, DisableMentionNotifications;
    public ScopeNotificationSettings(int mute, long sound, bool preview, bool defaultStories,
        bool stories, long storySound, bool poster, bool pinned, bool mention) {
        MuteFor=mute; SoundId=sound; ShowPreview=preview; UseDefaultMuteStories=defaultStories;
        MuteStories=stories; StorySoundId=storySound; ShowStoryPoster=poster;
        DisablePinnedMessageNotifications=pinned; DisableMentionNotifications=mention;
    }
}
public class UserPrivacySettingRule {}
public class UserPrivacySettingRuleAllowAll : UserPrivacySettingRule {}
public class UserPrivacySettingRuleAllowContacts : UserPrivacySettingRule {}
public class UserPrivacySettingRuleRestrictAll : UserPrivacySettingRule {}
public class UserPrivacySettingRuleAllowUsers : UserPrivacySettingRule {}
public class UserPrivacySettingRuleRestrictUsers : UserPrivacySettingRule {}
public class UserPrivacySettingRuleAllowChatMembers : UserPrivacySettingRule {}
public class UserPrivacySettingRuleRestrictChatMembers : UserPrivacySettingRule {}
public class FutureRule : UserPrivacySettingRule {}
public static class PreservationCheck {
'@ + $factory + $merge + $primary + @'
public static void Run() {
    var original = new ScopeNotificationSettings(3600, 9000000001L, true, false, true,
        9000000002L, false, true, true);
    var edited = CreateUpdatedSettings(original, false, false);
    if (edited.MuteFor != 3600 || edited.ShowPreview) throw new Exception("Timed mute/preview lost");
    if (edited.SoundId != original.SoundId || edited.StorySoundId != original.StorySoundId
        || edited.UseDefaultMuteStories != original.UseDefaultMuteStories || edited.MuteStories != original.MuteStories
        || edited.ShowStoryPoster != original.ShowStoryPoster || !edited.DisablePinnedMessageNotifications
        || !edited.DisableMentionNotifications) throw new Exception("Hidden notification fields lost");
    if (!original.ShowPreview) throw new Exception("Cached settings mutated");
    if (CreateUpdatedSettings(original, false, false, 600).MuteFor != 3000) throw new Exception("Timed mute restarted");
    if (CreateUpdatedSettings(original, false, false, 4000).MuteFor != 0) throw new Exception("Expired mute restarted");
    if (CreateUpdatedSettings(original, true, true).MuteFor != 0) throw new Exception("Unmute failed");
    original.MuteFor = 0;
    if (CreateUpdatedSettings(original, false, true).MuteFor != int.MaxValue) throw new Exception("Mute failed");
    var unknown = new FutureRule();
    var oldException = new UserPrivacySettingRuleRestrictUsers();
    var newException = new UserPrivacySettingRuleRestrictUsers();
    var replacement = new UserPrivacySettingRuleRestrictAll();
    var rules = MergeUneditedRules(new List<UserPrivacySettingRule> { oldException, unknown,
        new UserPrivacySettingRuleAllowAll() }, new List<UserPrivacySettingRule> { newException, replacement });
    if (rules.Count != 3 || rules[0] != newException || rules[1] != unknown || rules[2] != replacement)
        throw new Exception("Privacy rule order/unknown rule lost");
    rules = MergeUneditedRules(new List<UserPrivacySettingRule> { unknown, new UserPrivacySettingRuleAllowAll() },
        new List<UserPrivacySettingRule> { newException, replacement });
    if (!rules.Contains(unknown) || rules.IndexOf(newException) >= rules.IndexOf(replacement))
        throw new Exception("New exception must precede base rule");
    rules = MergeUneditedRules(new List<UserPrivacySettingRule> { oldException, unknown,
        new UserPrivacySettingRuleAllowAll() }, new List<UserPrivacySettingRule> { replacement });
    if (rules.Contains(oldException) || !rules.Contains(unknown)) throw new Exception("Removed exception retained");
}
}
'@
Add-Type -TypeDefinition $code
[PreservationCheck]::Run()
Write-Output 'PASS: notification fields, timed mute, immutable snapshot, privacy unknown rules/order/exceptions'
