---
name: "lhan-sprout-bigsur-ui"
description: "Use when designing or building UI for Relic Run (LHAN) in Unity uGUI with the Sprout Lands pixel-art aesthetic, Mac-native Big Sur rules for editor windows, and the layered UI patterns (novice working window, menu bar power surface, panels) adapted to a game canvas. Also for custom-drawn UI in Unity uGUI, HUDs, overlays, and 3D/2D viewports that need pan, pinch and zoom."
---

# macOS Big Sur style UI — Relic Run mod

Build interfaces that look like a native Mac app from macOS 11 Big Sur onward. Follow the rules below literally. Big Sur is restrained: grey and white surfaces, one accent color, colour only where it means something. Do not add gradients, glows, neon accents, decorative illustrations or custom brand palettes unless the user asks for them.

**When the user reports a problem with UI built with this skill** (a bug, a complaint, a screenshot of something wrong, "bad app", "not what I asked"), fix their problem first, then use the `ui-skill-reviser` skill to fold the lesson back into this file, so the same mistake doesn't happen next time.

## Sources the rules come from
- WWDC20 session 10104 "Adopt the new look of macOS" (developer.apple.com/wwdc20/10104): unified toolbar with inline title, full-height sidebars with colourful icons, inset selection style for lists.
- Apple Human Interface Guidelines, Typography and Color pages (developer.apple.com/design/human-interface-guidelines).
- Measured system colour values (macOS light/dark output, e.g. gist andrejilderda/8677c565…).
- Community skills and kits, cross-checked against the Apple sources:
  - `macos-design` skill (github.com/ceorkm/macos-design-skill, also shipped in davepoon/buildwithclaude): layered shadows, radius and height tables, hierarchy through background colour, window chrome states, empty states.
  - `apple-hig-skills` (github.com/raintree-technology/apple-hig-skills): HIG Materials guidance (thin / regular / thick) and macOS best practices (menu bar, keyboard shortcuts, resizable windows).
  - Puppertino (github.com/codedgar/Puppertino): CSS framework for the macOS look, used to confirm the macOS-specific colour values.
- Novice/expert layering (section 10): Apple HIG "The menu bar", "Toolbars", "Panels" and "Menus" pages; NN/g "Progressive disclosure", "Flexibility and efficiency of use" (heuristic 7) and "UI accelerators"; Unity Manual "Editor Windows" / `EditorWindow` (Window-menu entries, dockable tabs, single instance via `GetWindow`).

When something here conflicts with the current HIG, the HIG wins. Where the community skills disagree with Big Sur itself (all-caps or small-caps sidebar headers, an animation on every state change), this file follows Big Sur.

## 0. Pick the medium first
- If the user asks for an **app** (a "Python app", "desktop app", "Mac app") or says "not web", build a **native window** (e.g. PySide6/Qt, SwiftUI), not an HTML page or a web view. Don't substitute a browser page or pywebview wrapper for a requested app.
- If it's unclear whether they want a web page or a native app, ask once before building.
- For native builds, also follow section 13. For any app with more than a handful of commands, follow sections 10–12. For UI drawn inside a game engine or canvas, or any 3D/2D viewport, also follow section 14.

**Editor windows (§7)** keep sections 0, 9, 10–12 as written (windows, sidebar, traffic lights, layering, logging). The **game UI** does not use windows — it is a single full-screen canvas with working (compact) HUD and greeting (centred column) screens per section 5.

## 1. Window structure (the three signature elements)

