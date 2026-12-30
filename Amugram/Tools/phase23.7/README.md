# Phase23.7 — message statuses and private-chat header

Continues the existing Phase23.6 working tree. No call, WebRTC or codec source changes.

## Cause and changes

UWP TextBlock cannot host InlineUIContainer. Phase23.6 inserted emoji-status controls into TextBlock headers. MessageBubble swallowed the resulting exception; ChatView stopped UpdateChat after setting the title, before updating the photo, actions and private-user status.

- MessageBubble.HeaderLabel is now a RichTextBlock containing HeaderParagraph. Author links, forwarded headers and inline custom-emoji / upgraded-gift statuses share this paragraph. Header visibility and margins remain on the control.
- ChatView.Title is now a RichTextBlock containing TitleParagraph. Accessibility uses the stored plain title rather than TextBlock.Text callbacks.
- UpdateUser refreshes title and photo for the active chat and ignores updates queued for a previous chat.

## Device verification

1. Open a group with users wearing ordinary custom-emoji and upgraded-gift statuses. Check the icon after the author name and that tapping the author still opens the profile.
2. Open a private chat with a status, then another private chat, then a group, and return. Check the name, avatar, online/last-seen text and call button belong to the current chat.
3. Check a private chat without a status and a user changing/removing their status while the chat is open.
4. Check forwarded messages, via-bot headers and administrator badges still render.

## ARM32 build

Build the managed app against existing native outputs (PowerShell):

```powershell
& 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe' `
  C:\Projects\UnigramMobile\Amugram\Amugram\Amugram.csproj /t:Build `
  /p:Configuration=Debug /p:Platform=ARM `
  /p:SolutionDir=C:\Projects\UnigramMobile\Amugram\ `
  /p:BuildProjectReferences=false /v:minimal /nologo
```

Build log: `_chat_archives/phase23.7-chat-header-arm32.log`.
The project's version target advances Package.appxmanifest during builds.

Validation: Debug|ARM build completed successfully (exit code 0), including C#,
XAML and app package generation. Existing dependency/XAML/resource warnings
remain. Output: `Amugram/AppPackages/Unigram_26.10.6012.106_Debug_Test/Unigram_26.10.6012.106_arm_Debug.appxbundle`.
Device verification has not been performed.
