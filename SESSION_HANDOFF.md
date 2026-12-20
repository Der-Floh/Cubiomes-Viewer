# Session handoff: Material Design 3 redesign plan

## Current objectives
What the user asked for:
- A plan to move Cubiomes Viewer's UI and theming to Material Design 3, both the look and the interaction.
- A comparison of Material.Avalonia and Material3.Avalonia, with a recommendation.
- An analysis of the repo (theming, styles, views, controls) to base the plan on.
- A preview UI the user can look at, to approve the plan or ask for changes.
- Questions to the user wherever something is unclear.
- Hard constraint: interactive elements (buttons, checkboxes, dropdowns, …) must keep the hand cursor.

## Progress
- Only a first look at the repo is done. No research, plan or preview exists yet.
- Branch `claude/sweet-bardeen-pwk6xh`, HEAD `2403c96` ("deps: Bump Avalonia and 8 others"). The working tree was clean before this file was added.
- Repo layout:
  - Solution file `Cubiomes_Viewer.slnx`; package versions are set centrally in `Directory.Packages.props`.
  - `Cubiomes_Viewer` is the shared Avalonia UI: `Views/` (39 files), `ViewModels/` (59), `Controls/` (11) and `Controls/Map/` (21), `Accents/` (4, probably the current theme or accent resources) and `Assets/Icons/`.
  - Heads: `.Desktop`, `.Android`, `.Browser`, `.Browser.Worker` and `.Cli`, plus `.Engine` and the `*.Tests` projects.
- Commit history shows that Desktop and the CLI ship as Native AOT and that the Browser build is AOT-compiled and trimmed. Whichever Material library we pick has to be trim- and AOT-safe, and has to work on Browser and Android.

## Changed files
- `SESSION_HANDOFF.md` (this file; new and untracked). No other files were changed.

## Pending tasks
1. **Repo analysis:**
   - Find the current theme (Fluent, Simple or custom) and the Avalonia version.
   - Read `App.axaml`, `Cubiomes_Viewer/Accents/*` and the global styles.
   - Find every hand-cursor setter or style.
   - List the custom controls and templates.
   - Check the colours used in the map control and how dark/light mode is handled.
   - Find tests that depend on styles or templates.
2. **Library research (Material.Avalonia vs Material3.Avalonia):** for each, check:
   - how much of M3 it covers (tokens, dynamic colour, typography, shapes, components)
   - whether it supports the Avalonia version in `Directory.Packages.props`
   - how actively it is maintained and released
   - its licence
   - Native AOT, trimming, Browser and Android support
   - the icon packs it comes with
3. **Plan:** write it with phases, the impact on each file, risks and the effect on tests.
4. **Preview:** build an HTML mock of the main window and the key dialogs in M3, light and dark, with hand cursors on everything interactive. Publish it and give the user the link.
5. **Questions for the user:** library choice, seed/brand colour, light/dark/system, density, icon set, and whether to keep the existing accents.
6. **Git and code style:** do not commit or push; leave that to the user. User preferences: no AI co-author trailer in commits, and no code comments unless they are truly necessary.

## Failures and open problems
- No technical problems. The session stopped early because the plan's weekly usage limit reached 95%.

## Exact resume instructions
Run from the repo root:
```bash
git checkout claude/sweet-bardeen-pwk6xh
cat Directory.Packages.props
find . -name "App.axaml*" -not -path "./.git/*"
ls Cubiomes_Viewer Cubiomes_Viewer/Accents
grep -rn "Cursor" --include=*.axaml --include=*.cs Cubiomes_Viewer | head -60
grep -rln "FluentTheme\|SimpleTheme\|ThemeVariant\|RequestedThemeVariant" --include=*.axaml --include=*.cs .
```
Then:
1. Research both libraries on their NuGet pages and GitHub repos.
2. Write the plan.
3. Call the artifacts `guide` tool with intent "design" before building the preview page, then publish it.
4. Ask the user the open questions.
