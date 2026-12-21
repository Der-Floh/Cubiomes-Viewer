# Material 3 redesign plan

How Cubiomes Viewer moves from FluentTheme to Material Design 3 (M3), in look and in interaction, on desktop, in the browser and on Android. Hard requirement: every interactive element shows the hand cursor.

This plan is based on:

- a read of the whole UI layer;
- four Material libraries installed against Avalonia 12.2.2 and rendered with the app's own controls;
- two throwaway prototypes of the real app, rendered headless in light, dark, desktop and phone layouts, published with Native AOT and started from the AOT binary.

The preview canvas shows the target design as an interactive mock-up, next to those renders.

## 1. Decisions

| # | Topic | Decision |
|---|---|---|
| 1 | Library | **Material3.Avalonia** (greepar), 0.2.0-preview.1 |
| 2 | Colours | The M3 default scheme (tonal spot) generated from the Cubiomes green `#2f8f5b` |
| 3 | Density | Compact by default, Roomy (the M3 default sizes) as a setting; Roomy was the default until the first test builds |
| 4 | Map controls | Floating on the map |
| 5 | Settings | Switches for on/off settings; lists keep check boxes |
| 6 | Font | The library's default |
| 7 | Hand cursor | On every interactive element, menu items, list rows and chips included |
| 8 | Status bar | Keeps the full-height progress fill |

## 2. Why Material3.Avalonia, and what it needs from us

What it gives:

- **The M3 colour system from a seed.** `SeedColor` gives the whole scheme (HCT), switchable at runtime, with 9 scheme variants and contrast levels.
- **82 native control themes.**
- **M3 controls derived from native ones:**

  | M3 control | Derives from |
  |---|---|
  | `NavigationRail` / `NavigationRailItem`, `NavigationBar` / `NavigationBarItem` | `ListBox` / `ListBoxItem` |
  | `IconButton` | `Button` |
  | `IconToggleButton`, `FilterChip`, `SegmentedButton` | `ToggleButton` |

  So the app's bindings, the toggle selection of the rail, and the tests that find controls by type keep working.
- **Container controls:** `Card`, `Surface`, `Divider`, `SideSheet`, `BottomSheet`, `Snackbar` and setting rows (`SwitchSettingItem`, `ExpandableSettingItem`).
- **The complete M3 token set** as resources:
  - type scale, shape scale and elevation 0–5;
  - motion durations and state-layer opacities;
  - colour roles as `Md3<Role>` and `Md3<Role>Brush`.
- **It already works with the app.** The prototype renders the real app in light, dark, desktop and phone layouts. Its Native AOT build adds no warning beyond today's single `Svg.Model` one, and the binary runs.

What the prototype showed it needs from us:

- **Density.** Its `Density` setting and its size resources are not used yet. Our styles set the compact sizes (shown to work in the prototype).
- **Hand cursor.** Its themes set the hand cursor on buttons, toggles, check boxes, radio buttons, switches, drop-down buttons, tabs and spinner buttons, but not on drop-downs (`ComboBox`), their items, list items or menu items. App styles take precedence, so our cursor block covers the rest, measured on the controls themselves.
- **Avalonia 12.2.** It was built for Avalonia 12.1.1. One of its control themes, the close button of a self-drawn title bar (`Md3DrawnCaptionCloseButton`), fails to load under 12.2.2. The app does not use self-drawn decorations today; Phase 0 checks the platforms where Avalonia might, and the app overrides that theme if needed.
- **Maintenance.** It is a one-person preview with no commits since August 2026.
  - Pin the version.
  - Keep views on native controls with classes wherever the library adds nothing.
  - Keep colours in our styles through the `Md3*` role keys.
  - If it stalls, fork it (Apache-2.0) or move to CCSWE.Avalonia.Material, the tested fallback.
- **ColorPicker.** It has no theme for it. Phase 0 checks whether the ColorPicker renders; if not, the biome colour editor gets an M3 swatch button with a `ColorView` flyout.

Libraries not chosen:

| Library | Why not |
|---|---|
| Material.Avalonia | Material Design 2 on purpose: its M3 request was closed as not planned |
| CCSWE.Avalonia.Material | Also full M3 and actively maintained; it is the fallback |
| Md3.Avalonia | Leaves native controls unthemed and has no browser target |

## 3. Target design

