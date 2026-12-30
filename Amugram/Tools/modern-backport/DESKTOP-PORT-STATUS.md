# Current Unigram Desktop port

Source: Telegram/Unigram v13.4, commit bb6c017ffd87ba97fbd76b21312d01959e3a325f (2026-12-11).
This is an ongoing source port, not complete current-client parity. The full XAML
inventory was regenerated against that pinned source on 2026-12-13.

Current development revision: .294. The recent .291/.292 chat-list work moves
heavy rich-preview rendering into the virtualization phase and rejects stale row
callbacks; .293/.294 port bounded Unigram-style structured previews and rich drafts.
ARM Debug was installed on Lumia 640 and launch, list scrolling, chat open/back
and row persistence were confirmed. Full rich-post preview parity still needs a
live channel sample on-device.

## Integrated layouts and behavior

- Business hub: original item template, icons, gradient and server feature ordering.
  The 3D header uses the source fallback icon on ARM32; subscription/payment UI is not ported.
- Location: address, map picker, circular map and own-avatar pin, clear, dirty state,
  server save and errors. Uses the retained Mobile map picker and TDLib map thumbnail.
- Hours: day rows, open/closed switches, timezone and original ChooseHours layout.
  Supports all-day/overnight intervals, overlap merging and Sunday rollover.
- Intro: original title/message/sticker layout and preview, greeting sticker fallback,
  sticker selection and reset. Preview motion is disabled; subscriptions detach on close.
- Greeting/away messages: source enable/recipients/inactivity/schedule/offline sections.
  Categories and private chats share one selection window. Switching recipient modes
  preserves independent drafts; cancelling does not mutate cached account settings.
  Creating/editing the reserved quick reply still uses a compatibility editor.
- Connected bots: source search/selection and all 14 permission controls, recipient
  categories and explicit included/excluded chat lists. Rights use named fields;
  financial rights default off. Nothing is connected or saved until Done.
- Chat links: source list/editor layouts, rich message input and emoji, preview,
  copy, rename and confirmed deletion. List-row text rendering remains simplified.
- Quick replies: source list/cell layout and panel, create/rename/delete/reorder.
  Server order is authoritative, including empty lists. Collection diffs preserve
  existing rows. The message editor itself is still a compatibility form.
- Common settings controls: original settings button, expander, headered container,
  footer, panel, checkbox and radio templates with 15063 adapters. Modern Desktop
  glyphs have a separate font; existing icon and ARM native binaries are unchanged.
- Settings root: original section order and row template, compact account header,
  dedicated profile editor and power-saving entry. The 15 colored icons are normal
  frames exported by executing the original generated paths/gradients/transforms
  in an offline host. Mobile decodes 96px transparent PNGs; no icon animation or new
  Composition Shapes runtime is needed. The retained photo menu temporarily takes
  the place of the not-yet-ported modern QR scene; account switching and paid/wallet
  root rows are not integrated yet.
- Privacy/security: source section order and rule layouts, including bio, birthday,
  profile audio, voice/video notes, gifts and new-chat/fee rules. Existing rule types
  unknown to the editor survive saves. Fee/capability paths use mocks only; free
  accounts preserve protected gift-type values. Public fallback photo/video selection
  and removal use the retained Mobile media editor/generation service.
- Archive settings and default message auto-delete: original layouts and native
  snap-point duration wheel. Loaded server values are retained; cancel/load do not
  write, failed saves stay reviewable, and protected archive options remain intact.
- Profile editor: source name/bio/account/birthday/personal-channel/Business sections,
  source Gregorian birthday wheel and linked privacy footers. Warm account data is
  reused, nested navigation preserves drafts, and partially successful name/bio
  saves can be retried without repeating the acknowledged name update. Phone and
  username changes keep the existing working Mobile flows. Emoji/sticker avatar
  creation and profile colors remain on the worklist.
