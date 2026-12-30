# Full Desktop GUI worklist

Source: bb6c017ffd87ba97fbd76b21312d01959e3a325f.

Пользователь разрешил полный перенос современного интерфейса и замену старой GUI
с адаптацией под Lumia 640; прежний Dot design-gate снят. Таблица ниже остаётся
инвентарём сравнения upstream, а не инструкцией копировать desktop-компоновки.
Для каждого недостающего экрана выбирать фактический мобильный runtime route,
сохранять доступные функции и учитывать Windows 10 Mobile 15063 / ARM32 / C# 7.3.
Разработку продолжать после закрытия каждой строки; текущий source-only цикл не
включает сборку и тестирование по указанию пользователя.

A Mobile filename match remains unreviewed until its layout, actions and data are compared with the pinned source. An integrated adapter is not a claim of complete source behavior or successful device testing.

| Source section | Explicit adapter | Existing, comparison needed | Missing |
|---|---:|---:|---:|
| Controls/Calls | 0 | 0 | 5 |
| Controls/Cells | 3 | 6 | 51 |
| Controls/ChatCommunityPanel.xaml | 0 | 0 | 1 |
| Controls/ChatListHintCard.xaml | 0 | 0 | 1 |
| Controls/Chats | 0 | 1 | 13 |
| Controls/ChatStatisticsOverview.xaml | 0 | 1 | 0 |
| Controls/ColorsPicker.xaml | 0 | 0 | 1 |
| Controls/Contacts | 0 | 0 | 1 |
| Controls/CountryBox.xaml | 0 | 0 | 1 |
| Controls/CropToolbar.xaml | 0 | 0 | 1 |
| Controls/DownloadsFooter.xaml | 0 | 0 | 1 |
| Controls/Drawers | 0 | 3 | 2 |
| Controls/FrozenAccountCard.xaml | 0 | 0 | 1 |
| Controls/Gallery | 0 | 0 | 5 |
| Controls/Gifts | 0 | 0 | 3 |
| Controls/InlineBotResultsView.xaml | 0 | 1 | 0 |
| Controls/LandingTips.xaml | 0 | 0 | 1 |
| Controls/MediaEditorSurface.xaml | 0 | 0 | 1 |
| Controls/MessagePopup.xaml | 0 | 1 | 0 |
| Controls/Messages | 0 | 21 | 40 |
| Controls/NativeVideoPlayer.xaml | 0 | 0 | 1 |
| Controls/PaintColorPicker.xaml | 0 | 0 | 1 |
| Controls/PaintEntityLayer.xaml | 0 | 0 | 1 |
| Controls/PaintTabs.xaml | 0 | 0 | 1 |
| Controls/PaintToolbar.xaml | 0 | 0 | 1 |
| Controls/PatternBackground.xaml | 0 | 0 | 1 |
| Controls/PlaybackHeader.xaml | 0 | 1 | 0 |
| Controls/PlaybackMasterHeader.xaml | 0 | 0 | 1 |
| Controls/PlaybackOverlay.xaml | 0 | 0 | 1 |
| Controls/PollMediaButton.xaml | 0 | 0 | 1 |
| Controls/ProfileColorBadge.xaml | 0 | 0 | 1 |
| Controls/ProfileGiftsCover.xaml | 0 | 0 | 1 |
| Controls/ProfileHeader.xaml | 0 | 0 | 1 |
| Controls/RichEditor | 0 | 0 | 1 |
| Controls/SettingsSuggestionCard.xaml | 0 | 0 | 1 |
| Controls/StartupSwitch.xaml | 0 | 1 | 0 |
| Controls/StickerPanel.xaml | 0 | 1 | 0 |
| Controls/Stories | 0 | 0 | 9 |
| Controls/TabbedPageHeader.xaml | 0 | 0 | 1 |
| Controls/TrimToolbar.xaml | 0 | 0 | 1 |
| Controls/UnconfirmedSessionCard.xaml | 0 | 0 | 1 |
| Controls/Views | 0 | 0 | 6 |
| Controls/Wallet | 0 | 0 | 1 |
| Controls/WalletCard.xaml | 0 | 0 | 1 |
| Views/Authorization | 0 | 0 | 7 |
| Views/BlankPage.xaml | 0 | 1 | 0 |
| Views/Business | 9 | 0 | 4 |
| Views/Calls | 0 | 0 | 8 |
| Views/ChatBusinessRepliesPage.xaml | 0 | 0 | 1 |
| Views/ChatEventLogPage.xaml | 0 | 1 | 0 |
| Views/ChatPage.xaml | 0 | 1 | 0 |
| Views/ChatPinnedPage.xaml | 0 | 1 | 0 |
| Views/Chats | 0 | 1 | 11 |
| Views/ChatScheduledPage.xaml | 0 | 1 | 0 |
| Views/ChatView.xaml | 0 | 1 | 0 |
| Views/ChatWelcomeMessagesPage.xaml | 0 | 0 | 1 |
| Views/Communities | 0 | 0 | 3 |
| Views/Create | 0 | 0 | 4 |
| Views/DebugPage.xaml | 0 | 0 | 1 |
| Views/DiagnosticsPage.xaml | 0 | 1 | 0 |
| Views/Folders | 0 | 2 | 3 |
| Views/Gifts | 0 | 0 | 3 |
| Views/Grams | 0 | 0 | 2 |
| Views/Host | 0 | 0 | 7 |
| Views/InstantPage.xaml | 0 | 1 | 0 |
| Views/LandingPage.xaml | 0 | 0 | 1 |
| Views/MainPage.xaml | 0 | 1 | 0 |
| Views/Monetization | 0 | 0 | 4 |
| Views/News | 0 | 0 | 1 |
| Views/Payments | 0 | 0 | 3 |
| Views/Popups | 1 | 16 | 72 |
| Views/Premium | 0 | 0 | 7 |
| Views/Profile | 0 | 0 | 17 |
| Views/ProfilePage.xaml | 0 | 1 | 0 |
| Views/RevenuePage.xaml | 0 | 0 | 1 |
| Views/Settings | 28 | 17 | 18 |
| Views/SettingsPage.xaml | 1 | 0 | 0 |
| Views/Stars | 0 | 0 | 20 |
| Views/Stories | 0 | 0 | 5 |
| Views/Supergroups | 0 | 9 | 9 |
| Views/Tabbed | 0 | 0 | 1 |
| Views/Users | 0 | 0 | 3 |
| Views/Wallet | 0 | 0 | 26 |

Machine-readable per-screen worklist: DESKTOP-GUI-INVENTORY.json.
Known adapter gaps and device checks remain in DESKTOP-PORT-STATUS.md and DESKTOP-DEVICE-CHECKLIST.md.
