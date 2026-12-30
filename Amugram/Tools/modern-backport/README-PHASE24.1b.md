# Phase24.1b — confirmed chat-list crash

User supplied PortLastUnhandled.txt after Phase24.1a displayed chats then exited:
ArgumentNullException → HStringMarshaler.ConvertToNativeReference → Run.put_Text
→ ChatCell.UpdateChatLastMessage → ChatCell.Update → ChatsListView.OnContainerContentChanging.

Phase24.1 accidentally grouped MessageSticker / MessageAnimatedEmoji /
MessageVideoNote with the new modern-message summary cases. Summary returns null
for those legacy types. Assigning this to BriefLabel.Text is rejected by W10M's
WinRT HSTRING marshaller.

Restored the empty preview for the three legacy types. Added empty-string guards
at all assignments of computed draft/sender/preview/time labels in ChatCell,
including full updates, message rows and the three-line view. Modern gift and
checklist summaries now also tolerate missing nested data.

The temporary diagnostic startup screen was removed after obtaining the precise
stack. The existing exception text file remains. Native libraries are unchanged.

Validation: Test-ChatPreview.ps1 compiles the actual UpdateBriefLabel and Summary
methods against data stubs. Tests the reported media types and complete/missing
gift and checklist data. Final package: 26.10.6012.125 Debug ARM.
Build/native results: _chat_archives/phase24.1b-final-build.log and
phase24.1b-native-check.txt. Phone launch still requires user verification.

Install over the current version, launch, scroll the chat list through chats whose
latest messages are stickers/animated emoji/video notes, and close/relaunch.
Then resume TEST-PHASE24.1.md.