- Power saving: original automatic policy, tri-state category groups and settings
  layout, with a 15063 CoreDispatcher/event adapter. GIF, sticker and emoji automatic
  playback pauses when the system saves energy or the owning list/window is hidden;
  stored category choices are restored. Manual playback remains separate. Motion
  preferences suppress frame navigation transitions. Call/audio transports are not
  stopped or replaced. Ambient call/material controls are omitted until those
  source visual surfaces are integrated.
- Devices and connected websites: original current/other-session rows and detail
  dialog, call/secret-chat permissions and inactivity TTL choices. TTL initialization
  preserves unknown server values without writing; failed changes keep the previous
  selection. Device icons are static source glyphs; rename/restarting TDLib with
  overridden device parameters and animated device icons are not integrated.
- Data/storage: original section order and inline photo/video/file category
  expanders, plus the existing Mobile voice/camera/call preferences. Inline changes
  preserve cellular bits and unrelated limits; loading/reloading does not write.
  Desktop's fixed-width limit row stacks on narrow phones. Video preloading is not
  exposed because the retained download pipeline has no corresponding behavior.
- Passkeys: original list/header/footer and animation, credential dates and confirmed
  deletion. Rows disappear only after a successful server acknowledgment. FIDO
  credential creation is unavailable on 15063; the page explains that limitation.
  Software custom-emoji icons currently use the source generic key glyph.
- Language: source search and radio list, current/suggested/English ordering,
  message/chat translation affordance settings and account-scoped persistence.
  Existing active per-chat translations stay reachable when the global affordance
  is hidden. Protected translation settings use mocked capability checks only.
  Automatic language recognition/exclusions and list-radio position accessibility
  peers remain on the worklist; no unsupported native recognizer was added.
- Blocked senders: original header/animation and source ProfileCell geometry.
  Notification-exception rows reuse that template and show the source mute/preview/
  custom-sound descriptions. Avatar updates skip unrealized rows instead of aborting
  the rest of the list. ProfileCell story rings and the full modern identity/bot-
  verification control remain unported; names use retained Mobile emoji rendering.
- Story privacy: original audience/exception/duration/profile/protection layout,
  rich caption/emoji/send footer, plural labels and preserved draft on cancellation.
  Paid duration paths are checked with mocks, never purchases or feature activation.
- Story tiles: original StoryCell template; archive is a separate page. Mobile fills
  one decoded image layer to avoid redundant drawing.
- Photo crop workspace: actual Desktop ImageCropper, rotation wheel and CropToolbar.
  Supports touch zoom/pan, free angle, quarter-turns, mirror and crop undo/redo.
  Nondestructive state reopens against the original file. Export is 720x1280 PNG;
  working decode is capped at 1536 pixels to bound Mobile memory.
- Story editor: all five source PaintTabs, original picker shell with lazy Mobile
  sticker/custom-emoji/GIF drawers, original text/shape toolbars and inline text
  editor template. Narrow windows use icon tabs and wrapped brush tools.
- Text/shape layer: actual upstream entity models, text/font/frame renderer and all
  five shape geometries. Multiple text objects, source frame styles/alignment/fonts,
  move/rotate/scale handles, two-finger gestures, deletion and shared export drawing.
  Text layouts are cached; only explicit changes invalidate the canvas.
- Stickers: retained ARM32 TGS/WebP/video/VP9 paths decode image-export frames;
  repaintable emoji are white. Assets download before placement and are cached,
  disposed on unload and reloaded after device/lifecycle changes. Missing rasters
  fail preparation rather than silently disappearing from the sent photo.
- Drawing: actual upstream PencilCanvas, all tool renderers, hold-to-fill,
  shape recognizer and original shapes.dat templates. Arrow, marker, neon and
  eraser use upstream rendering. Blur is disabled for story frames, as upstream.
  Mobile stops rendering callbacks/timers and releases owned targets on unload.
- Unified source-style history orders strokes (including erasing), created objects
  and crop commits; async raster restoration serializes and rolls back on failure.
  Story artwork stays fixed in the 9:16 frame while the media underneath is cropped,
  matching EditStoryPopup.InitializeFrame. Export draws ink on a separate transparent
  surface so erasing never erases the underlying photo.

