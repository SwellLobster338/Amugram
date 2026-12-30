$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/ChatsViewModel.cs'
$source = [IO.File]::ReadAllText($sourcePath)

function Extract([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing $signature" }
    $open = $text.IndexOf('{', $start)
    $depth = 1
    $end = $open + 1
    while ($depth -gt 0) {
        if ($text[$end] -eq '{') { $depth++ }
        if ($text[$end] -eq '}') { $depth-- }
        $end++
    }
    $text.Substring($start, $end - $start)
}

$pendingType = Extract $source 'private sealed class PendingChatPositionUpdate'
$mergeMethod = Extract $source 'private static void MergePendingChatPositionUpdate('
$handleMethod = Extract $source 'private void Handle(Chat chat, long order, bool lastMessage)'
$removeMethod = Extract $source 'public void Handle(UpdateChatRemovedFromList update)'
$flushMethod = Extract $source 'private void FlushPendingChatPositionUpdates()'
if (-not $handleMethod.Contains('QueueChatPositionUpdate(chat, order, lastMessage)')) { throw 'Chat position changes must enter the coalescing queue.' }
if (-not $removeMethod.Contains('CancelPendingChatPositionUpdate(update.ChatId)')) { throw 'Removal must cancel the pending position update for that chat.' }
if (-not $flushMethod.Contains('ApplyChatPositionUpdate(update.Chat, update.Order, update.LastMessage)')) { throw 'The flush must apply the coalesced latest state.' }
$queueMethod = Extract $source 'private void QueueChatPositionUpdate(Chat chat, long order, bool lastMessage)'
if (-not $queueMethod.Contains('CoreDispatcherPriority.Low')) { throw 'Coalesced position refreshes must yield to first-frame/input work.' }
if (-not $queueMethod.Contains('_viewModel.BeginOnUIThread(FlushPendingChatPositionUpdates)')) { throw 'A dispatcher fallback must preserve chat updates when no view dispatcher is available.' }

$harness = @'
using System;
using System.Collections.Generic;
public class Chat { public long Id; }
public class Probe {
__PENDING_TYPE__
__MERGE_METHOD__
 public static void Run() {
  var pending = new Dictionary<long, PendingChatPositionUpdate>();
  var chat = new Chat { Id = 7 };
  MergePendingChatPositionUpdate(pending, chat, 10, false);
  MergePendingChatPositionUpdate(pending, new Chat { Id = 7 }, 25, true);
  MergePendingChatPositionUpdate(pending, new Chat { Id = 8 }, 18, false);
  if (pending.Count != 2) throw new Exception("A burst must keep one entry per chat.");
  var newest = pending[7];
  if (newest.Order != 25 || !newest.LastMessage || newest.Chat.Id != 7) throw new Exception("Latest order and last-message invalidation must win.");
  if (pending[8].Order != 18 || pending[8].LastMessage) throw new Exception("Independent chat updates must remain separate.");
 }
}
'@.Replace('__PENDING_TYPE__', $pendingType).Replace('__MERGE_METHOD__', $mergeMethod)
Add-Type -TypeDefinition $harness -WarningAction SilentlyContinue
[Probe]::Run()
Write-Output 'PASS: chat-position bursts collapse to one latest-order entry per chat, retain last-message refresh, and removal is wired to cancel the queued update.'