1. **Full-height sidebar.** The sidebar runs the whole height of the window, including the title-bar area. The traffic-light buttons (close #FF5F57, minimise #FEBC2E, zoom #28C840; 12 px circles, 8 px apart, about 20 px from the top-left corner) sit inside the sidebar, not above it. On hover they show ×, − and + glyphs. When the window is inactive all three turn grey (#CDCDCD).
2. **Unified toolbar.** No separate title bar. The window title sits inline, left-aligned at the start of the content area (bold, 15 px), with an optional subtitle under it (12 px, secondary colour). Toolbar controls sit on the right of the same row and are borderless glyph buttons until hovered. Toolbar height is about 52 px (unified) or 38 px (unified compact).
3. **Inset lists.** List and table rows sit inside the content area with padding on both sides. The selected row is a rounded rectangle (radius about 6 px) filled with the accent colour and white text, not a full-width bar.

Typical layout, left to right: sidebar (220–260 px) | content (flexible) | optional inspector (260–300 px, separated by a 1 px divider).

```
┌───────────────┬──────────────────────────────────┬─────────────┐
│ ● ● ●         │ Title            [Search] [+] [⚙]│             │ ← ~52 px, window drag zone
│               ├──────────────────────────────────┤  Inspector  │
│  Sidebar      │                                  │  (optional) │
│  (navigation) │  Content (the user's data)       │             │
│               │                                  │             │
└───────────────┴──────────────────────────────────┴─────────────┘
```

- The top ~52 px is where people drag the window from. Keep it sparse: title, search, and two or three glyph buttons at most.
- Drop the sidebar if the app has fewer than three destinations. A single-purpose utility shows its content full width.
- Open details in a panel that slides in from the right (or in the inspector) instead of navigating to a new page, so the list stays visible.

**Native windows: working window behaviour beats the look.** In a real app window, dragging by the title bar, resizing from every edge and corner, double-click to zoom, and full screen must all work. Only run the sidebar up under the title bar (traffic lights inside the sidebar) when the toolkit does this natively *and* you have checked that dragging and resizing still work. Otherwise keep the standard system title bar and put the inline title and toolbar row just below it. Never draw fake traffic lights in a native window: the OS draws real ones. Fake traffic lights belong only in web mockups.

The window itself has a corner radius of about 10 px and a soft shadow with a 0.5–1 px dark outline. Elements inside it use smaller radii that nest inside the window's corner.

## 2. Sidebar
- Background: translucent material ("vibrancy"). In CSS: `background: rgba(246,246,246,0.72); -webkit-backdrop-filter: saturate(180%) blur(20px); backdrop-filter: saturate(180%) blur(20px);`, placed over something with colour behind it. The `saturate(180%)` stops colours behind the blur from turning grey, so always include it, and always include the `-webkit-` prefix because Safari needs it. Dark mode: `rgba(30,30,30,0.72)`. Over a plain background, or in a browser without `backdrop-filter` (wrap the blur in `@supports`), use a solid light grey around #ECECF0.
- Rows: about 28 px tall, 13 px text, a 16–20 px icon on the left, optional count right-aligned in secondary colour.
- Icons: colourful glyphs in the accent or a system colour (Mail, Music, Finder). Reminders-style coloured circles or rounded squares are also correct.
- Selected row: rounded highlight (radius 5–6 px) with an inset of about 10 px from the sidebar edges. Use a grey fill (rgba(0,0,0,0.1)) when the window is inactive, or the accent colour when it has focus.
- Section headers: 11 px, semibold, secondary label colour, sentence case. Big Sur does not use all caps.

## 3. Typography
- Font stack: `font-family: system-ui, -apple-system, BlinkMacSystemFont, "SF Pro Text", "Inter", sans-serif;`. SF Pro is the macOS system font. Inter is only a fallback for platforms where SF Pro isn't available.
- Scale (macOS text styles, px = pt at 1×):
  - Large title 26 · Title 1 22 · Title 2 17 · Title 3 15
  - Headline 13 semibold · **Body 13 regular** · Callout 12 · Subheadline 11
  - Footnote 10 · Caption 10
- **Game override (§6.1):** Game font = Sprout pixel TTF at integer multiples only: 28 (body), 42 (numbers, headers), 56 (titles), 112 (Hub title). Never 13 px. Fallback TMP font LiberationSans SDF for glyphs the pixel font lacks (`·`, `…`).
- Body text on macOS is 13, not 16 or 17. Using iOS or web sizes is the most common mistake in Big Sur mockups.
- Weights: regular (400), medium (500), semibold (600), bold (700, titles only).
- Use `font-variant-numeric: tabular-nums` wherever numbers sit in columns.

## 4. Colour

Use Apple's named system colours, and pick one accent (system blue unless the app has its own accent colour).

Use the **macOS** values below. A few iOS values differ: iOS green is #34C759, but macOS green is #28CD41.

| Name | Light | Dark |
|---|---|---|
| systemBlue (default accent) | #007AFF | #0A84FF |
| systemGreen | #28CD41 | #32D74B |
| systemOrange | #FF9500 | #FF9F0A |
| systemRed | #FF3B30 | #FF453A |
| systemYellow | #FFCC00 | #FFD60A |
| systemPurple | #AF52DE | #BF5AF2 |
| systemPink | #FF2D55 | #FF375F |
| systemTeal | #5AC8FA | #64D2FF |
| systemIndigo | #5856D6 | #5E5CE6 |
| systemGray | #8E8E93 | #98989D |

Neutrals (light mode):
- Label (primary text): #1D1D1F or rgba(0,0,0,0.85)
- Secondary label: rgba(0,0,0,0.5), or #6E6E73 where an opaque colour is needed
- Tertiary label: rgba(0,0,0,0.26), placeholders only
- Window background: #ECECEC. Content background: #FFFFFF. Grouped background: #F5F5F7.
- Separator: rgba(0,0,0,0.1)

Neutrals (dark mode):
- Window background #1E1E1E, content #282828, raised levels #2C2C2E and #3A3A3C, label rgba(255,255,255,0.85), secondary label #98989D, separator rgba(255,255,0.1)
- Design dark mode on its own terms; never just invert the light palette. Dark surfaces need more separation between levels than light ones, and never use pure #000000 for a background.
- Shadows need roughly twice the opacity in dark mode to stay visible.

Rules:
- Colour means something. Use the accent for selection and primary actions, green/orange/red for status, and coloured glyphs in the sidebar. Everything else stays neutral. Never fill a large area with the accent.
- Show hierarchy with background colour, not borders: window → sidebar/panel → card → input, each one step lighter or darker. Where an edge is needed, use a 0.5 px low-opacity outline, never a thick or dark border.
- System colours are bright and fail contrast as text on white. For status text, use darker variants (green #248A3D, orange #C93400, red #D70015), or put the bright colour in a dot or badge next to neutral text.
- No gradients except the subtle top-to-bottom shading on push buttons.

**Game override (§6.1):** Surfaces = Sprout cream/brown art. Text on Sprout panels #4B2E22. One accent: ember orange #FF9500 (selection outline, primary button tint, progress fills). Status: HP red #FF453A, armor grey #98989D, energy blue #0A84FF, gold #FFD60A; status **text** uses #D70015 / #248A3D / #C93400.

## 5. Controls
**Two styles, and you decide which each screen needs.** Judge every screen, dialog, panel and state by what the user is doing there, not by its name; don't wait to be told. One size set for everything makes a welcome look tiny or a workspace look like a children's app.
- **Serious (working) style** when the user reads, compares, monitors or changes many things, stays for a while or returns often: editors, dashboards, control and trainer panels, Settings, lists, logs, inspectors. 13 px text, 22 px controls, the compact spacing below.
- **Greeting style** when there is one decision or very few, the user is arriving, waiting or passing through, and nothing competes for space: welcome, sign-in, lobby or "join class", onboarding steps, a first-run or empty state, a finished or success screen. Large title 26 px, one large primary action (about 28–36 px tall), larger icon or artwork, generous space, a narrow centred column.
- **Mixed screens** are styled by region (a compact app can have a roomy empty state inside one pane). A greeting screen that grows features (device lists, many options) becomes a working screen. When unsure, use the working style.

**Game override (§6.1):** HUD = working (compact). Hub, Boon choice, Run End = greeting (one big action, centred column, 112/56 px titles).

The compact sizes in this file are for working screens. Scaling with window size (section 14) applies to both but doesn't turn one density into the other.

**Keep it compact, like the Mac's own Settings window.** macOS controls are small: regular 22 px, small 19 px, mini 16 px tall (AppKit control sizes; check against the real app when you can). Web and touch sizes (36–50 px buttons) are the most common reason a Mac UI looks too big.
- **Push button (primary):** accent fill, white 13 px medium text, height 22 px (regular size; 28 px only for the one large action), radius 6 px, 1 px subtle shadow.
- **Push button (secondary):** white fill, 0.5 px rgba(0,0,0,0.15) outline plus a 1 px shadow, label in label colour.
- **Toolbar button:** glyph only, no border, 28 × 28 px hit area, grey hover fill rgba(0,0,0,0.06), radius 6 px.
- **Text field:** height 22 px, padding 1–3 × 7 px, radius 6 px.
- **Toggle switch:** pill-shaped (radius 14 px), accent colour when on.
- **Search field:** rounded (radius 6–7 px), rgba(0,0,0,0.05) fill, magnifying glass on the left, placeholder "Search".
- **Segmented control:** grey track rgba(0,0,0,0.06), selected segment white with a small shadow, radius 6 px.
- **Focus ring:** 3–4 px accent at about 50% opacity, following the control's shape.
- Icons: SF Symbols style, i.e. line glyphs with stroke weight matching the adjacent text weight. In web builds, use a matching line set (Lucide, Phosphor regular). Never use emoji.

## 6. Content area patterns
**Reference sizes, measured from a screenshot of the user's System Settings** (Privacy & Security; points, to within about 2, taking the screen as 1728 pt wide): sidebar row 28–29, sidebar icon 18, search field 25, list row 39 (one line) or 49 (two lines), row icon 20, body text 13 with 11 px second lines. Match these; that window is a newer macOS, so copy its sizes, not its shapes.
- **Grouped / inset-grouped lists** (System Preferences, Settings, Notes): white rounded containers (radius 10 px) on #F5F5F7, single-line rows about 38 px, two-line rows about 48 px, row icons about 20 px, 1 px separators that start at the text, not at the edge, and a disclosure chevron at the right.
- **Section titles above groups:** 11–13 px semibold, secondary label colour, inset 4–8 px.
- **Inspector:** label–value rows, label in secondary colour on the left and value on the right, separated by hairlines.
- **Spacing:** elegance is mostly consistency. Define the few values below once (tokens or constants) and use nothing else, on a 4 px grid. When unsure, compare with System Settings and take the tighter value.

**Game override (§6.1):** Canvas spacing tokens = multiples of one Sprout pixel (4 canvas units): 8 · 16 · 24 · 32 · 48. Screen edge inset 24.

| Spacing | Value |
|---|---|
| Content inset from the sidebar and window edges | 20 px, the same left and right |
| Gap between groups or cards | 12 px (20 px where a new titled section starts) |
| Section title to its group | 6 px |
| Padding inside rows and cards | 10 px horizontal, 8–12 px vertical |
| Gap between buttons and other controls | 8 px |
| Icon to label | 8–10 px in list rows, 6 px in buttons |
| Extra gap between sidebar groups | 12 px |

- **Proximity shows grouping:** the space inside a group is always smaller than the space between groups. A title sits closer to its own group than to the one above.
- **Shared edges:** titles, cards, tables and toolbars line up on the same left and right edges, and columns that sit side by side start and end together. No panel runs flush to the window edge while its neighbours are inset.
- **Don't stretch to fill:** controls, pills and rows keep their natural height, centred in their bar. Spare space goes to one flexible area (a list, chart or log) or stays at the bottom, not into bigger gaps or taller controls.
- **Forms:** labels in one column, controls starting on one line, related controls on the same row.

| Element | Corner radius |
|---|---|
| Window | 10 px |
| Sheet / panel / popover | 12 px |
| Grouped list container | 10 px |
| Card | 8 px |
| Button, text field | 6 px |
| Tag / badge, tooltip | 4 px |

- **Empty states:** centre one simple line glyph, one sentence saying what goes here, and one button to add the first item. Hide filters and toolbars that do nothing until content exists.

## 7. Materials and depth
- Use translucency for the sidebar, toolbars, menus, popovers, sheets, alerts and toasts. Content panes and body text stay opaque. Modals dim what is behind them with a semi-transparent dark overlay, not a blur.
- HIG material thickness: a **thin** material draws attention to interactive or selected elements, **regular** separates sections such as a sidebar or grouped table, and **thick** gives a darker element that stays distinct on top of regular. Thicker (more opaque) materials give better text contrast.
- Text placed on a material should use the label colours (primary / secondary label), not custom greys, so it stays legible as the blur changes.
- Shadows are layered, and the 0.5 px ring in each one is what gives macOS its edges without a visible border:
  - Cards and buttons: `0 0 0 0.5px rgba(0,0,0,0.05), 0 1px 2px rgba(0,0,0,0.06)`
  - Menus and popovers: `0 0 0 0.5px rgba(0,0,0,0.06), 0 4px 16px rgba(0,0,0,0.1)`
  - Sheets and modals: `0 0 0 0.5px rgba(0,0,0,0.1), 0 2px 8px rgba(0,0,0,0.08), 0 8px 30px rgba(0,0,0,0.14), 0 24px 60px rgba(0,0,0,0.08)`
  - The app window: `0 0 0 0.5px rgba(0,0,0,0.1), 0 12px 40px rgba(0,0,0,0.15), 0 40px 80px rgba(0,0,0,0.1)`
- Big Sur alerts are compact and centred: app icon on top, bold title, small text, and full-width stacked buttons.

**Game override (§6.1):** Replaced: Sprout 9-slice frames give edges; no blur, no shadows except a 4-unit hard drop shadow (#000000 35 %) under text on the 3D view.

## 8. Motion
- Use short, functional transitions: 150–250 ms, ease-out, for opening, expanding and selecting. Avoid ambient animation and bouncy springs. Respect `prefers-reduced-motion`.
- After an action finishes, confirm it with a small toast that slides away on its own.

**Game override (§6.1):** Kept. Panels slide/fade 200 ms; boon cards pop 1.0 → 1.06 scale on hover in 150 ms.

## 9. Mac behaviour (show it in the design)
- **The platform people actually use wins.** If the app mainly runs on Linux or Windows, keep the Big Sur look but follow that platform's behaviour (menu bar inside the window, Ctrl shortcuts), and keep the Mac working.
- Frequent actions have a keyboard shortcut. Show the shortcut in its menu item or tooltip (⌘N, ⌘F, ⌫), and give visible feedback when it is used.
- Search is always reachable (⌘F, or a command palette on ⌘K).
- Content can be dragged into and out of the app where that makes sense.
- Windows can be resized, and the layout reflows. At narrow widths the sidebar collapses first.
- Commands live in the menu bar as well as the toolbar. The toolbar holds only the most-used actions. Section 10 sets out how to split commands between the window, the menu bar and panels.
- **Every key does what its label says, and every key is listed.** Where single-letter keys are used (viewports, games, live tools), a visible hint line or a **?** / *Help ▸ Keyboard Shortcuts* overlay lists every key and what it does. Users shouldn't have to ask "what do B, V, F, Tab do". If a key is described as "swap", it swaps; it doesn't toggle something on and off.
- **Names say what differs.** Sibling features are named by the thing that tells them apart ("Phone pointer" / "Webcam pointer", not "Hand pointer" / "Webcam pointer"). User-visible names never carry history ("renamed from …", "was Test47").

## 10. Layered UI: easy for novices, deep for experts
Build every app in three layers, like a Mac app with Unity-style tool windows. Beginners can do the main job from the window alone; experienced users get every command, shortcut and extra tool without the main window getting crowded. This is progressive disclosure: show the few things most people need, keep the rest one step away.

**Layer 1: the main window holds the most-used actions.**
- The main task works from the window alone, with no menu, shortcut or panel needed. A novice who never opens a menu can still finish it.
- Only the 3–7 actions people use every session go in the toolbar or window, as labelled buttons or glyphs with tooltips. Pick them by how often they're used, not by how important they sound. If you can't tell, ask the user which actions they use daily.
- Don't bury a daily action in a menu or panel: users then pay for it on every visit. Don't put rare ones in the window either.
- Empty states and the first screen point to the one thing to do next (for example "Connect a device").

**Layer 2: the menu bar holds everything.**
- **Every** command is in the menu bar, including the ones already in the window. Use the standard order: App, File, Edit, Format, View, your own menus named after the app's core objects or workflows (for example Device, Session), Window, Help. What goes where:
  - **App:** About first, in its own group; Settings… ⌘,; Hide, Hide Others, Show All; Quit <App>.
  - **File:** creating, opening, saving, exporting, and Close ⌘W. Rename or drop it if the app has no files or documents.
  - **Format:** only if the app edits styled text.
  - **View:** show/hide parts of the window, and Enter Full Screen.
  - **Window:** always present, even with one window, with Minimize ⌘M and Zoom so keyboard users can reach them; then tool panels and open windows. Closing is in File, not here.
- **Menu wording:** title-style capitals in menu titles and items ("Reveal Logs in Finder"), one-word menu titles where possible, no "a" or "the". Add "…" (one character) when the command needs more input before it acts.
- **Show/hide items change their label** with the state ("Show Sidebar" / "Hide Sidebar"). Use a checkmark for an attribute that is on.
- **Submenus:** sparingly, one level deep, about five items at most; more than that deserves its own menu.
- **Shortcuts:** never reuse a standard one for something else (⌘P Print, ⌘G Find Next, ⌘E Use Selection for Find, ⇧⌘A Deselect All, ⌘T Fonts, ⌘? Help, ⌃⌘F Full Screen; see Apple's "Keyboards" page). Give custom shortcuts only to frequent commands.
- **The menu bar is the power-user surface**, as in Unity or Photoshop: put as much of what the app can do there as makes sense, including modes, presets, toggles and settings that also have controls in the window, not just the headline actions.
- **Every function is documented:** each command carries a one-line explanation in code, and Help has a searchable guide (F1; enough on its own, no separate manual needed) built from those same definitions (menu path, shortcut, what it does), including controls that exist only in the window. A command without an explanation should fail at startup, so the guide can't fall behind.
- **Help menu search, like Mac Help:** a search box at the top of the Help menu lists matching commands. Pointing at a result shows where it is in the menus; clicking runs it, with risky ones still asking first. macOS provides this for a menu named "Help"; elsewhere build it.
- **No icons on menu items** in Big Sur style. The current HIG suggests them, but that is the look of later macOS.
- Show each shortcut right-aligned in its menu item and in the toolbar button's tooltip. That's how novices learn shortcuts without being shown them up front.
- Grey out commands that don't apply right now, rather than hiding them, so the menu stays the same and people can learn where things are.
- **Window** also opens the tool panels (layer 3) and has *Reset Layout*.
- Accelerators are extra routes for experts and never the only way: a searchable command palette on ⌘K that lists every menu command, context menus on items for their common actions, and drag and drop where it fits.
- **Menus or Settings:** actions, modes, toggles and presets go in menus; values you tune (speeds, thresholds, defaults, addresses) go in **Settings**. Showing a control in both is fine. Other rarely used options can sit under an *Advanced* disclosure in the inspector. Keep it to one level: progressive disclosure that's more than two levels deep loses people.
- Toolbars: if the toolkit supports it, let people customise the toolbar. Never build your own overflow menu: the system adds one when items don't fit.

**Menu bar extra** (the icon by the clock), only if the app is useful while another app is in front:
- Clicking it opens a menu, not a popover, unless the content is too complex for a menu.
- The user chooses whether it shows (a switch in Settings, optionally offered at first run).
- It is never the only way to reach a feature: macOS can hide it.
- Its icon is a one-colour template image, so it works on light and dark menu bars.

**Layer 3: panels and tool windows, as in Unity's Window menu.**
- Small side tools that belong next to the main view (signal inspector, raw data, extra plots) are **panels**. Separate jobs (settings, usage, history, the debug console) are full windows instead: see section 11. Open each one from **Window ▸ <Panel name>**, with its own shortcut.
- A panel can dock as a tab beside the content or inspector, or float as its own window. Opening it again brings the existing one to the front instead of making a duplicate (like Unity's `GetWindow`).
- The app remembers which panels were open and where (docked, floating, size) and restores them at launch. *Window ▸ Reset Layout* puts everything back to the default.
- Floating panels follow the app: they come to the front when the app is active and hide when it isn't. Keep them compact: small controls, dense layout.
- **Add-on structure:** define panels in one registry (name, menu path, shortcut, a function that builds the panel). The Window menu and the layout code read that registry, so adding a new tool means adding one registry entry and its file, without editing the main window. This is the same pattern as Unity's `[MenuItem("Window/…")]` packages. If there are several optional tools, a **Settings ▸ Extensions** page can switch them on or off; switched-off ones disappear from the Window menu.

```
Novice ── main window: 3–7 daily actions, labelled, nothing else needed
Regular ─ menu bar: every command + shortcut; Settings (⌘,) for tunable values
Expert ── ⌘K palette, context menus, Window ▸ panels (dock/float, remembered)
```

## 11. Windows, sheets and feedback: one screen, one job
Don't put sign-in, settings, usage, history and logs on one big screen. Split them into connected windows, the way Mac apps do.

**One screen, one job.**
- The main window does only the app's main job (for example, live readings). The sidebar only switches between views of that same main data, never to unrelated jobs such as Account or Settings.
- Every other job gets its own window, opened from the menu bar *and* from a button or link where it's needed:

| Job | Where it goes |
|---|---|
| Sign-in | A **sheet** over the main window (see below) |
| Settings / configuration | **Settings window**, ⌘, (*App ▸ Settings…*) |
| Usage, history, statistics, reports | Own window, **Window ▸ <Name>** with a shortcut |
| Logs | **Window ▸ Debug Console** (section 12) |
| About, licences | *App ▸ About <App>* window |
| Short confirmations, naming, errors | Sheet or alert |

**Sign-in, Apple style.** The main window opens at launch, but it is **dimmed and doesn't respond**, and the sign-in form slides down from its title bar as a sheet (as in App Store or Music). Signing in removes the sheet. Cancel leaves the app signed out in a sensible state, and it only quits if the app can't be used signed out. Afterwards, the account is managed in Settings ▸ Account, and *App ▸ Sign Out* shows the sheet again.

**Settings window.**
- Tab icons along the top (General, Account, Devices, Advanced…).
- The window sizes itself to each tab's content: it isn't one long resizable page.
- Changes apply immediately, with no OK/Cancel.
- It's a separate window, also listed as *Window ▸ Settings…* (Ctrl+, off the Mac), and stays in sync both ways with any duplicate control. In a suite of apps, share only what means the same in all of them (such as appearance).
- **Remember preferences, not live conditions.** Appearance, defaults and layout persist; injected faults, simulated conditions and other live state start fresh, so no session inherits a hidden fault.
- **Reset options:** *Reset to Defaults* on each tab, *Reset All Settings* (asks first), and *Window ▸ Reset Layout* for panels and window size.

**Welcome page** (as in VS Code): start actions, short guides and a "show on startup" box, in the main window and never blocking it. It shows on first launch, then from *Help ▸ Welcome*; this matters for tools that are launched automatically many times a day.

**Sheets and alerts vs windows.**
- Use a sheet or alert, which blocks its window, only for short things: confirm, name something, report an error, sign in.
- Anything people might keep open while they work is a normal window that blocks nothing.

**Confirm only what's irreversible or disruptive.**
- Delete, reset, erase, sign out, overwrite the device or its firmware, discard unsaved data: these show an alert that says exactly what will happen ("Erase all 1,204 recorded sessions? This can't be undone."). The **safe button is the default**, and the destructive one is labelled with the verb ("Erase"), not "OK".
- The same alert appears whether the action starts from the menu bar, Settings, Help search or the toolbar.
- Deliberate test actions that must happen on cue (fault injection in a trainer or simulator) stay instant; resetting a run or clearing a log still asks.
- Ordinary reversible changes never ask.

**Windows are connected through one shared state.**
- Every window reads from **one shared app state** (connection, settings, data). A change made anywhere shows up everywhere immediately: change a setting and the main window updates; connect a device and the Usage window shows it.
- **No feedback loops.** Windows only *display* the shared value and *ask to change* it. The state notifies the windows only when a value actually changes. A window updating its own control from the state must not send that change back as if the user made it. Otherwise A updates B updates A… and the app freezes or flickers.
- **The user's click wins over stale replies.** When a control mirrors state held by a server or another process (Pause, Follow, Record), a click is stored as a pending change and sent with the next request. Number the requests, and only take the server's value again from replies to requests sent *after* the click. Otherwise a reply already on its way undoes the click and the button "doesn't work".
- Each window opens **once**: opening it again brings it to the front. Each remembers its size and position.
- Closing the **main window quits** a single-window tool, and its other windows close with it. Closing Settings, Usage or a sheet never quits the app. (Document-style apps with several documents follow the usual Mac rule: they quit only with ⌘Q.)

**Nothing grows without limit.**
- Logs, history, chart data, the undo stack and recent items all have a **cap**, as commercial apps do. For example:
  - the last 10,000 log rows;
  - 5 minutes of chart data;
  - 100 undo steps.
- Old entries roll off, or are archived to a file if they're worth keeping. Show the caps in Settings ▸ Advanced and let people change them.

**Every action gives feedback.**
- **Instant actions:** the control changes state, plus a small toast for anything not visible on screen ("Exported 320 rows to Desktop").
- **Anything that takes longer than about 1 s:** a spinner or progress bar. The trigger is disabled meanwhile, so it can't be started twice.
- **Loading never freezes the UI.** Loading files, models, scans or servers runs off the UI thread; the window keeps drawing and responding. Use the Mac activity indicator (eight rounded bars, the bright one going round clockwise) or a determinate bar when the total is known.
- **Loading must be distinguishable from stuck.** Show what is loading, the seconds elapsed, the latest output line from the worker, and progress (`21 / 220`) when it's countable. After a set time with no output (for example 60 s), the title turns orange: "Loading, no output for 75 s". If the worker process dies, it turns red with the exit code and last line. If it can't even start (missing environment or script), say so and show the setup command.
- **Failures:** say inline or in an alert what went wrong and what to do next. Never fail silently.
- **Obscure or advanced features:** a one-line explanation under the control and a tooltip, plus a message after use saying what happened. Nothing should change invisibly.

## 12. Logging and the debug console
Every app logs properly, so problems can be debugged from what the app recorded instead of guessed at.

**Logging.**
- Use a real logging setup (Python `logging`, `os.Logger`, `console.*` with levels in web builds), not scattered `print()` calls. Give each part of the app its own logger name (`app.usb`, `app.ble`, `app.ui`, `app.settings`).
- Send the same lines to three places:
  - the terminal the app was started from;
  - the Debug Console window;
  - a **rotating** log file (macOS: `~/Library/Logs/<App>/app.log`, 5 files × 1 MB).
- Log:
  - every user action (button, menu item, shortcut);
  - every state change (`sample_rate 50 → 100`);
  - connects and disconnects;
  - data rates once a second (never one line per sample);
  - every error with its full traceback.
- Format: `HH:MM:SS.mmm LEVEL logger: message`.
- Default level Info. Debug can be switched on in Settings ▸ Advanced or in the console itself.
- *Help ▸ Reveal Logs in Finder* opens the log folder.
- Don't log secrets (passwords, tokens) or more personal data than needed.

**Debug Console window.**
- Always available at **Window ▸ Debug Console** (⌥⌘L). It opens once and remembers its position.
- It shows log lines live: time, level, logger, message. Errors are red, warnings orange.
- Controls: level filter, search, Pause, Clear, Copy, Export…
- It keeps the last 10,000 lines (section 11 cap).

**Crashes.**
- An unexpected exception anywhere, including background threads, is logged with its traceback. It then shows an alert: "Something went wrong in Bluetooth: <message>", with buttons **Show Debug Console** and **OK**.
- The app keeps running if it safely can. It never just disappears or freezes without saying why.

## 13. Native desktop builds (PySide6 / Qt)
Lessons from real builds; follow them.

**Title bar**
- Don't use `Qt.ExpandedClientAreaHint` / `NoTitleBarBackgroundHint` (Qt 6.9+) to fake a full-height sidebar. In practice it **broke window dragging and resizing**, and the window title was drawn over the content. Use the normal title bar (`setWindowTitle`) and start the sidebar and toolbar just below it.
- `QWidget.grab()` screenshots **don't show the title bar or window behaviour**. A clean grab doesn't prove the window works: test the real window, or ask the user to drag and resize it.

**Sizing and responsiveness**
- Set `setMinimumSize` so that at the minimum size **no text is clipped** ("Cadenc", "C RP" are bugs). Give cards and labels minimum widths, and test by rendering at the minimum size and one step above it.
- As the window narrows, collapse in this order: hide the **inspector** first, then **reflow card rows** (4 across → 2×2), then hide the sidebar. Do it in `resizeEvent`.
- Charts and canvases get a modest `setMinimumHeight` (about 160 px) so they don't force a tall minimum window.

**Look**
- Qt on macOS already uses the system font at 13 px; keep stylesheet sizes in px from section 3.
- Qt stylesheets can't do 0.5 px hairlines or layered shadows: use 1 px separators at low contrast and `QGraphicsDropShadowEffect` (small blur, 1 px offset) for cards.
- Draw icons as Lucide-style SVG strings rendered through `QSvgRenderer` at 2× for Retina, tinted per state (white on a selected row). No emoji.
- Follow light/dark from `QGuiApplication.styleHints().colorScheme()` and use the section 4 dark values.
- Put commands in the real menu bar (`QAction` with `QKeySequence("Ctrl+…")`, which shows as ⌘ on macOS) as well as in the toolbar.

**Menus and panels (section 10 in Qt)**
- Build every command once as a `QAction` (text, shortcut, status tip, enabled state) and use the same action in the menu, toolbar, context menu and ⌘K palette, so they always agree.
- Give Settings `QAction.MenuRole.PreferencesRole` and About `AboutRole`: on macOS, Qt moves them into the app menu and Settings gets ⌘,. Name the last menu exactly "Help", and macOS adds its search field.
- Qt moves actions into the app menu by guessing from their text (text matching "about…", "config", "options", "setup", "settings", "preferences", "quit" or "exit"). Set `QAction.MenuRole.NoRole` on every other action, or a command such as "Setup Device…" disappears from its menu.
- Don't assume macOS adds the standard Window items to a Qt menu: open the real menu and look. If they're missing, add Minimize ⌘M (`showMinimized`) and Zoom (toggle `showMaximized` / `showNormal`) yourself.
- A menu bar extra is a `QSystemTrayIcon` with `setContextMenu`, using the same `QAction`s; call `icon.setIsMask(True)` for the template image.
- Panels are `QDockWidget`s with a unique `objectName` (needed to restore them). Allow docking left, right and bottom, and floating. Use `tabifyDockWidget` to stack them, and put `dock.toggleViewAction()` into the Window menu, which gives a checkmark and show/hide for free.
- Save and restore with `QSettings`: `saveGeometry()`/`saveState()` in `closeEvent`, and `restoreGeometry()`/`restoreState()` at startup. *Reset Layout* re-applies the default arrangement saved at first launch.
- Registry: a list of `PanelSpec(id, title, shortcut, factory)`; the main window loops over it to create docks and Window-menu items. A new tool is a new module plus one entry.

**Windows, sheets and state (sections 11–12 in Qt)**
- Shared state: one `QObject` model with a property per value and a `changed` signal per property. The setter returns early when the value is equal. When a window fills its controls from the model, wrap it in `QSignalBlocker(widget)`, so it doesn't send the change back.
- Secondary windows: keep one instance per window type in a dict on the app. `show_window(key)` creates it on first use, then `show()`, `raise_()`, `activateWindow()`. Save and restore each window's geometry with `QSettings` under its key.
- Sign-in sheet: a `QDialog` parented to the main window with `setWindowModality(Qt.WindowModal)` and `Qt.Sheet` added to its window flags, which slides from the title bar on macOS. While it's up, put a translucent dark overlay widget over the main window's central widget and `setEnabled(False)` on it.
- Settings: a `QMainWindow` or `QDialog` with a `QToolBar` of checkable tab actions over a `QStackedWidget`. Call `adjustSize()` when the tab changes.
- Confirmations: `QMessageBox` with the destructive button given `DestructiveRole` and the safe one `setDefaultButton`.
- Quitting: in the main window's `closeEvent`, close the secondary windows, then `QApplication.quit()`.
- Logging: a `logging.Handler` subclass that emits a Qt signal carrying the formatted line, so it works from any thread. The console is a `QPlainTextEdit` with `setMaximumBlockCount(10000)` and `setReadOnly(True)`. Also attach `RotatingFileHandler(maxBytes=1_000_000, backupCount=5)` and a `StreamHandler`.
- Crashes: set `sys.excepthook` and `threading.excepthook` to log the traceback and show the alert on the GUI thread (`QTimer.singleShot(0, …)`). Asyncio tasks use a loop exception handler that does the same.
- Capped buffers: `collections.deque(maxlen=N)` for chart data, history and log rows.

**Running it on macOS**
- **Anaconda breaks PySide6**: its `qt.conf` next to `python` points Qt at Anaconda's own plugins ("Could not find the Qt platform plugin cocoa"). Set `QT_PLUGIN_PATH` to `PySide6/Qt/plugins` before importing QtWidgets, or better, avoid Anaconda.
- Give the app its **own virtual environment** in the project (`.venv`) and a double-click launcher (`App Name.command`) that creates the venv on first run. Don't depend on a Python that lives on an external drive or in a specific conda install: it can disappear.
- Apps that use **Bluetooth** must be started from Terminal.app (or as a signed .app with a Bluetooth usage description). Started from an editor's or agent's shell, macOS kills them with SIGABRT (exit 134) the moment they touch Bluetooth. The `.command` launcher opens in Terminal, so it works.
- Hardware apps should take the serial port only while connected, and say clearly in the UI when another program holds it.

## 14. Custom-drawn UI and viewports (Unity, games, canvas tools)
UI drawn by the app itself (Unity IMGUI/uGUI, HUDs, overlays, WebGL/canvas tools) gets none of the OS layout for free, so these rules replace what the toolkit would otherwise do. Sections 3–5 and 11 still apply to how panels look and behave.

**Scale with the screen, not the pixel count.**
- Every panel, font and margin goes through **one shared scale factor** based on the view height (for example `max(0.5, Screen.height / 720)`), so a panel covers the same share of the view on a Retina laptop, an external monitor and a small Game view. Raw pixel sizes look different on every machine.
- Check at two sizes (a small window and full screen) and on a Retina and a non-Retina screen when one is available.

**Scaled UI stays sharp.** Scale by drawing bigger, never by stretching something already drawn: stretched text and icons go soft.
- Multiply font sizes, box sizes and margins by the scale factor, and round positions and sizes to whole pixels. Don't scale finished UI with a transform (`GUI.matrix`, CSS `transform: scale`, a scaled canvas or render texture).
- Text and UI render at the screen's native (Retina) resolution, even when the 3D view or a preview renders lower to save GPU. Draw UI after the 3D view is upscaled (a screen-space overlay), not into the low-resolution buffer.
- Icons are vector (SVG, SDF) or bitmaps at 2× and 3×. Never show a bitmap larger than its real pixel size.
- Look at a zoomed screenshot of text at the largest and smallest scale; soft edges are a bug.

Greeting and working screens are sized differently (decide per screen, section 5): give each its own size set, not one shared set. Panels over a live view stay compact so they hide as little of it as possible.

**Panels never cover what they describe.**
- Overlays and HUD boxes don't overlap each other or the readouts and views underneath, at the smallest and the largest window size. If content and controls compete for space, give them separate panes (main view | side column) instead of floating one over the other.
- Text that can grow (titles, status, errors) wraps or truncates *inside* its box; a long title must not push its box over another readout. Keep titles short.
- Main view and auxiliary views (minimap, camera feed, splat view) sit in **separate spaces**, and a key or button swaps them.
- Long settings panels get **Simple** and **Advanced** modes. Simple fits without scrolling; Advanced holds the tuning sliders. Put Reset and other key buttons at the top, never below the fold at the default size.

**Viewports navigate like the Unity/Blender editor, on a trackpad too.**
- Over a 2D map or 3D view: **scroll or pinch zooms**, **left-drag orbits** (or pans on a 2D map), **right-drag, middle-drag or Shift-drag pans**, **F frames** the subject, and a reset key (for example T) returns to the start view. Two-finger scroll may pan *only* if scroll-to-zoom is still available with a modifier key, and the hint line says so.
- Input only affects the view **under the pointer**, never a view in another pane or window.
- Zoom and pan speed scale with distance to the subject, so control feels the same up close and far away. Default speeds must feel responsive: if the user says it's slow or frustrating, speed is part of the bug.
- Render viewers at a sensible resolution (360–720p is enough for previews), so navigation stays smooth.
- Trackpad gestures can't be simulated from a script: say so, and ask the user to try pinch and two-finger scroll before calling it done.

**Unity specifics.**
- IMGUI: a shared `GuiScale` helper used by every script, including shared info panels. It hands out scaled `GUIStyle`s (`fontSize` × factor, rounded) and scaled `Rect`s; it doesn't set `GUI.matrix`, which blurs text. uGUI: `CanvasScaler` set to *Scale With Screen Size* with one reference resolution for the project, TextMesh Pro text (SDF stays sharp at any size), and canvas *Pixel Perfect* on for screen-space canvases.
- With a lowered URP render scale, keep UI on a *Screen Space – Overlay* canvas (or IMGUI), which draws at native resolution after the upscale.
- Unity on macOS gets no pinch gesture from the Input System. Use a small native trackpad plugin (NSEvent magnify) shared by every scene that needs it, falling back to scroll wheel zoom.
- When the project uses the Input System only, read keys with `Keyboard.current`, never the old `Input` class: it throws on the first frame and the scene silently does nothing.
- uGUI forms (login, settings): set button and field **Navigation to None** unless keyboard or gamepad navigation is wanted. Otherwise any HID device (a gamepad, or a dev board that shows up as a keyboard) moves focus and opens dropdowns on its own.
- Editor windows (`EditorWindow`): set `titleContent` every time the window loads. Status text wraps in a box instead of being cut off in a one-line field. The log area fills the remaining height. Primary buttons go at the top. Look at the redrawn window before saying it works.
- Load scans, models and servers with async work or a background thread; finish on the main thread in small steps per frame. Show the section 11 loading panel meanwhile.
- Desktop builds (Mac, Windows, Linux): cap the frame rate (60 fps unless the user asks otherwise), and on Retina don't render 3D at the full native resolution. Lower the URP render scale or resolution, or the GPU sits at 95% on a simple scene; UI stays at native resolution (see above).

**Game override (§6.1):** Kept fully. uGUI + CanvasScaler (scale by height), Pixel Perfect, Point-filtered sprites, UI on Screen Space Overlay at native resolution, no overlap at 1280×720 and 3840×2160.

## Game feel (new section)
- Every gesture-driven control shows its gesture glyph + hold ring.
- Every hold has a visible fill.
- Nothing triggers on a single frame.

## Pre-delivery checklist
- [ ] Sidebar runs the full window height and the traffic lights sit inside it
- [ ] Title is inline in the toolbar, left-aligned, with no separate title bar
- [ ] Body text is 13 px with the system-ui stack
- [ ] Exactly one accent colour, plus status colours only where they carry status
- [ ] Selected list and sidebar rows are rounded inset highlights
- [ ] Section headers are sentence case, not all caps
- [ ] No gradients, glows, neon accents or emoji icons
- [ ] Text contrast is at least 4.5:1, using the darker status variants for coloured text
- [ ] Dark-mode values come from the table above if dark mode is requested
- [ ] Controls are Mac-sized (22 px regular, hit areas at least that), and at least 44 px if the design targets touch (iPad)
- [ ] Colours use the macOS values (green #28CD41), not the iOS ones
- [ ] Layered shadows with the 0.5 px ring; no thick or dark borders
- [ ] The blur includes `saturate(180%)` and the `-webkit-` prefix, with a solid fallback
- [ ] The toolbar / drag zone is sparse, and empty states hide controls that do nothing yet
- [ ] Primary actions show their keyboard shortcuts (in the menu, right-aligned, and in toolbar tooltips)
- [ ] The medium matches the request: an "app" is a native window, not a web page
- [ ] Native window: drags by the title bar, resizes from edges and corners, zooms and goes full screen (checked on the real window, not a `grab()` snapshot)
- [ ] No fake traffic lights in a native window, and no title text drawn over content
- [ ] At the minimum window size, no text is clipped; the inspector hides and cards reflow before anything gets cut off
- [ ] Native app starts with a double-click launcher and its own environment, with no dependency on Anaconda or an external drive
- [ ] The main task works from the main window alone; it shows only the 3–7 most-used actions
- [ ] Every command is in the menu bar (App, File, Edit, Format, View, custom, Window, Help, leaving out those that don't apply), with its shortcut shown; anything in the toolbar is also in a menu
- [ ] Menus, checked on the open menu bar: title-style capitals, "…" where input is needed, Show/Hide labels follow the state, Window has Minimize and Zoom, submenus one level deep, no item icons
- [ ] Spacing uses only the section 6 values; edges line up, nothing is stretched or flush to the window edge, and a screenshot was checked for it
- [ ] Each screen's style (greeting or serious) was chosen by what the user does there; each has its own sizes, and changing one didn't move the other
- [ ] Settings is reachable from the Window menu, stays in sync with duplicate controls, has reset options, and doesn't restore live conditions
- [ ] Help menu search shows and runs commands; the Welcome page appears on first launch and from Help ▸ Welcome, without blocking
- [ ] Every function is in the in-app guide with an explanation; no shortcut reuses a standard Mac one
- [ ] A menu bar extra, if any, opens a menu, can be switched off, and is never the only route to a feature
- [ ] Rare and advanced options are in Settings (⌘,) or one *Advanced* disclosure, not in the main window
- [ ] Advanced tools are panels opened from the Window menu: they dock or float, open as a single instance, remember their layout, and there's a Reset Layout command
- [ ] Panels are declared in one registry, so a new tool is added without editing the main window
- [ ] One screen, one job: sign-in, settings, usage/history and logs are separate windows or sheets, not sections of the main window
- [ ] Sign-in is a sheet over the dimmed, non-interactive main window
- [ ] Settings is its own ⌘, window with tab icons; changes apply immediately
- [ ] Irreversible or disruptive actions show a confirmation saying exactly what happens, with the safe button as the default
- [ ] Every action gives visible feedback (state change, toast, progress, inline error); obscure features explain themselves
- [ ] All windows share one state; values update everywhere; no update loops (equal values don't notify; controls filled from the state don't send it back)
- [ ] Each window opens once, remembers its position, and closing the main window quits
- [ ] Logs, history, chart data and undo are capped
- [ ] Logging goes to the terminal, Window ▸ Debug Console (⌥⌘L) and a rotating log file, covering actions, state changes, connections and errors
- [ ] Unexpected errors are logged with a traceback and shown in an alert with a Show Debug Console button
- [ ] Loading never freezes the UI; the loading panel shows elapsed time and the latest output, and turns orange when stuck and red when crashed
- [ ] Controls that mirror a server's state keep the user's click (stale replies can't undo it)
- [ ] Every keyboard key in use is listed in a visible hint or a ? overlay, and does what its label says
- [ ] Custom-drawn UI: panels scale with the view height through one shared helper and cover the same share of the screen on every machine
- [ ] Game font = Sprout pixel TTF at integer multiples: 28 (body), 42 (numbers/headers), 56 (titles), 112 (Hub title); never 13 px
- [ ] Canvas spacing tokens: multiples of 4 canvas units (8 · 16 · 24 · 32 · 48); screen edge inset 24
- [ ] No blur or shadows except 4-unit hard drop shadow (#000000 35 %) under text on the 3D view
- [ ] Every gesture-driven control shows its gesture glyph + hold ring; every hold has a visible fill; nothing triggers on a single frame
