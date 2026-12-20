# Material 3 redesign plan

How Cubiomes Viewer moves from FluentTheme to Material Design 3 (M3), in look and in interaction, on desktop, in the browser and on Android. Hard requirement: every interactive element keeps the hand cursor.

This plan is based on:

- a read of the whole UI layer;
- four Material libraries installed against Avalonia 12.2.2 and rendered with the app's own controls;
- two throwaway prototypes of the real app, one per M3 library, each rendered headless in light, dark, desktop and phone layouts, published with Native AOT and started from the AOT binary.

The preview canvas shows the target design as an interactive mock-up, next to these real renders.

## 1. Short answers

**Material.Avalonia vs Material3.Avalonia.**

- **Material.Avalonia** implements Material Design 2, and on purpose. Its M3 request (#183) was closed as not planned, and its recent changes "better match m2 guidelines". It is mature and well maintained, but its look is the 2018 one: square raised buttons, underlined fields, full-width tabs. It cannot deliver M3 without restyling almost everything ourselves.
- **Material3.Avalonia** (greepar) is a real M3 implementation, and the most complete one:
  - it turns any seed colour into the full M3 scheme (HCT, 9 scheme variants, contrast levels);
  - it ships 82 native control themes;
  - it adds a navigation rail, navigation bar, icon buttons, chips, cards, sheets and a snackbar, all derived from the native controls.

  Its drawbacks:
  - it is a one-person preview (0.2.0-preview.1) with 29 commits in July and August 2026 and none since;
  - it was built for Avalonia 12.1.1, and one of its control themes fails to load under 12.2.2;
  - its Density setting does nothing yet.

**Recommendation: neither of the two as named. Use CCSWE.Avalonia.Material** as the base theme, and keep Material3.Avalonia as the fallback. CCSWE is also a full M3 theme that restyles the native controls, and:

- **it is maintained:** 43 releases since June 2026, the latest on 20 December, and its major version tracks Avalonia's;
- **its Compact density works:** the world bar fits on one row at 1280 px;
- **it has the colour roles the app needs:** success, warning and info, plus high-contrast variants.

What it lacks we can add in the app:

- **Seed colours:** we generate the M3 palette from the Cubiomes green once and give it as resources.
- **A navigation rail and bar:** we style our existing rail list, or use the library's `NavigationRail` style once checked.

| | Material.Avalonia | Material3.Avalonia | CCSWE.Avalonia.Material | Md3.Avalonia |
|---|---|---|---|---|
| Design | M2, on purpose | M3 | M3 | M3 and Expressive |
| Latest | 3.22.1 (5 Dec 2026) | 0.2.0-preview.1 (30 Aug 2026) | 12.5.5 (20 Dec 2026) | 0.5.6-preview.1 (5 Nov 2026) |
| Maintenance | active, 5 authors | 1 author, quiet since August | about weekly, mostly 1 author | 1 author plus AI agents |
| Native controls restyled | yes | yes | yes | no (own `Md*` controls) |
| Colour | primary and secondary only | seed → full scheme | fixed palette, all roles replaceable | seed → full scheme |
| Density | MD2 sizes | setting is a no-op | Normal and Compact, works | – |
| Browser | demo (alpha) | gallery | demo | not a target |
| Our Native AOT build | – | no new warnings, runs | no new warnings, runs | – |
| Verdict | not M3 | most M3, riskiest | **recommended** | rule out |

**Hand cursor.** I measured it with Avalonia's headless platform, on the controls themselves. With the app's own cursor styles kept, every interactive control gets the hand cursor under both M3 libraries. That includes the ones the libraries leave out: drop-downs, list rows and menu items, and with CCSWE also check boxes, radio buttons, switches, tabs and drop-down buttons. App styles take precedence over the library's control themes, so the guarantee lives in our styles and a test pins it (Phase 0).

## 2. What the app has today

- **Theme:** `FluentTheme` with a custom palette (`App.axaml`, `Accents/Themes.axaml`), plus about 630 lines of app styles in `Accents/Styles.axaml`.
- **Colours:** app keys (`RegionColor`, `RegionColorDamp`, `BorderColor`, `FontColor`, `FontColorDamp`, `AccentColor`, `ProgressColor`, `MapBackgroundColor`, `SuccessColor`, `WarningColor`, `ErrorColor`) in light and dark, plus the map's own marker colours, which are content and stay.
- **Icons:** Material Symbols already (`Assets/Icons`), shown by `SvgIcon` with an outlined and a filled form. No change is needed.
- **Hand cursor:** set in `Styles.axaml` for Button, ComboBox, CheckBox, RadioButton, ToggleButton, DropDownButton, TabItem, the spinner buttons, rail and result list items, and a few classed buttons. The rows of open menus and drop-down lists (MenuItem, ComboBoxItem) have none today.
- **Layout:**
  - `DesktopShellView`: world bar, rail, side panel, map, status bar.
  - `MobileShellView`: world bar, map, bottom sheet and bottom navigation, used below 720 px.
  - Five panels: Layers, Search, Analysis, Export, Settings.
  - Map overlays: selection callout, legend, task card, context menu.
  - Window notifications.
- **Controls in the views:** Button 53, ComboBox 43, NumericUpDown 32, CheckBox 23, Separator 19, InfoHint 17, MenuItem 13, TextBox 11, ToggleButton 6, Expander 3, DropDownButton 3, ListBox 4, TabControl 1, ProgressBar 1, ColorPicker 1.
- **Fluent-specific parts to rework:**
  - selectors into Fluent templates (`/template/ ContentPresenter#PART_ContentPresenter` for the info, condition-header and expander toggles; `/template/ Border#PART_BorderElement` for the pending seed box and the callout title);
  - the `accent` button class;
  - the ColorPicker's Fluent theme include.
- **Tests tied to the look:**
  - `StatusBarViewTests` reads the `ProgressColor` and `RegionColor` resources and checks the progress fill and text positions in pixels (1 px top border, 12 px inset, 16 px gap).
  - `AnalysisPanelViewTests` finds the `accent` buttons.
  - `SearchPanelViewTests` and `MapHostViewTests` find controls by class (`condition-header`, `card-close`, `results`, `callout-title`, `legend-title`, `expander`, `chest-list`).

## 3. Target design

The interactive mock-up on the preview canvas shows each of these choices; its Tweaks switch the open ones.

**Colour.**
- An M3 scheme from the seed `#2f8f5b` (today's accent), tonal spot. Light and dark follow the existing Theme setting; high contrast is optional.
- Key roles, light / dark:
  - primary `#2c6a46` / `#94d5a8`
  - primary container `#aff1c3` / `#0e5130`
  - secondary container `#d1e8d5` / `#374b3d`
  - surface `#f6fbf3` / `#0f1511`
  - surface container low `#f0f5ee` / `#181d19`
  - surface container `#eaefe8` / `#1c211d`
  - on surface variant `#414942` / `#c0c9c0`
  - outline variant `#c0c9c0` / `#414942`
- Map marker, slime, measure and selection colours stay as they are.

**Type.** The M3 type scale on the existing classes:

| Existing class | M3 style | Notes |
|---|---|---|
| `TextBlock.title` | Title Large (22) | |
| `TextBlock.section` | Title Small (14, medium) | in primary |
| `TextBlock.field-label` | Label Medium (12) | in on-surface-variant |
| `TextBlock.damp` | Body Small (12–13) | |
| `TextBlock.status` | Label Small | |

The font stays Inter unless you prefer the theme's.

**Shape.**

| Element | Radius |
|---|---|
| Buttons and chips (pill) | full |
| Text fields and menus | 4 |
| Cards, callout and legend | 12 |
| Side sheet | 16 (top) |
| Bottom sheet | 28 (top) |
| Rail and bar indicator | 16 |

**Elevation.** Surfaces carry the M3 tonal levels: chrome on surface container, the side panel on surface container low, popups on surface container or high with level 2 shadows. Borders become outline-variant dividers.

**Density.**
- Compact on desktop: 40 px fields, 32–36 px buttons, 36 px list and menu rows.
- Optionally comfortable (M3 default) in the phone layout.

**Shell.**

| Area | M3 treatment |
|---|---|
| World bar | outlined fields with floating labels (Seed, Version, Dimension, Height); standard icon buttons; "Recent" as a text button with a menu; "Large biomes" as a filter chip. Option: zoom, home, go-to and pin as a floating toolbar on the map. |
| Rail | M3 navigation rail: 80 px wide, 56 × 32 active pill, filled icon when active, labels from the existing `LayersLabel`… properties. Clicking the open item still closes it. |
| Side panel | standard side sheet on surface container low; footer actions on a divider |
| Phone | M3 navigation bar with labels; bottom sheet with 28 px corners |
| Status bar | stays; optionally the full-height progress fill becomes a 4 px M3 linear indicator (this changes `StatusBarViewTests`) |

**Components.**
- **Buttons** get one emphasis each:

  | Emphasis | Used for |
  |---|---|
  | Filled | today's `accent`: Start search, Run, Export, Save |
  | Outlined | secondary actions: Clear, Stop, New, Import… |
  | Text | small inline actions: All, None, Copy, Use visible area |
  | Standard icon button | icon-only actions: close, remove, info, toolbar icons |
  | Destructive | delete actions |

- **Structure feature filters** become filter chips.
- **Condition cards** become outlined cards (12 px) with the existing chevron.
- **Settings:** the Theme choice becomes a segmented button. On/off settings become switches, or stay check boxes if you prefer; lists keep check boxes.
- **Popups:**
  - The selection callout becomes an elevated card.
  - The context menu, flyouts and drop-down lists become M3 menus.
  - Notifications become snackbars (inverse surface); the update notice becomes a snackbar or banner with its three actions.
- **State layers:** hover 8 %, pressed 10–12 %, a focus ring in primary.

**Hand cursor.** It stays on every interactive element and is extended to menu items, drop-down items, all list rows, chips, rail and bar items. Text fields keep the text cursor.

## 4. Architecture

1. **One theme switch in `App.axaml`.**
   - `FluentTheme` and the ColorPicker's Fluent include give way to the library's theme (`<theme:MaterialTheme DensityStyle="Compact"/>`). They are never loaded together: Material3.Avalonia's docs forbid it, and CCSWE needs no base theme.
   - `Avalonia.Themes.Fluent` leaves `Directory.Packages.props` at the end.
2. **An app-owned token layer.**
   - `Accents/Palette.axaml` holds the generated M3 roles for light and dark, as `Color` and brush resources under the library's role names.
   - The app's own keys stay as aliases with the same values (`RegionColor` → surface container, `FontColorDamp` → on surface variant, `ProgressColor` → secondary container…).
   - This keeps tests and code that read those keys working, and it makes a library swap a one-file change.
   - A small script, or a checked-in table, produces the palette from seed and scheme. Changing the seed later is regenerating one file.
3. **Native controls plus classes.**
   - Views keep native `Button`, `ToggleButton`, `ListBox` and so on, and keep their current class names. Tests find controls by type and class, so they keep working.
   - Emphasis is added as the library's classes (`Filled`, `Outlined`, `Text`, `Icon`, `Destructive` in CCSWE), next to the app's classes.
   - Library-specific control types are used only where no native control fits (none needed so far with CCSWE).
4. **`Styles.axaml` rewritten in place.**
   - Layout rules stay.
   - Colour setters move to role brushes.
   - Fluent template-part selectors are replaced with properties the M3 templates honour, or with small app templates (InfoHint, panel resizer).
   - The cursor block grows to the full list above.
5. **Platform heads.**
   - Browser: `wwwroot/index.html` and `app.css` (splash colours) move to the M3 surface and primary colours.
   - Android: `Resources/values*/colors.xml` (splash `#F3F3F3` and `#202020`) moves to `#f6fbf3` and `#0f1511`.
   - Desktop: unchanged.

## 5. Phases

Each phase is one pull request and keeps `dotnet test` green.

**Phase 0: guardrails and platform spike** (before any visual change)
- Add `HandCursorTests`. It builds every view headless, finds every interactive control and asserts `Cursor == Hand`. It runs against today's Fluent UI first, so it pins the requirement.
- Add a theme smoke test: the app's styles load in light and dark, and every resource key the app uses resolves.
- Add the chosen library on a branch. Then check:
  - the browser build (WebAssembly AOT and trimming, as CI publishes it) and the Android build start and draw the map;
  - the ColorPicker renders without Fluent; if not, plan an M3 swatch button with a `ColorView` flyout;
  - the notification cards;
  - floating labels on TextBox;
  - the library's `NavigationRail` style.

**Phase 1: foundation**
- Swap the theme.
- Add `Palette.axaml` with the aliases.
- Apply the type scale, shapes and compact density.
- Map every colour setter in `Styles.axaml` to roles.
- Replace the Fluent template-part selectors.
- Give every button its emphasis class.
- Result: the app is fully M3-coloured and looks consistent, with the layout unchanged.

**Phase 2: shell**
- World bar: fields, icon buttons, Recent menu, Large biomes chip, and the map-controls choice.
- Navigation rail and navigation bar.
- Side sheet and bottom sheet.
- Status bar progress.

**Phase 3: panels**
- Layers: filter chips for structure features, list rows.
- Search: condition cards, the add-condition menu, the footer actions, the results list.
- Analysis: M3 tabs.
- Export.
- Settings: segmented theme, switches, expanding rows.

**Phase 4: map overlays and messages**
- Selection callout card.
- Context menu and nearest-search sub-menus.
- Legend.
- Task card.
- Hover chip.
- Snackbar notifications and the update notice.

**Phase 5: polish and platforms**
- State layers and motion durations.
- Contrast check of every text and role pair.
- Browser and Android splash colours.
- README screenshot.
- Remove the Fluent package.
- Re-run the Native AOT, browser and Android CI jobs.

## 6. Files affected

| File | Change |
|---|---|
| `Directory.Packages.props`, `Cubiomes_Viewer/Cubiomes_Viewer.csproj` | add the theme package; finally remove `Avalonia.Themes.Fluent` |
| `Cubiomes_Viewer/App.axaml` | theme element, palette include, no ColorPicker Fluent include |
| `Cubiomes_Viewer/Accents/Themes.axaml` | becomes aliases over the generated `Palette.axaml`; marker colours unchanged |
| `Cubiomes_Viewer/Accents/Styles.axaml` | role brushes, type scale, shapes, density, cursor block, no Fluent template parts |
| `Cubiomes_Viewer/Views/DesktopShellView.axaml`, `MobileShellView.axaml` | rail and bar items with labels, sheet shapes |
| `Cubiomes_Viewer/Views/WorldBarView.axaml` | field labels, icon buttons, chip, optional floating map controls |
| `Cubiomes_Viewer/Views/*PanelView.axaml`, `ExportView.axaml`, `SettingsView.axaml` | emphasis classes, chips, switches, segmented theme, cards |
| `Cubiomes_Viewer/Views/SelectionCalloutView.axaml`, `LegendView.axaml`, `NearestSearchView.axaml`, `StatusBarView.axaml`, `UpdateNoticeView.axaml` | M3 surfaces and actions |
| `Cubiomes_Viewer/Controls/InfoHint.cs` (template in `Styles.axaml`) | standard icon toggle |
| `Cubiomes_Viewer/Service/NotificationServ/NotificationService.cs` | snackbar classes if the cards become snackbars |
| `Cubiomes_Viewer.Browser/wwwroot/index.html`, `app.css`; `Cubiomes_Viewer.Android/Resources/values*/colors.xml` | splash colours |
| `Cubiomes_Viewer.Tests` | new hand-cursor and theme tests; `StatusBarViewTests` only if the progress style changes |

Unchanged: view models, services, the engine, the map renderer and its layers, marker glyphs, icons.

## 7. Risks

| Risk | Answer |
|---|---|
| The library stalls or breaks on a later Avalonia | Pin the version. The palette and aliases are ours, and views use native controls, so a swap touches `App.axaml`, the class names and `Styles.axaml`. Material3.Avalonia is the tested fallback. |
| Browser or Android build differs from desktop | Phase 0 builds both before any visual work. |
| ColorPicker has no M3 theme | Check in Phase 0; replace it with a swatch button and `ColorView` if needed. |
| M3 sizes crowd the dense panels | Compact density plus the type scale. The Settings render shows the one clipped value ("2 (double)") to fix. |
| Tests tied to pixels and resource keys | Aliases keep the keys; the status-bar layout stays unless you choose the linear indicator. |
| Hand cursor lost somewhere | `HandCursorTests` covers every view. |

## 8. Decisions needed

1. **Library:** CCSWE.Avalonia.Material (recommended) or Material3.Avalonia?
2. **Colour:** seed `#2f8f5b`, tonal spot or fidelity? Offer high contrast?
3. **Density:** compact on desktop, comfortable on phones?
4. **Map controls:** in the world bar as today, or floating on the map?
5. **Settings:** switches for on/off settings, or keep check boxes?
6. **Font:** keep Inter, or use the theme's?
7. **Hand cursor:** also on menu items, list rows and chips, which have none today?
8. **Status bar:** keep the full-height progress fill, or use an M3 linear indicator?
