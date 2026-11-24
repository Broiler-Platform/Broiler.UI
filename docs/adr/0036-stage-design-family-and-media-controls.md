# ADR 0036 - Stage design family, 2D spatial navigation, and media controls

**Status:** Proposed  
**Date:** 2026-11-24

## Context

`Broiler.UI.Standard` and the `.Standard` control assemblies target pointer-and-keyboard desktop chrome:
sequential `Tab` traversal, `1px` inset focus rings suppressed after pointer presses, compact `28–34px`
controls, cascading menu bars, hover tooltips, and secondary dialogs that break out into separate OS
windows (ADR 0025, ADR 0026).

Media and ten-foot surfaces — `Broiler.Broadplay` in Theater or living-room mode, TV/console hosts, and
couch-distance launchers — operate under different physical constraints:

1. **Directional and remote input.** Users navigate spatially in two dimensions (`Up`, `Down`, `Left`,
   `Right`, `Select`, `Back`, and hardware media keys) rather than pressing `Tab` through document order
   or aiming a cursor at `30px` targets.
2. **Viewing distance and dark-room optics.** At three meters, `13px` labels and `1px` focus outlines
   disappear, while bright light-mode chrome washes out video contrast. Focus must remain continuously
   visible with a bold outer halo, distance-scaled typography, and overscan-safe margins.
3. **Single-surface ambient chrome.** Overlays, action sheets, and folder pickers must remain inside the
   active presentation stage over a dimmed scrim rather than spawning desktop windows, and transport
   controls must conceal automatically during idle playback while keeping captions unobstructed.

ADRs 0001, 0007, 0010, and 0019 separated neutral control contracts (`Broiler.UI.<Control>`) from
`Standard` specifically so another design family could coexist over the same `UiElement`, `UiSession`,
`UiFactorySet`, and `BRenderList` core.

## Decision

1. **Add minimal neutral seams to `Broiler.UI`.**
   - `UiNavigationAction`, `UiNavigationDirection`, and `UiNavigationMapper` translate directional keys,
     confirm/back keys, remote/D-pad names, and media transport keys from `UiInputEvent` without pulling
     device-specific types into control contracts.
   - `UiSession.FocusVisibilityPolicy` adds `UiFocusVisibilityPolicy.Always` alongside the default `Auto`
     policy so ten-foot sessions keep focus halos visible even if a pointer moves.
   - `UiViewportInsets` and `IUiViewportInsetsHost` publish safe-area / TV overscan insets neutrally.
   - `IUiDisplayStateHost` exposes optional fullscreen toggling and display-sleep inhibition for active
     video sessions.
2. **Introduce `Broiler.UI.Stage` in `src/Foundation/` alongside `Broiler.UI.Standard`.**
   `Broiler.UI.Stage` owns `StageThemeTokens` (`CinemaDark`, `AmbientLight`, `HighContrast`),
   `StageControlPaint`, `StageThemeController`, `StageSpatialNavigator` (2D geometric candidate scoring,
   per-rail focus memory, and `Back` stack), `StageIdleController` (`IUiClock`-driven OSD auto-hide),
   `StageScrollCamera` (peek-padded focus centering), and `StageUiSessionBuilder`. Like
   `Broiler.UI.Standard`, it exposes no public concrete `UiElement` types and references only
   `Broiler.UI` and `Broiler.Graphics`.
3. **Ship selective `.Stage` implementations under `src/Implementations/Stage/<Category>/`.**
   Core contracts needed by ten-foot and media workflows (`Window`, `Dialog`, `Panel`, `ScrollView`,
   `Label`, `ImageView`, `ProgressBar`, `Button`, `ToggleButton`, `Menu`, `Slider`, `ListView`,
   `ComboBox`, `Edit`) receive `Broiler.UI.<Control>.Stage` packages and `IUiElementFactory`
   implementations. Desktop-only authoring controls (`CodeEditor`, `FormatCodeView`, `RichEdit`,
   `PrintDialog`, `ScanDialog`, `Splitter`) are intentionally omitted from `Stage`.
4. **Add the `Media` runtime category (`MediaStage`, `MediaTransport`, `MediaCard`, `TileGrid`).**
   `src/Abstractions/Media/` defines platform-neutral contracts for full-bleed playback stages,
   accessible media transport bars, poster/artwork cards, and virtualized tile grids, paired with `.Stage`
   implementations under `src/Implementations/Stage/Media/`.
5. **Keep `Broiler.UI.All` unchanged and add `Broiler.UI.Stage.All`.**
   Office and productivity consumers referencing `Broiler.UI.All` do not pull in `Stage` or `Media`
   assemblies; ten-foot and media applications reference individual `.Stage` packages or
   `Broiler.UI.Stage.All`. Every shipping assembly remains reflection-free for NativeAOT publishing.

## Consequences

- `UiTopologyTests` governs `Broiler.UI.Stage`, `Broiler.UI.Stage.All`, the `Media` category, and
  `src/Implementations/Stage/<Category>/` with the same abstraction-mirror and native-surface checks
  enforced for `Standard`.
- `Broiler.Broadplay` can host its Theater / `--stage` experience on `StageMediaStage`,
  `StageMediaTransport`, `StageTileGrid`, `StageMediaCard`, and `StageSpatialNavigator` while keeping
  its desktop window mode on `Standard`.
- Full hardware gamepad axis/stick support remains gated on a future `Broiler.Input.Gamepad` contract;
  `UiNavigationMapper` already accepts standard gamepad/D-pad key names so controls will not change when
  that provider lands.
