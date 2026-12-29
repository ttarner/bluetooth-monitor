# UI guidelines

## Current UI framework

Detected UI framework:

- WPF

Main UI files:

- `src/BluetoothMonitor/MainWindow.xaml`
- `src/BluetoothMonitor/OverlayWindow.xaml`
- `src/BluetoothMonitor/App.xaml`

## Current visual direction

One idea: every device row is a battery. The row is the battery body, the tinted fill is the charge.

- ink blue surfaces, light text, and a sky blue accent (no purple) (`AccentBrush`) for selected and primary controls
- each device type and settings section has its own hue, shown on a `Badge` tile
- the overlay keeps hardware stats white, with color for the weather and music icons and battery levels; the `OverlayAllWhite` setting turns everything white, battery levels included
- green, amber and red mean battery charge, warnings and errors; keep other hues clear of them
- text on accent or badge colours is dark (`InkBrush`)
- `Bahnschrift` for titles and numbers, Segoe UI for everything else
- styles live in `Themes/Theme.xaml`, stroke icons in `Themes/Icons.xaml`; reuse them rather than setting colours locally
- settings are sections split by hairlines, not nested cards

## Main window constraints

- default 900 x 680, minimum 760 x 560 (also set as `MinimumWindowWidth`/`MinimumWindowHeight` in code-behind)
- `WindowStyle="None"` with a custom `WindowChrome`; the 56 px title bar is the caption, so controls in it need `WindowChrome.IsHitTestVisibleInChrome="True"`
- explicit rounded clipping with an 8 px corner radius

## View structure

Tabs in the title bar (`DevicesTab`, `OverlayTab`, `SettingsTab`) switch between `DevicesView`, `OverlayView` and `SettingsView`. The show/hide overlay button is always visible in the title bar.

## Overlay UI constraints

Detected from `OverlayWindow.xaml`:

- `SizeToContent="WidthAndHeight"`
- one slab with a fixed width of 248, so changing values never move it
- `WindowStyle="None"`
- `AllowsTransparency="True"`
- `Topmost="True"`
- `ShowActivated="False"`

Overlay behavior expectations:

- visually minimal
- does not steal focus
- click-through
- stable enough for gaming overlays

## Existing UX patterns to preserve

- device cards expand across the available content width
- dashboard content starts visually from the left
- settings are grouped into consistent cards
- About is a section in Settings, not a popup window
- per-device overlay visibility uses an icon-based toggle affordance

## UI editing rules

- Do not rename existing named controls unless necessary.
- Do not break existing event hookups.
- Avoid accidental clipping from fixed widths or overly tight grids.
- If a control uses shared style resources, update the style instead of applying one-off visual properties everywhere.
- When changing segmented controls or sliders, verify selected, hover, and unselected states.

## Manual UI regression hotspots

Known sensitive areas based on recent changes:

- overlay position picker and its live preview
- slider value columns
- device card width adaptation
- compact device-card density on the dashboard
- overlay width and widget text stability
- maximized custom-chrome bounds on non-primary monitors
- mixed-DPI monitor moves while the overlay is visible

## Responsive and DPI guidance

Current expectations:

- prefer `Grid`, `Auto`, and `*` sizing over fixed card widths
- keep scroll viewers enabled for vertically long views
- keep enough right-side breathing room so vertical scrollbars do not visually crowd nearby cards
- use layout rounding so borders and text stay crisp at fractional scale factors
- preserve readable layout at 100%, 125%, 150%, 175%, and 200% Windows scaling
- avoid assuming the primary monitor work area for overlay placement
- treat overlay bounds as monitor-specific and DPI-aware

When changing the custom window or overlay:

- remember that WPF `Border.CornerRadius` does not clip child content on its own
- preserve the explicit rounded clipping path on the main shell unless you intentionally replace it
- verify maximized bounds against the monitor working area
- verify the main window remains usable on tighter logical widths caused by high DPI
- avoid introducing new hardcoded monitor or pixel assumptions

## Icon guidance

Icons are 24 x 24 stroke geometries in `Themes/Icons.xaml`, shown with the `Icon` style. Add new ones there instead of using emoji, icon fonts or external libraries.

The app icon is drawn in `Assets/AppIcon.svg` (32 px and up) and `Assets/AppIconSmall.svg` (16 to 24 px). `AppIcon.ico` and `AppIconSource.png` are exported from them, so change the SVGs first. The tray icon is drawn at runtime by `Services/TrayIconRenderer.cs`.

## Accessibility and readability

No explicit accessibility framework or automation strategy was detected.

Still, future agents should aim for:

- readable contrast in dark mode
- unclipped text at 100%, 125%, and 150% display scaling
- clear selected/unselected states