Feature pages use an app-owned opaque theme brush. Active Telegram language-pack
translations take precedence over exact English fallbacks from the pinned XML.
Source story import is rerunnable without duplicating properties or navigation.

## Still incomplete

- Full MediaEditorSurface video player/trim/export integration, story widgets
  (location/link/reaction/weather/photo/music), custom color picker/eyedropper and
  continuous animated asset previews. Current placed sticker/GIF previews are still.
- Full upstream shape-specific corner/tail/bend handles, view zoom/guides and the
  remaining entity context-menu actions. The current layer uses shared scale/rotate
  handles and keeps the upstream model/renderer, with Mobile pointer adapters.
- Quick-reply conversation editor, richer chat-link/reply row media previews and
  reactive avatar updates in those newly ported cells.
- Full sticky headers, identity/badge/custom-emoji canvas adapters,
  subscription/promo/payment screens and remaining Desktop pages.
- Full on-device layout, gesture, memory, heat and performance verification.
  An ARM compilation does not establish those properties.

Main-page story visibility never controls profile/management/publishing or story
viewing from messages and links. Saved Messages topics remain removed. Retained
ARM32 WebRTC/call binaries and H264 payload types 104/105 are not replaced.

## Validation

- `Test-DesktopBusiness.ps1`: real interval/dirty-state/settings methods; recipient
  cloning, mutual exclusion, independent mode drafts and all 14 bot rights with mocks.
- `Test-SharePickerState.ps1`: real picker and command predicates; category-only/empty
  confirmation, next-picker reset and no forwarding without a destination.
- `Test-DesktopQuickReplies.ps1`: real store/order/diff logic, server-empty state,
  logout and stable collection rows without Reset.
- `Test-DesktopStoryOptions.ps1`: real duration/send handlers with mocks; no posting
  or purchases. `Test-StoryDrawingHistory.ps1`: actual upstream PencilCanvas undo/redo,
  erasing, committed state and tool-width round trips.
- `Test-DesktopEditorHistory.ps1`: actual cross-domain ordering, failed restoration
  rollback, serialization and branch invalidation.
- `Test-DesktopPaintRenderer.ps1`, `Test-DesktopPaintGestures.ps1`,
  `Test-DesktopShapeRecognizer.ps1`: actual model/renderer math, gestures and
  recognition against the original binary templates, without GPU/account requests.
- `Test-DesktopCropGeometry.ps1`: actual orientation/export math and ratio handling.
- `Test-DesktopPencilWeight.ps1`: actual relative-drag handlers, clamping, pointer
  isolation, cancellation/capture loss and zero-width handling.
- `Test-DesktopResources.py`: XAML, strings/plurals, source font and animation hashes.
- `Test-DesktopProfileDraft.ps1`, `Test-DesktopAutoDelete.ps1`, `Test-DesktopArchive.ps1`:
  actual loading/save/confirmation logic with warm caches, cancellation, failures
  and partial retries. `Test-DesktopGiftPrivacy.ps1` and
  `Test-DesktopNewChatPrivacy.ps1` exercise paid request handling exclusively with
  mocks; no purchases or paid account features were enabled.
- `Test-DesktopPowerSaving.ps1`: actual policy with mocked Windows battery/effects/
  motion APIs; category preferences survive temporary energy-saving overrides.
- `Test-DesktopIcons.py`: original source hashes, generated geometry/PNG provenance,
  transparency, nonempty and unclipped 96px captures. The contact sheet was visually
  inspected before recording the bitmap snapshot manifest.
- `Test-DesktopSessions.ps1`, `Test-DesktopData.ps1`, `Test-DesktopPasskeys.ps1`
  and `Test-DesktopLanguage.ps1`: production preference/acknowledgment logic,
  initialization without writes, account isolation and failure/concurrency paths.
  Session and credential removals were not performed on any real account.
- Existing navigation, live-theme, forwarding, story access/management/back tests;
  package integrity and retained ARM runtime checks remain required before shipping.

Do not describe development .281 as a completed full-GUI port.
