---
name: "big-sur-ui-lhan"
description: "Modded Big Sur UI skill for LHAN (VR-Magic roguelike). macOS Big Sur styling adapted into the Sprout Lands pixel UI for Unity Editor windows and in-game HUD: full-height sidebars, unified toolbars, inset lists, SF Pro / pixel font, system greys with one accent, status colours, compact controls. A separate copy of Claude's original big-sur-ui skill — never edit the original."
---

# macOS Big Sur style UI — LHAN modded copy

Build interfaces that look like a native Mac app from macOS 11 Big Sur onward. Big Sur is restrained: grey and white surfaces, one accent color, colour only where it means something. Do not add gradients, glows, neon accents, decorative illustrations or custom brand palettes unless the user asks for them.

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
- For native builds, also follow sections 10–12. For UI drawn inside a game engine or canvas, or any 3D/2D viewport, also follow section 14.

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
- Window background #1E1E1E, content #282828, raised levels #2C2C2E and #3A3A3C, label rgba(255,255,255,0.85), secondary label #98989D, separator rgba(255,255,255,0.1)
- Design dark mode on its own terms; never just invert the light palette. Dark surfaces need more separation between levels than light ones, and never use pure #000000 for a background.
- Shadows need roughly twice the opacity in dark mode to stay visible.

Rules:
- Colour means something. Use the accent for selection and primary actions, green/orange/red for status, and coloured glyphs in the sidebar. Everything else stays neutral. Never fill a large area with the accent.
- Show hierarchy with background colour, not borders: window → sidebar/panel → card → input, each one step lighter or darker. Where an edge is needed, use a 0.5 px low-opacity outline, never a thick or dark border.
- System colours are bright and fail contrast as text on white. For status text, use darker variants (green #248A3D, orange #C93400, red #D70015), or put the bright colour in a dot or badge next to neutral text.
- No gradients except the subtle top-to-bottom shading on push buttons.

## 5. Controls
**Two styles, and you decide which each screen needs.** Judge every screen, dialog, panel and state by what the user is doing there, not by its name; don't wait to be told. One size set for everything makes a welcome look tiny or a workspace look like a children's app.
- **Serious (working) style** when the user reads, compares, monitors or changes many things, stays for a while or returns often: editors, dashboards, control and trainer panels, Settings, lists, logs, inspectors. 13 px text, 22 px controls, the compact spacing below.
- **Greeting style** when there is one decision or very few, the user is arriving, waiting or passing through, and nothing competes for space: welcome, sign-in, lobby or "join class", onboarding steps, a first-run or empty state, a finished or success screen. Large title 26 px, one large primary action (about 28–36 px tall), larger icon or artwork, generous space, a narrow centred column.
- **Mixed screens** are styled by region (a compact app can have a roomy empty state inside one pane). A greeting screen that grows features (device lists, many options) becomes a working screen. When unsure, use the working style.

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

| Spacing | Value |
|---|---|
| Content inset from the sidebar and window edges | 20 px, the same left and right |
| Gap between groups or cards | 12 px (20 px where a new titled section starts) |
| Section title to its group | 6 px |
| Padding inside rows and cards | 10 px horizontal, 8–12 px vertical |
| Gap between buttons and other controls | 8 px |
| Icon to label | 8–10 px in list rows, 6 px in buttons |

- **Proximity shows grouping:** the space inside a group is always smaller than the space between groups. A title sits closer to its own group than to the one above.
- **Shared edges:** titles, cards, tables and toolbars line up on the same left and right edges, and columns that sit side by side start and end together. No panel runs flush to the window edge while its neighbours are inset.
- **Don't stretch to fill:** controls, pills and rows keep their natural height, centred in their bar. Spare space goes to one flexible area (a list, chart or log) or stays at the bottom, not into bigger gaps or taller controls.
- **Forms:** labels in one column, controls starting on one line, related controls on the same row.

| Element | Corner radius |
|---|---|

## 7. Color contrast & status
- Contrast target is at least 4.5:1 for body text on its background.
- Use the darker status variants for coloured text on light surfaces (green #248A3D, orange #C93400, red #D70015). Put bright status colours in dots, badges or fills next to neutral text instead of as long runs of body text.

## 8. Adaptation to Unity / Sprout Lands (LHAN)
The original Big Sur skill targets native macOS apps and web mockups. LHAN uses Unity IMGUI for Editor debug windows plus the Sprout Lands pixel UI pack for in-game HUD. These rules apply as closely as the medium allows:

- **One shared scale factor** based on view height (SproutUI.Scale from Screen.height/720). Round positions/sizes to whole pixels; never stretch finished UI with `GUI.matrix`.
- **Colours:** reuse the Big Sur system palette for status text where readable against the Sprout Lands palette (Ink/Cream/Wood). Sprout Lands palette takes precedence for fills; Big Sur status colours (green/orange/red) map to status dots/badges.
- **Typography:** body 13 px-equivalent (Sprout pixel font at sizeMul 1 = 18 px at 720p). Use sentence case headers, not all caps.
- **Controls:** Mac-sized (22 px regular-equivalent), radius 6 px equivalents, focus rings where keyboard focus matters.
- **Editor windows:** `titleContent` set on load; status text wraps in a box; primary buttons at the top; log area fills remaining height; single instance via `EditorWindow.GetWindow`.
- **Sidebar/toolbar:** kept where the EditorWindow chrome allows (real title bar used; inline title + toolbar row just below it). No fake traffic lights in Editor windows.
- **Single instance, remembers position** per window type (EditorWindow.GetWindow handles persistence).
- **No emoji icons.** Icons are Sprout Lands sprite cells or line glyphs.

## Pre-delivery checklist (LHAN)
- [ ] Body text is 13 px-equivalent with a clean system/pixel font stack
- [ ] Exactly one accent colour, plus status colours only where they carry status
- [ ] Selected rows are rounded inset highlights
- [ ] Section headers are sentence case, not all caps
- [ ] No gradients, glows, neon accents or emoji icons
- [ ] Text contrast at least 4.5:1, using darker status variants for coloured text
- [ ] Controls are compact (22 px regular equivalents), hit areas at least that
- [ ] Colours use the macOS values (green #28CD41), not the iOS ones
- [ ] Layered shadows with 0.5 px ring equivalents; no thick or dark borders
- [ ] Sidebar runs the full window height where a sidebar exists
- [ ] Title is inline in the toolbar, left-aligned, with no separate title bar
- [ ] Spacing uses only the section 6 values; edges line up, nothing flush to the window edge
- [ ] Each screen's style (greeting or serious) chosen by what the user does there
- [ ] Settings reachable from Window menu, stays in sync, has reset options
- [ ] Irreversible actions show a confirmation with the safe button as default
- [ ] Every action gives visible feedback (state change, toast, progress, inline error)
- [ ] Each window opens once, remembers its position, single instance
- [ ] Logs are capped; loading panels show elapsed time
- [ ] Custom-drawn UI scales with the view height through one shared helper; UI drawn at native resolution
- [ ] No overlay covers another overlay or the readout it sits on
- [ ] No emoji icons anywhere
