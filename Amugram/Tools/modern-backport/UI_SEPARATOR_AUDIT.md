# GUI separator audit — current pass

Status: targeted source pass; not a claim that every screen has been visually reviewed.

## Reviewed surfaces

- `Views/Settings/SettingsAppearancePage.xaml`: removed the trailing separator after the final `DistanceUnits` row and the single `StickersAndMasks` row by setting `SeparatorVisibility="Collapsed"`. Internal theme/accent and text-size dividers remain because they separate controls inside a shared card.
- `Themes/Generic.xaml`: inspected the `HeaderedControl` and `BadgeButton` templates. `HeaderedControl` itself does not draw a line. The BadgeButton trailing divider was drawn unconditionally in its template; the new per-control visibility property is used above. Parent agent owns the shared template/DP change.
- `Common/CommonStyles.xaml`: inspected `CheckButtonStyle`; its separator brush is a border resource, not a standalone line element. Keep per-row switch styling unless a rendered screen proves it is visually redundant.
- `Views/Settings/SettingsNetworkPage.xaml`: checked the statistics cards. Their separators are explicit between Sent/Received/Duration rows; the last rows have no explicit trailing rectangle. Keep these internal separators.
- `Views/Settings/SettingsStickersPage.xaml`: checked the sticker/mask tiles and their cards. No standalone divider is present between the cards; tile spacing/card edges separate them.
- `Views/Settings/SettingsPrivacyAndSecurityPage.xaml`: repeated one-DIP rectangles are between rows in the same card and are intentional. The final row of each card does not get a separator rectangle.
- `Views/Settings/SettingsDataAndStoragePage.xaml` and `SettingsNotificationsPage.xaml`: inspected row separators; the explicit rectangles are between rows within continuous settings cards, not trailing lines after a card.
- `Views/Settings/SettingsNightModePage.xaml` and `SettingsPasswordPage.xaml`: internal separators divide related options in shared cards. No clear redundant trailing separator identified in this pass.
- `Themes/Generic.xaml`: the `BadgeButton` template divider now has a per-control `SeparatorVisibility` switch. Do not remove it globally: many button rows intentionally use it as their in-card divider. Only known terminal rows should opt out.

## Focused evidence

- `Test-AppearanceSettingsMobileRedesign.ps1` passes with assertions that the final distance and sticker rows suppress trailing lines.
- `SettingsAppearancePage.xaml` parses as XML.
- A Release Lumia frame is still needed before treating the visual cleanup as accepted.

## Scope note

This pass did not remove the intentional internal row dividers listed above. A full-screen visual sweep still requires Lumia frames; source inspection alone cannot establish that every separator is visually redundant. Any newly reported screenshot should be added here with the exact control and rendered result.

## Next GUI-wide audit areas

Continue by scanning screen-specific `Rectangle`/`Border` elements using separator brushes, 1-DIP row templates, and repeated adjacent card boundaries. For every candidate, distinguish an intentional row separator from a redundant trailing line. Record exact file/control and verify the resulting rendered frame; do not globally hide separators.