**Colour.**
- `<m3:MaterialTheme SeedColor="#2f8f5b"/>`, tonal spot (the library's default variant). Light and dark follow the existing Theme setting.
- Roles the app uses, light / dark:

  | Role | Light | Dark |
  |---|---|---|
  | primary | `#2c6a46` | `#94d5a8` |
  | primary container | `#aff1c3` | `#0e5130` |
  | secondary container | `#d1e8d5` | `#374b3d` |
  | surface | `#f6fbf3` | `#0f1511` |
  | surface container low | `#f0f5ee` | `#181d19` |
  | surface container | `#eaefe8` | `#1c211d` |
  | surface container high | `#e5eae2` | `#262b27` |
  | on surface variant | `#414942` | `#c0c9c0` |
  | outline variant | `#c0c9c0` | `#414942` |
  | error | `#ba1a1a` | `#ffb4ab` |

- The map's marker, slime, measure and selection colours stay as they are: they are map content.

**Type.**
- The library's font: `Md3FontFamilyPlain`, "Roboto, Segoe UI, Helvetica Neue, Noto Sans, …, sans-serif". The library does not ship Roboto, so each platform shows its first match:
  - Android: Roboto
  - Windows: Segoe UI, unless Roboto is installed
  - macOS: Helvetica Neue
  - Linux: Noto Sans or the system sans
- The browser has no system fonts, so it falls back to Inter, which the app keeps registering.
- Bundling Roboto would make it the same everywhere, at a few hundred KB of font files. That is an open option, not part of this plan.
- The M3 type scale on the existing classes:

  | Existing class | M3 style | Notes |
  |---|---|---|
  | `title` | Title Large (22) | |
  | `section` | Title Small (14, medium) | in primary |
  | `field-label` | Label Medium (12) | in on-surface-variant |
  | `damp` | Body Small (12) | |
  | `status` | Label Small (11) | |

**Shape and elevation.**

| Element | Corner radius |
|---|---|
| Buttons and chips (pill) | full |
| Text fields and menus | 4 |
| Cards, callout and legend | 12 |
| Side sheet | 16 (top) |
| Bottom sheet | 28 (top) |
| Rail and bar indicators | 16 |

- Chrome sits on surface container and the side panel on surface container low.
- Popups sit on surface container or high, with elevation 2.
- Borders become outline-variant dividers.

**Density.**

| Setting | Fields | Buttons | List and menu rows |
|---|---|---|---|
| Roomy (the library's sizes) | 56 px | 40 px | 48 px |
| Compact (default) | 40 px | 32–36 px | 36 px |

- Compact is a new setting under Settings › Appearance, next to Theme and Interface size.
- It is separate from Interface size, which scales everything.

**World bar.**
- Outlined fields with floating labels: Seed, Version, Dimension, Height.
- A standard icon button for the random seed.
- "Recent" as a text button with a menu.
- "Large biomes" as a filter chip.

With the map controls gone from it, the bar fits on one row at 1280 px even at the roomy sizes.

**Map controls.**
- A floating vertical toolbar at the top right of the map: Back, Forward, Go to coordinates (with its flyout), World origin, Place a pin (a toggle), Zoom out, Zoom in.
- It is a pill on surface container high with elevation 3, holding standard icon buttons.
- It belongs to the map view, so the map's own window gets it too.
- In the phone layout it lies in a row along the top right of the map, clear of the bottom sheet.

**Navigation.**
- Desktop: an M3 navigation rail, 80 px wide, with a 56 × 32 active pill, the filled icon when active, and a label under each item. Clicking the open item still closes the panel.
- Phone: an M3 navigation bar with labels.
- The side panel becomes a standard side sheet, and the phone panel a bottom sheet.

**Status bar.**
- It stays as it is: the full-height progress fill behind the texts, now in secondary container.

**Components.**
- **Buttons.** M3A draws an unclassed `Button` as filled, so every non-primary button gets a class:

  | Emphasis | Used for |
  |---|---|
  | Filled | today's `accent` buttons: Start search, Run, Export, Save |
  | `outlined` | secondary actions: Clear, Stop, New, Import… |
  | `text` | small inline actions: All, None, Copy, Use visible area |
  | `danger` | delete actions |
  | `IconButton` | icon-only actions |

- **Fields.** Every field in the panels carries a floating label on its outline. Two fields share a row only when both hold numbers; a drop-down takes the full width, so that its choice is not cut off at the roomy sizes.
- **Layers.** Structure feature filters become `FilterChip`s, and list rows keep check boxes.
- **Search.** Condition cards become outlined cards (12 px) with the existing chevron.
- **Settings.**
  - The theme choice becomes a segmented button (System, Light, Dark), and so does Density (Roomy, Compact).
  - On/off settings become switches in setting rows: label left, switch right, info button kept.
  - Expanders (Zoom limits, Structure salts, Diagnostics) become expandable setting rows.
- **Popups and messages.**
  - The selection callout becomes an elevated card.
  - The context menu, flyouts and drop-down lists become M3 menus.
  - Notifications keep the library's notification cards, coloured by kind: information on surface container high, success on primary container, warnings on an amber container of the app's own (M3 has no warning role) and errors on error container.
- **State layers** (from the library): hover 8 %, pressed 10 %, focus 10 %, and a focus ring.

**Hand cursor.**
- Every interactive element: buttons and their derived controls (icon buttons, chips, segmented buttons), toggles, check boxes, radio buttons, switches, drop-downs and their items, drop-down buttons, tabs, spinner buttons, expander headers, list items (rail, bar, results), menu items, setting rows, and the info toggles.
- Selectors use `:is(…)` so they also match controls derived from those types. Text fields keep the text cursor.

## 4. Architecture

1. **Theme.**
   - `App.axaml` swaps `FluentTheme` and the ColorPicker's Fluent include for `<m3:MaterialTheme SeedColor="#2f8f5b"/>`. The two are never loaded together, as the library's docs require.
   - `Avalonia.Themes.Fluent` leaves `Directory.Packages.props` when nothing uses it.
2. **Colours.**
   - `Styles.axaml` and the views use the library's role brushes (`{DynamicResource Md3SurfaceContainerLowBrush}` and so on) instead of the app's palette keys.
   - `Themes.axaml` keeps only what is the app's own: marker, slime, measure and selection colours, the map background (surface dim), and success and warning (M3 has no such roles; they stay, tuned against the new surfaces).
   - The two tests that read palette keys (`StatusBarViewTests`: `ProgressColor`, `RegionColor`) read the role keys instead.
   - The seed lives in one place. A later "accent colour" setting could set `SeedColor` at runtime; it is not part of this plan.
3. **Density.**
   - A new setting `UiDensity { Roomy, Compact }` in the engine's settings, next to `AppTheme`, stored with the other settings.
   - A small `DensityService`, like `ThemeService`, adds or removes `Accents/Compact.axaml` in `Application.Styles` at start and when the setting changes.
   - `Compact.axaml` sets heights, minimum heights and paddings on fields, buttons, rows and menu items; that is how the prototype made it compact.
4. **Controls.**
   - Views keep native controls and their current class names, so the tests that find controls by class keep working.
   - Library controls are used where they bring M3 behaviour: `NavigationRail` and `NavigationBar`, `IconButton` and `IconToggleButton`, `FilterChip`, `SegmentedButton`, setting rows.
   - Each derives from the native type the tests look for.
5. **Map controls.**
   - A new `MapControlsView` overlay inside `MapHostView`.
   - A `MapControlsViewModel` takes over the labels and the go-to fields and command from `WorldBarViewModel`; the map commands stay on `MapViewModel`.
   - `WorldBarView` loses the seven icon buttons.
6. **Styles.**
   - `Styles.axaml` is reworked in place. Layout rules stay; colour setters move to role brushes; the type scale and shapes come in.
   - The Fluent template-part selectors (`/template/ ContentPresenter#PART_ContentPresenter`, `/template/ Border#PART_BorderElement`) give way to properties the M3 templates honour, or to small app templates (InfoHint, panel resizer).
   - The cursor block grows to the list above.
7. **Platform heads.**
   - Browser: `wwwroot/index.html` and `app.css` splash colours move to M3 surface and primary.
   - Android: `Resources/values*/colors.xml` (splash `#F3F3F3`, `#202020`) moves to `#f6fbf3` and `#0f1511`.

## 5. Phases

Each phase is one pull request and keeps `dotnet test` green.

**Phase 0: guardrails and platform checks** (before any visual change)
- **`HandCursorTests`.** It builds every view headless, finds every interactive control and asserts `Cursor == Hand`. It runs against today's Fluent UI first, so the requirement is pinned before anything moves.
- **Theme smoke test.** The theme and app styles load in light and dark, every resource key the app uses resolves, and every control theme the app's controls use loads.
- **Material3.Avalonia on a branch,** then check:
  - The browser build (WebAssembly AOT and trimming, as CI publishes it) and the Android build start and draw the map; compare the download size.
  - Self-drawn window decorations (Linux with client-side decorations, Wayland, extended client area): add a valid `Md3DrawnCaptionCloseButton` override if Avalonia uses them; report the issue upstream.
  - The ColorPicker and the notification cards under the new theme.
  - Floating labels on TextBox, ComboBox and NumericUpDown.

**Phase 1: foundation**
- Swap the theme and set the seed.
- Move colour setters to role brushes and trim `Themes.axaml`.
- Apply the type scale and shapes.
- Give every button an emphasis class.
- Replace the Fluent template-part selectors.
- Extend the cursor block.
- Result: the app is fully M3 at the roomy size, with the layout unchanged.

**Phase 2: density setting**
- `UiDensity` setting, `DensityService`, `Compact.axaml`.
- The Density segmented button in Settings.
- Tests for applying and storing the setting.

**Phase 3: shell and map controls**
- World bar: fields, Recent menu, Large biomes chip.
- `MapControlsView` floating on the map, in both the main window and the map window.
- Navigation rail and navigation bar.
- Side sheet and bottom sheet.
- Status bar fill colour.

**Phase 4: panels and overlays**
- Layers: filter chips.
- Search: condition cards, add-condition menu, footer actions, results.
- Analysis: M3 tabs.
- Export.
- Settings: segmented theme, switches in setting rows, expandable rows.
- Selection callout, context menu, legend, task card, hover chip.
- Notifications and the update notice.

**Phase 5: polish and platforms**
- Contrast check of every text and role pair; motion durations.
- Browser and Android splash colours.
- README screenshot.
- Remove the Fluent package.
- Re-run the Native AOT, browser and Android CI jobs.

## 6. Files affected

| File | Change |
|---|---|
| `Directory.Packages.props`, `Cubiomes_Viewer/Cubiomes_Viewer.csproj` | add `Material3.Avalonia` (pinned); remove `Avalonia.Themes.Fluent` at the end |
| `Cubiomes_Viewer/App.axaml` | theme element with the seed, no ColorPicker Fluent include |
| `Cubiomes_Viewer/Accents/Themes.axaml` | only the app's own colours remain |
| `Cubiomes_Viewer/Accents/Styles.axaml` | role brushes, type scale, shapes, cursor block, no Fluent template parts |
| `Cubiomes_Viewer/Accents/Compact.axaml` (new) | compact sizes |
| `Cubiomes_Viewer.Engine/Data/Settings/UiDensity.cs` (new) and the settings model | the density setting |
| `Cubiomes_Viewer/Service/DensityServ/` (new) | applies the density |
| `Cubiomes_Viewer/ViewModels/SettingsViewModel.cs`, `Views/SettingsView.axaml` | segmented theme and density, switches, setting rows |
| `Cubiomes_Viewer/ViewModels/MapControlsViewModel.cs` (new), `Views/MapControlsView.axaml` (new) | floating map controls |
| `Cubiomes_Viewer/ViewModels/WorldBarViewModel.cs`, `Views/WorldBarView.axaml` | map controls move out; fields, chip, Recent menu |
| `Cubiomes_Viewer/Views/MapHostView.axaml` | hosts the map controls |
| `Cubiomes_Viewer/Views/DesktopShellView.axaml`, `MobileShellView.axaml` | navigation rail and bar with labels, sheets |
| `Cubiomes_Viewer/Views/LayersPanelView.axaml`, `SearchPanelView.axaml`, `AnalysisPanelView.axaml`, `ExportView.axaml` | emphasis classes, chips, cards, tabs |
| `Cubiomes_Viewer/Views/SelectionCalloutView.axaml`, `LegendView.axaml`, `NearestSearchView.axaml`, `StatusBarView.axaml`, `UpdateNoticeView.axaml` | M3 surfaces and actions |
| `Cubiomes_Viewer.Browser/wwwroot/index.html`, `app.css`; `Cubiomes_Viewer.Android/Resources/values*/colors.xml` | splash colours |
| `Cubiomes_Viewer.Tests` | new `HandCursorTests` and theme smoke test; palette keys in `StatusBarViewTests`; map controls in the world bar and map host tests |
| `THIRD-PARTY-NOTICES.md` | Material3.Avalonia (Apache-2.0, with its m3fx and Material Symbols notices) |

Unchanged: the engine's work, the map renderer and its layers, marker glyphs, icons, view-model logic outside the files above.

## 7. Risks

| Risk | Answer |
|---|---|
| The library stays quiet and a later Avalonia breaks it | Pin the version; keep colours on role keys and views on native controls; fork (Apache-2.0) or move to CCSWE.Avalonia.Material if needed |
| Self-drawn title bars load the broken caption-button theme | Phase 0 checks; override the theme in the app |
| Browser or Android build differs from desktop | Phase 0 builds and runs both before visual work |
| ColorPicker has no M3 theme | Phase 0 checks; swatch button and `ColorView` if needed |
| Roomy sizes make the panels long | Compact setting; the type scale avoids the clipped values seen in the prototype |
| The font differs between platforms | Expected with the library's stack; bundle Roboto if that bothers |
| Hand cursor lost somewhere | `HandCursorTests` covers every view |

## 8. Prototype notes

The prototypes changed a throwaway copy, not this branch. Each needed, in order:

1. The package and theme in `App.axaml`.
2. Role brushes in `Styles.axaml`.
3. `NavigationRail` and `NavigationBar` in the shells.
4. `IconButton` and `IconToggleButton` in the world bar.
5. An emphasis class on every button.
6. A few dense-size styles.

The app built with no other change, and the headless and AOT checks passed.

## 9. Outcome

All six phases are done on this branch, one commit each, with `dotnet test` green after every one (522 UI tests at the end, up from 499).

| Phase | What it brought |
|---|---|
| 0 | `HandCursorTests` and the theme resource test, written against the Fluent UI first |
| 1 | The theme, role brushes, type scale, shapes, emphasis classes and the extended cursor block |
| 2 | The Density setting (Roomy, Compact), stored with the other settings |
| 3 | Map controls floating on the map, floating labels in the world bar, the Large biomes chip, the navigation rail and bar |
| 4 | Segmented Theme and Density, switch rows with their info buttons, expandable rows, floating labels and filter chips in the panels, coloured notification cards |
| 5 | Splash colours, the README screenshot, the library's notice, Fluent removed, readable disabled buttons |

Decided along the way:

- The theme choice "Follow system" is called "System", to fit its segment.
- A disabled control shows the arrow cursor, as the library sets it; every enabled one shows the hand.
- Settings rows are an app control, `SettingSwitch`: the library's switch row has no place for the info button.
- On a phone the map controls lie in a row along the top of the map, with the legend below them, so that the bottom sheet never covers them.
- On Windows the world bar is the title bar: the app's name stands right next to its icon and gives up its room before the fields wrap, and the caption buttons take the height of the bar's first row, at every density and interface size, as in Cursor Installer Creator.

Library and framework quirks the app works around, each where it applies:

- Disabled buttons: the library fades the whole container, label included, to 12 %, which leaves the label at about 5 %. The app fades only the container, so the label stays at the M3 38 %.
- The notification area's own template for text also draws the labels of buttons inside a notice, in its colour and with its margins; the update notice brings its own template for text.
- Avalonia 12 clips content controls by default, which cut the floating labels; plain content hosts and info hints do not clip.
- Self-drawn title bars: the library's theme for window decorations does not load under Avalonia 12.2.2, because its close button's theme styles a child. On Windows the main window draws its own title bar, so the app brings its own theme for the caption buttons, with M3 state layers, a red close button and the hand cursor.

Checks run at the end:

- Contrast: every text colour on the surfaces it sits on meets WCAG AA in light and dark; the lowest is success green on the light panel at 4.66:1, and field outlines reach at least 3.85:1.
- Native AOT (release profile, linux-x64): no warning beyond the existing `Svg.Model` one; the binary is 45.6 MB (45.35 MB before) and starts and draws the map.
- Browser (release, WebAssembly AOT and trimming): no warning beyond the same one; it loads in Chromium without console errors, draws the map, and its Settings switch theme and options when clicked.
- Android (release, with the NDK-built native library and profiled AOT): no warning; the APK holds the native library for arm64 and x64 and the new splash colours.

Left open:

- The Android app on a phone or emulator: this machine has neither.
- On a phone the world bar takes three rows at the roomy sizes, 208 px of an 860 px screen where Fluent took four rows in 155 px; Compact brings it back to about that height.
