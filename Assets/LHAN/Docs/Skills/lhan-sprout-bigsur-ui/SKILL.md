---
name: lhan-sprout-bigsur-ui
description: Sprout Lands uGUI styling and interaction rules for Relic Run.
---

# Relic Run UI — Sprout Lands + Big Sur rules

Use this guide only for LHAN game UI. Keep editor-window guidance separate from in-game screens.

## Typography

Use the Sprout pixel font through `UiTheme.Font`, with TMP's default SDF font as glyph fallback.
Use fixed sizes only: 28 px body, 42 px numbers and headers, 56 px titles, and 112 px hero titles.
Never use auto-sizing. All player-facing copy comes from `LHAN.UI.Strings`.

## Colour and surfaces

Use Sprout cream/brown 9-slice art for surfaces and #4B2E22 for text on those surfaces. Ember
orange (#FF9500) is the sole accent for selection, primary actions, and progress. Status colours:
HP #FF453A, armor #98989D, energy #0A84FF, gold #FFD60A. Status text uses darker accessible
variants. Use hard-edged Sprout frames; do not blur panels or add soft shadows.

## Controls and spacing

The HUD is compact and task-focused. Hub, boon choice, and run-end screens use one prominent
centred action. Build spacing on a 4-unit grid: 8, 16, 24, 32, or 48 units; keep a 24-unit screen
inset. Mouse and keyboard must remain usable in development; gesture controls show a glyph and a
visible hold ring. Hold actions never confirm from a single frame.

## Motion

Use 150–250 ms ease-out transitions. Panels slide/fade over 200 ms; selected boon cards animate
from 1.0 to 1.06 scale over 150 ms.

## Unity implementation

Use uGUI, TextMeshPro, Screen Space Overlay, a CanvasScaler set to Scale With Screen Size at
1920×1080 with height matching, and Pixel Perfect rendering. Keep the HUD, world overlay, screens,
toasts, and fader on separate child canvases with increasing sort orders. Use point-filtered Sprout
sprites and 9-sliced frames. Disable raycast targets on decorative graphics and labels. All buttons
use `Navigation.Mode.None`; `UiPoseNavigator` owns gesture/keyboard navigation and requires a
stable selection before confirmation.

Check HUD rectangles at 1280×720, 1920×1080, 2560×1440, and 3840×2160. Text must not overflow.
Preserve the game’s English-only wording and do not edit the source assets in `Legacy`.
