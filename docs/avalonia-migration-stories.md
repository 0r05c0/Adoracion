# Avalonia migration stories

Step-by-step backlog for porting [Adoracion](https://github.com/0r05c0/Adoracion) (`master`, WPF) onto this Avalonia solution. One feature, one branch, one pull request. A story is not done until its tests are in that same pull request.

Source of behavior: `https://github.com/0r05c0/Adoracion` branch `master`. Solution shape: [base_architecture.md](../base_architecture.md). Design rules that override that file: [AGENTS.md](../AGENTS.md). Current facts and the next story: [Memory.md](../Memory.md).

Stories 1–32 are the worship-player parity path. Stories 33 and 34 are lower priority. Story 36 follows story 35. Story 37 replaces the playlist navigation rules in story 10. Story 38 describes the playlist favorite star, the Favoritos remove button, and the playlist X in place of the trash icon. Story 39 holds a still image on the audience screen until the operator moves on. Story 40 removes the legacy database files beside the executable after they have been copied into the app-data folder. Story 42 lets the operator pick which USB stick to list when more than one is connected. Story 43 plays a playlist row on double-click. Story 44 drives the operator bars from the playback port. The playing row shows an animated mark. Story 45 puts previous, play/pause, stop, and next on the Windows taskbar thumbnail. Story 46 publishes now playing to the Windows media flyout and to Linux desktop shells, and accepts play, pause, stop, next, previous, and seek from those shells. Story 47 serves a phone remote on the local network while a Remote Control switch in Settings is on, and that page shows a QR code for the phone. Story 48 replaces the operator window with an always-on-top mini player. An arrow the other way brings the operator window back. macOS is a later plan at the bottom of this file. Do not start it while stories 1–36 are open.

## How to use this file

- Branch from the current line of work. Suggested name: `story/<id>-<slug>`.
- The pull request contains the feature and its tests. Do not merge a feature whose tests are promised for a later pull request.
- A pull request that adds a package also adds it to `THIRD-PARTY-NOTICES.md`.
- After a story merges, append it under Landed in [Memory.md](../Memory.md) and set the next story id.

## Definition of done

- Domain rules live in `Adoracion.Core`. SQLite, media engines, screens, file dialogs, and OS process launches live in adapters under `Adoracion.Infrastructure` or `Adoracion.App`.
- View models do not reference Avalonia types. Views bind to view models. View models depend on ports.
- New C# files keep the GPL v3 header used in the WPF sources ("version 3 of the License, or (at your option) any later version").
- `dotnet test` passes on Windows and Ubuntu without a second monitor, a USB drive, GitHub, or a working media engine. Engine adapter tests skip on an operating system they do not target.

## Ports

Core defines operations, not engines.

| Port | Adapters | Must not leak |
| --- | --- | --- |
| `IPlaybackService` | Media Foundation on Windows (default), GStreamer on Linux (default), LibVLC (optional on both) | LibVLCSharp, Media Foundation, and GStreamer types outside their engine adapter |
| `ISettingsStore`, `IFavoriteStore`, `IPlaylistStore` | SQLite, one class per store | `SqliteConnection` and SQL outside the adapter |
| `IFileReveal` | Explorer on Windows, `xdg-open` on Linux | `explorer.exe` outside the adapter |
| `IDriveSource` | Windows and Linux volume rules | `WM_DEVICECHANGE` in shared code |
| `IDisplayLayout` | Avalonia `TopLevel.Screens` | WinForms `Screen`, `HWND` |
| `IThumbnailToolbarService` (story 45) | Windows taskbar thumbnail toolbar. No-op on Linux and macOS | `ITaskbarList3`, `HWND`, `WM_COMMAND`, and `HICON` outside the Windows adapter |
| `ISystemMediaService` (story 46) | Windows System Media Transport Controls, Linux MPRIS. No-op on macOS | WinRT `Windows.Media` types, D-Bus types, `HWND`, and `MPNowPlayingInfoCenter` outside their adapters |
| `IRemoteControlHost` (story 47) | One HTTP listener in the App project, on every operating system | `HttpListener` outside the host |
| `IWirelessLink` (story 47) | Station association and private IPv4 addresses. A fake in tests | `NetworkInterface` outside the adapter |
| `IWirelessAccessPoint` (story 47) | Linux NetworkManager. Windows hosted network. Unavailable on macOS and inside Flatpak | NetworkManager, `wlanapi`, and hostapd outside the adapter |

Every engine delivers frames as a Core `VideoFrame` (width, height, stride, BGRA bytes). One Avalonia `VideoSurface` control paints them, on the operator window and on the audience window. No view references an engine library. `VideoView` and its floating-window overlay workaround are removed in story 15. Dependency injection registers the interface only. The composition root in `App.axaml.cs` may see the concrete adapter. View models and Core may not.

Do not add a generic SQL bus. Repository methods stay domain-shaped: `SavePlaylist`, `GetFavorites`, `GetSetting`. Another database or another video engine is a new adapter class, not an edit to playlist or transport rules.

Do not create separate Windows and Linux projects, and do not create the Avalonia mobile template (`Android`, `iOS`, `Browser`). A small OS branch uses `OperatingSystem.IsWindows()` or `OperatingSystem.IsLinux()` inside the adapter. `Adoracion.Core` has no AXAML. Avalonia's own template names a project Core and puts views there. Do not follow that naming.

Shared services are singletons. View models are transient. Only `App.axaml.cs` resolves the container. Do not use `Microsoft.Maui.Essentials`. It does not cover Linux.

## Media engines

- Windows default: Media Foundation through P/Invoke (Vortice.MediaFoundation), with calls guarded by `OperatingSystem.IsWindows()`. Do not use the WinRT `MediaPlayer`, because it needs a `-windows` target framework. The project stays one `net10.0` project.
- Linux default: GStreamer `playbin` with an `appsink`, through bindings or thin P/Invoke to `libgstreamer-1.0`.
- LibVLC is optional on both operating systems:
  - Windows ships it from the `VideoLAN.LibVLC.Windows` NuGet package (LGPL build), never the GPL build and never a VLC install. Publish `win-x64` only. Keep the plugins the app needs (codecs, demuxers, audio output, video callbacks) and drop the rest, such as skins, Lua, streaming, and visualizers. The binaries go in a `libvlc/` folder next to the app. The engine is available when `libvlc.dll` and `libvlccore.dll` are in that folder. The installer offers it as an optional component, unchecked by default. The portable zip includes it.
  - Linux has no LibVLC NuGet package. The engine is available when the system libvlc is found.
  - Flatpak has no LibVLC, because the sandbox cannot load host libraries.
- LibVLC renders through its video callbacks into `VideoFrame`. That removes the need for an X11 window handle. The cost is a frame copy, which needs a manual 1080p check.
- Media Foundation does not play `.webm`, `.flv`, and some `.mkv` files. Each engine reports the extensions it supports. An unsupported file shows a message that suggests LibVLC. It does not fail silently.

## Where files live

`settings.db`, `playlists.db`, and `favorites.db` go in the OS app-data directory. Inside Flatpak that is `~/.var/app/<id>/`. They do not go in the install directory or in the Music folder. Flatpak mounts the app at `/app`, which is read-only. When an old database file sits beside the executable and the app-data file does not exist, it is copied once. This applies to all three files.

The default hymns library is user media. On first launch, create `Adoracion` under the user's Music folder (`My Music\Adoracion` on Windows, XDG music `~/Music/Adoracion` on Linux) and write the placeholder file only then. Flatpak grants `--filesystem=xdg-music:create`. If a writable `Hymns` folder already sits next to the executable and contains files, keep that path. Do not copy or move media. Extra folders the user picks in Settings stay where they picked them.

## License

The app is GPL-3.0-or-later. `LICENSE` holds the GPL v3 text. `THIRD-PARTY-NOTICES.md` lists every shipped library with its license and project URL:

- MIT: Avalonia (including Headless), CommunityToolkit.Mvvm, Microsoft.Extensions.DependencyInjection, Microsoft.Data.Sqlite, Vortice.MediaFoundation.
- Public domain: SQLite.
- Apache-2.0: xUnit. It is test only and not shipped, and is listed for completeness.
- LGPL-2.1-or-later: LibVLCSharp, libvlc (`VideoLAN.LibVLC.Windows`), and GStreamer core. Users may replace the files in `libvlc/`. The Linux build uses the system libvlc and GStreamer.

Do not add GPL-only binaries, such as the GPL libvlc build or GPL GStreamer plugins bundled with the app.

## Design

CUPID is the working rule: composable, one job, predictable, idiomatic, domain-named.

- A feature test does not boot Avalonia, SQLite, or a media engine unless that story is an adapter integration test.
- A playlist session does not open a database or a video engine.
- Constructor injection. No `*.Instance` static services.
- CommunityToolkit.Mvvm, `async Task`, xUnit, Microsoft.Extensions.DependencyInjection.
- Names come from the domain: playlist, hymn library, audience screen.

Keep two SOLID ideas only where a port needs them: one reason to change per type, and a small interface when a second implementation or a test double must replace it. Do not add an interface for natural sort or time formatting. Do not add MediatR.

This matches Avalonia's MVVM, dependency injection, and cross-platform docs, and Microsoft's C# conventions. Public XML documentation uses complete sentences. Methods that return a task end in `Async`. Use `string` and `int`. Use `var` only when the type is obvious from the right-hand side.

## Themes and skins

The app is skinnable, in the spirit of old Winamp skins. A theme can change colors, and also sizes, shapes, icons, and where buttons and panels sit. Stories 27a, 27b, and 27c build the theme files and the skinnable controls. Story 27 loads user themes. Story 31 adds the theme picker. Everything an agent needs to build these stories is in this section. The WPF originals are in `https://github.com/0r05c0/Adoracion/tree/master/Themes` (`DarkTheme.xaml`, `LightTheme.xaml`, `Icons.xaml`), with the theme logic in `SettingsWindow.xaml.cs` (`DiscoverThemes`, `ReadThemeValue`, `ApplyThemeByNameAndMode`, `ValidateModeAvailability`).

### Folder layout

```
src/Adoracion.App/Themes/
  DarkTheme.axaml      Base theme. Complete: every key, every control style, every layout template.
  LightTheme.axaml     Override. Metadata, palette, and semantic colors only.
  Icons.axaml          Default icon geometries (StreamGeometry). Same key names as WPF Icons.xaml.
docs/themes.md                                              Theme author guide (story 27).
docs/themes/examples/CompactVertical/CompactVertical.axaml  Sample user skin (story 27).
<app data>/Adoracion/Themes/<ThemeFolder>/*.axaml           User themes. Same app-data root as settings.db.
```

Files under `src/Adoracion.App/Themes/` are `AvaloniaResource` items. User themes are never written to the install folder. Flatpak mounts `/app` read-only, and Windows Program Files is not writable without elevation.

### Load order

`App.axaml` loads these in order. A later layer overrides an earlier one. A key, style, or template that a later layer leaves out falls back to the base.

1. `FluentTheme`.
2. `Icons.axaml`, as a `ResourceInclude` in `Application.Resources`.
3. `DarkTheme.axaml`, as a `StyleInclude`. It is always loaded, in both modes. It is the base for every other theme.
4. The override layer, one of:
   - Nothing, when the theme name is `default` and the mode is Dark.
   - `LightTheme.axaml`, when the theme name is `default` and the mode is Light.
   - One user theme file, when a user theme is chosen (story 27).

The app sets `Application.RequestedThemeVariant` to `Light` or `Dark` to match the mode, so Fluent's own defaults agree with the theme.

### Anatomy of `DarkTheme.axaml`

The file is written to be read and copied by people who are not developers. It is the starting point for every new theme.

- The root element is `<Styles>`. Resources go in `<Styles.Resources>`. Control styles and control themes follow.
- The file is split into six numbered sections. Each section starts with a boxed comment banner, as in the WPF file, followed by one comment line that says what a theme author changes in that section. For example: `<!-- Change these colors to recolor the whole app. -->`.
- Keys are grouped and ordered as listed below. Each key has a short trailing comment when its use is not obvious from the name.
- No section refers to a key from a later section.

**Section 1 — Metadata.** Three `x:String` resources. The values are read as text by story 27 without loading the file, so each must stay on one line in the form `<x:String x:Key="ThemeName">Standard Dark</x:String>`.

| Key | Dark value | Light value |
| --- | --- | --- |
| `ThemeName` | `Standard Dark` | `Standard Light` |
| `ThemeAuthor` | `Adoracion Team` | `Adoracion Team` |
| `ThemeMode` | `Dark` | `Light` |

**Section 2 — Palette.** `Color` resources. These are the only literal colors in the file, apart from the gradient and `SettingsPageBackground` in section 3.

| Key | Dark | Light |
| --- | --- | --- |
| `Palette_Primary` | `#1e4ddc` | `#0df2cc` |
| `Palette_OnPrimary` | `#FFFFFF` | `#111521` |
| `Palette_Background` | `#1a1f2e` | `#f6f6f8` |
| `Palette_Surface` | `#1a1f2e` | `#ffffff` |
| `Palette_Hover` | `#374151` | `#f1f5f9` |
| `Palette_Border` | `#2d3548` | `#e2e8f0` |
| `Palette_TextStrong` | `#FFFFFF` | `#111521` |
| `Palette_TextSoft` | `#64748b` | `#64748b` |
| `Palette_TextFaint` | `#64748b` | `#94a3b8` |
| `Palette_Danger` | `#ef4444` | `#ef4444` |
| `Palette_MissingBackground` | `#44FF0000` | `#FFFFEBEB` |
| `Palette_MissingForeground` | `#FFFF9999` | `#D32F2F` |

**Section 3 — Semantic colors.** Views and control styles use only these keys, never the palette directly. Each `SolidColorBrush` takes its color from the palette with `Color="{DynamicResource Palette_...}"`, so a theme that redefines only the palette recolors the whole app. Story 27a verifies that a palette override reaches the brush at runtime. If Avalonia does not update a brush resource that way, section 3 uses literal colors instead, and `docs/themes.md` tells authors to copy section 3 together with section 2.

| Key | Type | From palette | WPF key it replaces |
| --- | --- | --- | --- |
| `AppBackground` | brush | `Palette_Background` | `BackgroundDark`, `BackgroundSecondary` |
| `SettingsPageBackground` | brush | literal: Dark `#111521`, Light `#f6f6f8` | settings window and page (`BackgroundDark` in the settings window) |
| `PanelBackground` | brush | `Palette_Surface` | `PanelBackground`, `BackgroundLight`, `BackgroundPrimary` |
| `ItemBackground` | brush | `Palette_Surface` | `ItemBackground` |
| `HoverBackground` | brush | `Palette_Hover` | `HoverBackground` |
| `Primary` | brush | `Palette_Primary` | `Primary`, `AccentBlue`, `AddButtonGreen` |
| `OnPrimary` | brush | `Palette_OnPrimary` | `OnPrimary` |
| `TextPrimary` | brush | `Palette_TextStrong` | `TextPrimary`, `TextLight` |
| `TextSecondary` | brush | `Palette_TextSoft` | `TextSecondary` |
| `TextMuted` | brush | `Palette_TextFaint` | `TextMuted` |
| `BorderColor` | brush | `Palette_Border` | `BorderColor`, `ItemBorder` |
| `Danger` | brush | `Palette_Danger` | `DeleteButtonRed` |
| `MissingBackground` | brush | `Palette_MissingBackground` | `MissingBackground` |
| `MissingForeground` | brush | `Palette_MissingForeground` | `MissingForeground` |
| `DisplayInfoBackground` | vertical `LinearGradientBrush` | literal: Dark `#02003A` to `#00000e`, Light `#000000` to `#026957` | `DisplayInfoBackground` |
| `PrimaryColor` | `Color`, for animations | `Palette_Primary` | `PrimaryColor` |
| `OnPrimaryColor` | `Color`, for animations | `Palette_OnPrimary` | `OnPrimaryColor` |
| `TextSecondaryColor` | `Color`, for animations | `Palette_TextSoft` | `TextSecondaryColor` |

The WPF keys `Slate100` to `Slate900`, `OtherThemeBackground`, `OtherThemeTextPrimary`, and the `Palette_Blue`, `Palette_Teal`, `Palette_Slate_*`, `Palette_Gray`, and `Palette_OffWhite` names are not ported. The table above is the full list.

**Section 4 — Sizes and shapes.** Change these to make controls bigger, smaller, rounder, or squarer.

| Key | Type | Value | Used by |
| --- | --- | --- | --- |
| `Size_PlayerControl` | `x:Double` | 40 | previous, stop, next |
| `Size_LargeButton` | `x:Double` | 64 | play/pause |
| `Size_MiniButton` | `x:Double` | 24 | row actions, title bar buttons |
| `Size_PillButton_Height` | `x:Double` | 30 | pill buttons and toggles |
| `Size_PlayIcon` | `x:Double` | 24 | the icon inside play/pause |
| `Size_Icon` | `x:Double` | 16 | every other icon |
| `Size_TitleBar_Height` | `x:Double` | 48 | `TitleBar` |
| `Size_Sidebar_Width` | `x:Double` | 230 | `SettingsShell` sidebar |
| `Radius_Small` | `CornerRadius` | 4 | rows, menu items |
| `Radius_Control` | `CornerRadius` | 8 | text boxes, combo boxes, tabs |
| `Radius_Card` | `CornerRadius` | 12 | cards, splash, panels |
| `Radius_Pill` | `CornerRadius` | 16 | pill buttons and toggles |
| `Spacing_Panel` | `Thickness` | 12 | panel padding |
| `FontSize_Title` | `x:Double` | 22 | titles |
| `FontSize_Body` | `x:Double` | 13 | default text |
| `FontSize_Caption` | `x:Double` | 11 | captions, column headers |

**Section 5 — General controls.** Styles defined once here and used everywhere. A view picks a style by adding a class (`Classes="pill"`). Implicit styles apply to every control of that type. Each style uses only section 3 and section 4 keys, through `{DynamicResource}`. Each has `:pointerover`, `:pressed`, `:disabled`, and, where it applies, `:checked` or `:selected` states. The WPF style it replaces is in the last column, so its look can be copied from the WPF file.

| Selector | Look | Used for | WPF style |
| --- | --- | --- | --- |
| `Button.round-large` | circle, `Size_LargeButton`, `Primary` fill, `OnPrimary` icon | play/pause | `LargeRoundButton` |
| `Button.player-control` | transparent, `Size_PlayerControl`, `TextPrimary` icon, `HoverBackground` on hover | previous, stop, next | `PlayerControlButton` |
| `Button.pill` | `Size_PillButton_Height`, `Radius_Pill`, `BorderColor` outline | secondary actions | `PillButtonStyle` |
| `ToggleButton.pill` | as `Button.pill`; checked uses `Primary` fill and `OnPrimary` text | Fundido, Aleatorio | `PillCheckBoxStyle` |
| `Button.icon` | transparent square, `Size_MiniButton`, `TextSecondary` icon | title bar, row actions, playlist toolbar | none |
| `Button.icon.danger` | as `Button.icon`; hover uses `Danger` | close window, delete row | `DeleteButtonRed` usage |
| `Slider.flat` | thin track, `Primary` fill, round thumb | seek, volume | `FlatSlider`, `SliderThumbStyle`, `SliderRepeatButtonStyle` |
| `TextBox.search` | `Radius_Control`, `SearchIcon` on the left, clear button on the right | library search | implicit `TextBox` |
| `ComboBox` (implicit) and `ComboBoxItem` (implicit) | pill with an optional leading icon and an `ExpandMoreIcon` chevron | display picker, settings dropdowns | implicit `ComboBox`, `ComboBoxToggleButton` |
| `TabItem` (implicit) | text only; selected tab shows a 2 px `Primary` underline | library tabs | implicit `TabControl`, `TabItem` |
| `ScrollBar` (implicit) | thin, rounded thumb, no arrows | all lists | `ScrollThumb`, implicit `ScrollBar` |
| `ContextMenu` and `MenuItem` (implicit) | `PanelBackground`, `Radius_Card`, `HoverBackground` on hover | row menus | `ModernContextMenuStyle`, `ModernMenuItemStyle` |
| `ToggleSwitch` (implicit) | `Primary` when on | settings switches | `SwitchCheckBox` |
| `ListBoxItem.playlist` | row with `Radius_Small`; `.current` class uses `Primary` text and a left accent bar | playlist rows | `PlaylistItemStyle` |
| `ListBoxItem.sidebar` | row for library lists | library rows | `SidebarItemStyle` |
| `ListBoxItem.preview` | compact row | dialog lists | `ListPreviewStyle` |
| `ListBoxItem.settings-nav` | icon and text; selected uses `Primary` text and icon | settings sidebar | `SettingsNavButtonStyle` |
| `Border.column-header` and `TextBlock.column-header` | `FontSize_Caption`, `TextPrimary`, bold, bottom `BorderColor` line | playlist columns | implicit `GridViewColumnHeader` |
| `Border.card` | `PanelBackground`, `Radius_Card`, `BorderColor` outline | splash card, settings cards | none |
| `Border.panel` | `PanelBackground`, `Radius_Card`, `Spacing_Panel` padding | library and playlist panels | none |
| `TextBlock.title` | `FontSize_Title`, bold, `TextPrimary` | page and splash titles | none |
| `TextBlock.subtitle` | `FontSize_Body`, `TextSecondary` | page subtitles | none |
| `TextBlock.muted` | `FontSize_Caption`, `TextMuted` | status lines, empty states | none |
| `HyperlinkButton` (implicit) | `Primary` text, underline on hover | links in settings | implicit `Hyperlink` |
| `PathIcon` (implicit) | `Size_Icon` width and height | every icon | none |

**Section 6 — Layout templates.** One `ControlTheme` per skinnable control, keyed `<ControlName>Theme`, for example `x:Key="TransportBarTheme"` with `TargetType="controls:TransportBar"`. This is where a skin moves buttons and panels. Views apply them with `Theme="{DynamicResource TransportBarTheme}"`, so a theme switch re-templates the control without a restart.

### Skinnable controls

A skinnable control is a lookless `TemplatedControl`. It owns no layout. The `ControlTheme` in section 6 decides what it shows and where.

- The classes live in `src/Adoracion.App/Controls/`, one file each, with the GPL header.
- A control has no logic beyond the members listed for it below. It does not reference engines, the database, or Core services.
- The template binds to the inherited `DataContext`, which is an existing view model, by the member names listed below. Those names are the skin contract. Renaming one is a breaking change for user skins and needs a note in `docs/themes.md`.
- A template may leave out any part. The control must not throw when a part is missing, and must not look parts up with a required `e.NameScope.Get`. Use `Find` and allow null.
- Parts that tests or code look for are named `PART_<Name>`.
- Built-in templates set `x:DataType` so bindings are compiled. User themes are loaded at runtime and use reflection bindings, so they need no `x:DataType`.
- `docs/themes.md` (story 27) lists each control, its parts, and its bindable names.

| Control | Story | Data context | Parts | Bindable names |
| --- | --- | --- | --- | --- |
| `SplashCard` | 27a | `SplashViewModel` | `PART_Logo`, `PART_Title`, `PART_Status`, `PART_Progress` | `StatusText`, `IsBusy` |
| `OperatorLayout` | 27b | the operator window | `PART_TitleBarSlot`, `PART_LibrarySlot`, `PART_PlaylistSlot`, `PART_TransportSlot`, `PART_LibraryPreview` | content properties `TitleBarContent`, `LibraryContent`, `PlaylistContent`, `TransportContent`. `IsPreviewExpanded` and `TogglePreviewCommand` on the player |
| `TitleBar` | 27b | `PlayerViewModel` plus the window | `PART_DragArea`, `PART_Logo`, `PART_DisplayPicker`, `PART_Settings`, `PART_Minimize`, `PART_Maximize`, `PART_Close` | see story 27b |
| `TransportBar` | 27b | `PlayerViewModel` | `PART_Seek`, `PART_Preview`, `PART_Previous`, `PART_PlayPause`, `PART_Stop`, `PART_Next`, `PART_Volume`, `PART_Mute`, `PART_MiniPlayer` | see story 27b and story 48 |
| `PlaylistToolbar` | 27b | `PlaylistViewModel` | `PART_Title`, `PART_FileActions`, `PART_Open`, `PART_Save`, `PART_Crossfade`, `PART_Shuffle`, `PART_Clear` | see story 27b |
| `SettingsShell` | 27c | `SettingsViewModel` | `PART_Sidebar`, `PART_Content` | `Pages`, `SelectedPage`, `CurrentPage` |
| `MiniPlayer` | 48 | `PlayerViewModel`, with playlist properties on the control | `PART_Chrome`, `PART_DragArea`, `PART_Preview`, `PART_Count`, `PART_Rows`, `PART_NowPlaying`, `PART_Seek`, `PART_Elapsed`, `PART_Duration`, `PART_Return`, `PART_Previous`, `PART_PlayPause`, `PART_Next`, `PART_Shuffle` | see story 48 |

### Icons

- `Icons.axaml` is a `ResourceDictionary` of `StreamGeometry` resources. It copies the 36 WPF icons with the same key names and the same path data from `https://raw.githubusercontent.com/0r05c0/Adoracion/master/Themes/Icons.xaml`. Each WPF `<PathGeometry x:Key="X" Figures="..."/>` becomes `<StreamGeometry x:Key="X">...</StreamGeometry>` with the same data string.
- Keys: `AppIcon`, `DesktopWindowsIcon`, `ExpandMoreIcon`, `MonitorIcon`, `LayoutIcon`, `SettingsIcon`, `MinimizeIcon`, `MaximizeIcon`, `CloseIcon`, `SkipPreviousIcon`, `PlayArrowIcon`, `StopIcon`, `SkipNextIcon`, `VolumeDownIcon`, `VolumeUpIcon`, `VolumeMuteIcon`, `PauseIcon`, `FolderIcon`, `LanguageIcon`, `PaletteIcon`, `InfoIcon`, `DeleteIcon`, `AddIcon`, `LightModeIcon`, `DarkModeIcon`, `SearchIcon`, `SaveIcon`, `UpdateIcon`, `FolderOpenIcon`, `MusicNoteIcon`, `StarFilledIcon`, `StarOutlineIcon`, `USBIcon`, `ImageIcon`, `QuestionMarkIcon`, `ClapperboardIcon`.
- Story 27c adds `ContrastIcon` for the Apariencia page: a 24 by 24 circle outline with the right half filled, drawn as an original path. Icon data copied from another icon set needs its license in `THIRD-PARTY-NOTICES.md`.
- Story 48 adds `PictureInPictureIcon`, `ReturnArrowIcon`, and `ShuffleIcon` as original paths on that same 24-unit grid. `PictureInPictureIcon` is a large window with a smaller window in the corner. `ReturnArrowIcon` aims down and to the left. `ShuffleIcon` is two crossing arrows.
- Views and templates draw icons with `<PathIcon Data="{DynamicResource PlayArrowIcon}"/>`. A theme may redefine any icon key in its own resources, and the new shape replaces the default everywhere.

### View rules

- Files under `src/Adoracion.App/Views/` contain no hex color literals (`"#..."`), no inline geometry (`Data="M..."` or `Data="m..."`), no `<Style` elements, and no `<*.Styles>` blocks.
- Views reference theme keys with `{DynamicResource Key}`, never `{StaticResource Key}`, so a theme switch applies at once. The only `StaticResource` allowed in a view is a converter whose key ends in `Converter`, registered in `App.axaml`.
- A new visual region is a skinnable control with a `ControlTheme` in section 6 of `DarkTheme.axaml`, not a hand-built layout inside a view.
- Story 27b adds a test that scans `src/Adoracion.App/Views/**/*.axaml` for these patterns and fails with the file name and line.

### User themes

- A user theme is a folder under `<app data>/Adoracion/Themes/`. The app-data root is the one story 5 uses for `settings.db`. The folder holds one `.axaml` file per mode it supports. Each file has the three metadata keys from section 1.
- A user theme file has a `<Styles>` root, like `DarkTheme.axaml`. It contains only what it changes. Anything it leaves out comes from the base.
- Discovery reads metadata as text and does not load XAML. Loading happens only when the theme is applied.
- Loading uses `AvaloniaRuntimeXamlLoader.Load` from the `Avalonia.Markup.Xaml.Loader` package, at the same version as Avalonia. The package is MIT and goes in `THIRD-PARTY-NOTICES.md`.
- A file that fails to parse or load is logged through `ILoggingService`. The base theme stays applied, and an error goes through `IDialogService` with the file name and the parser message.

**Safety.** A theme file is XAML, so it can create any control type in the app and the loaded libraries. The app only loads files from the user's own app-data folder. It never downloads themes. `docs/themes.md` says plainly that a theme should be installed only from a trusted source.

## Tests

- View models and domain types: plain xUnit with fakes. These tests do not start Avalonia.
- Views: `Avalonia.Headless.XUnit` only.
- SQLite adapters: temp files, deleted afterward. Cover the old playlist schema migration.
- Engine adapters: only in stories 13, 14, and 15, against a short checked-in clip, skipped on other operating systems.
- Do not start a media engine outside those adapter tests, open a real file dialog, start `explorer.exe`, or require a second monitor.
- CI runs `dotnet test` on Windows and Ubuntu from story 1 onward.

## Already started

This repo already has the solution split, dependency injection, `ILoggingService`, `IPlaybackService` / `PlaybackService`, `PlayerViewModel`, a basic main window, and stubs for `MediaWindow`, `VLCViewer`, and `ImageViewer`. `FilePickerService` already uses Avalonia `StorageProvider`.

These leaks are still open and are closed by the stories below:

- `PlaybackService` exposes `MediaPlayer` and `LibVLC`, and forces `--vout=direct3d11`.
- Dependency injection registers the concrete `PlaybackService`.
- `VLCViewer.Initialize` takes a `MediaPlayer`.
- `PlayerViewModel` calls `Avalonia.Threading.Dispatcher`.
- Playback tests call LibVLC directly.
- `Adoracion.App.csproj` references `VideoLAN.LibVLC.Windows.GPL` under `TargetFramework.EndsWith('-windows')`. That is never true on `net10.0`, so the package is not referenced today. Story 15 replaces it.

```mermaid
flowchart TD
  harness[TestHarness]
  videoPort[VideoPort]
  dbPort[DatabasePort]
  model[MediaModel]
  library[LibraryScan]
  favorites[Favorites]
  playlistDb[PlaylistStore]
  session[PlaylistSession]
  transport[TransportViewModel]
  mfEngine[MediaFoundationEngine]
  gstEngine[GStreamerEngine]
  engineChoice[EngineSelectionAndLibVLC]
  shell[OperatorShell]
  harness --> videoPort
  harness --> dbPort
  videoPort --> transport
  videoPort --> mfEngine
  mfEngine --> gstEngine
  mfEngine --> engineChoice
  gstEngine --> engineChoice
  model --> library
  dbPort --> favorites
  dbPort --> playlistDb
  library --> session
  playlistDb --> session
  session --> transport
  transport --> shell
  engineChoice --> shell
  fileReveal[FileReveal]
  drives[DriveSource]
  displays[DisplayLayout]
  shell --> fileReveal
  shell --> drives
  shell --> displays
  packages[WinAndLinuxPackages]
  flatpak[LinuxFlatpak]
  shell --> packages
  packages --> flatpak
```

## Story 1 — Test harness, CI, and license

**Branch:** `story/1-test-harness`  
**Depends on:** none

**User story:** As a developer, I want a test harness, CI on Windows and Linux, and a license so that every later pull request is tested on both operating systems and covered by the license.

**Description:** Add `Avalonia.Headless.XUnit` to the UI test project for view tests only. View-model tests stay plain xUnit and do not start Avalonia. Add `FakePlaybackService` and temp-directory helpers. Store fakes are not part of this story. Each store fake lands with its port in stories 5, 8, and 9. Do not add `Microsoft.Maui.Essentials`.

Add a GitHub Actions workflow that runs `dotnet test` on `windows-latest` and `ubuntu-latest` for every pull request. A Windows API in shared code then fails on Ubuntu from the first story.

Add `LICENSE` (GPL v3 text) at the repository root and state "GPL-3.0-or-later" in the README. Add `THIRD-PARTY-NOTICES.md` at the root with the libraries in the License section above that the solution references today.

**WPF sources:** none. This story exists so the WPF behavior can be ported under test.

**Avalonia destination:** `tests/Adoracion.UITests`, `tests/Adoracion.Core.Tests`, shared fakes under the test projects, `.github/workflows/test.yml`, `LICENSE`, `THIRD-PARTY-NOTICES.md`.

**Acceptance criteria:**

- A headless smoke test builds a window without a desktop session.
- `FakePlaybackService` records calls and does not reference Avalonia or an engine.
- Temp directories are deleted when the test ends.
- The workflow is red when `dotnet test` fails on either runner.
- Every `PackageReference` in the App, Core, and Infrastructure projects appears in `THIRD-PARTY-NOTICES.md`.

**Required tests:**

- Headless: application builder starts and a window can be created.
- Plain xUnit: fake playback records play, pause, stop, volume, and seek.
- Temp-directory helper removes the folder after the test.
- Notices test: `LICENSE` and `THIRD-PARTY-NOTICES.md` exist, and the test reads the shipped csproj files and fails when a package is missing from the notices.
- The workflow itself: both runners execute `dotnet test`.

## Story 2 — Video port

**Branch:** `story/2-video-port`  
**Depends on:** 1

**User story:** As a developer, I want playback behind `IPlaybackService` so that engines can be added or replaced without editing view models.

**Description:** Close the LibVLC leak. `IPlaybackService` is the only playback type outside the LibVLC adapter and `VLCViewer`. Stop registering the concrete `PlaybackService` for the UI to fetch. Drop shared `--vout=direct3d11`. Platform video output stays inside the LibVLC adapter. The port is shaped so the native engines in stories 13 and 14 can implement it without changes. `VLCViewer` is an interim view until story 15 replaces it with `VideoSurface`.

**WPF sources:** `Services/PlaybackService.cs`

**Avalonia destination:** `src/Adoracion.Core/Interfaces/IPlaybackService.cs`, `src/Adoracion.Infrastructure/Services/PlaybackService.cs`, `src/Adoracion.Infrastructure/DependencyInjection/ServiceCollectionExtensions.cs`, `src/Adoracion.App/Views/VLCViewer.axaml.cs`

**Acceptance criteria:**

- Core and view models do not reference `LibVLCSharp`.
- `VLCViewer` is the only view that sets `VideoView.MediaPlayer`.
- The composition root wires the adapter. Callers ask for `IPlaybackService`.

**Required tests:**

- `FakePlaybackService` covers play, pause, stop, volume, and time without starting an engine.
- Architecture test: the referenced assemblies of `Adoracion.Core` do not include `LibVLCSharp`, `Avalonia`, or `Microsoft.Data.Sqlite`. Stories 13 and 14 extend the list with their engine assemblies.

## Story 3 — Media model

**Branch:** `story/3-media-model`  
**Depends on:** 1

**User story:** As an operator, I want each file classified as image, audio, or video so that the app can show the right output.

**Description:** Port `MediaType`, `MediaFile`, and extension classification. Image: `.jpg`, `.jpeg`, `.png`, `.bmp`, `.gif`. Audio: `.mp3`, `.wav`, `.m4a`, `.flac`, `.ogg`, `.wma`, `.aac`. Video: `.mp4`, `.avi`, `.mkv`, `.wmv`, `.webm`, `.flv`, `.mov`. Empty and unknown extensions are `Unknown`.

**WPF sources:** `Models/MediaFile.cs`, `Helpers/MediaHelper.cs`

**Avalonia destination:** `src/Adoracion.Core` entities. No UI.

**Acceptance criteria:**

- Classification depends only on the extension.
- `MediaFile` can represent path, name, duration text, favorite, missing, and now-playing.

**Required tests:**

- One case per known extension, plus null, empty, and an unknown extension.
- Image, audio, and video helpers match `DetermineMediaType`.

## Story 4 — Sorting and time text

**Branch:** `story/4-sort-and-time`  
**Depends on:** 1

**User story:** As an operator, I want hymn names in natural order and times shown as `mm:ss` or `hh:mm:ss`.

**Description:** Port natural string comparison and the transport time format. These are concrete types. Do not add interfaces.

**WPF sources:** `Helpers/NaturalStringComparer.cs`, `FormatTime` in `Main.xaml.cs`

**Avalonia destination:** `src/Adoracion.Core`

**Acceptance criteria:**

- `track2` sorts before `track10`.
- Negative milliseconds format as `00:00`. An hour or more uses `hh:mm:ss`.

**Required tests:**

- Natural order: digits versus plain text, leading zeros, mixed case.
- Time format: 0, 59 seconds, 61 seconds, one hour, negative input.

## Story 5 — Database port and settings

**Branch:** `story/5-settings-store`  
**Depends on:** 1

**User story:** As an operator, I want my settings to survive a restart, including inside Flatpak where the install folder is read-only.

**Description:** `ISettingsStore` in Core, its in-memory fake in the test projects, and a SQLite adapter. Keys include language, logging, crossfade, media engine, theme name, theme mode, selected screen, overlay appearance keys, and the extra media-folder list. Import `UserSettings.json` once when the database has no row for that key. Database files go in the OS app-data directory, not the install directory and not the Music folder. If an old `settings.db` exists beside the executable and the app-data file does not, copy it once. Story 40 deletes that file after the copy, and deletes `UserSettings.json` after a finished import.

**WPF sources:** `Services/AppSettingsService.cs`, `Services/SettingsRepository.cs`, `UserSettings.json`, `Helpers/AppearanceSettings.cs`

**Avalonia destination:** `src/Adoracion.Core/Interfaces/ISettingsStore.cs`, SQLite adapter in `src/Adoracion.Infrastructure`

**Acceptance criteria:**

- Get returns the default when the key is missing.
- Set then get returns the new value after reopening the file.
- A second database engine would be a new class, not a change to callers.
- The file path is under app data.

**Required tests:**

- In-memory fake: set, get, default, and change notification.
- SQLite integration: temp file, round-trip, one-time JSON import, and a one-time copy from a fake "beside the exe" `settings.db`. Delete the temp files.

## Story 6 — Localization

**Branch:** `story/6-localization`  
**Depends on:** 5

**User story:** As an operator, I want the interface in my language, with a fallback string when a key is missing.

**Description:** Load `resources/Languages.json`. `GetString` returns the translation or the provided fallback. Changing language updates listeners and persists the code through `ISettingsStore`.

**WPF sources:** `Services/LocalizationService.cs`, `resources/Languages.json`, `Converters/TranslationConverter.cs`, `Helpers/TranslationHelper.cs`

**Avalonia destination:** Core port plus an Infrastructure or App loader for the JSON file. The view model does not parse the file itself.

**Acceptance criteria:**

- A missing key returns the fallback, not an exception.
- The saved language is the one loaded on the next start.

**Required tests:**

- Known key, missing key, empty catalog, and language change persisted through the settings fake.

## Story 7 — Library scan

**Branch:** `story/7-library-scan`  
**Depends on:** 3, 5

**User story:** As an operator, I want a hymns folder I can find and drop files into, plus any extra folders I add later.

**Description:** Scan the default hymns folder and extra folders from settings. Filter by the extensions from story 3. Cache results and invalidate the cache. Use `System.IO` only. Compare paths through one comparer. No `explorer.exe` and no database.

The default folder is `Adoracion` under the user's Music directory, created on first launch with the placeholder file. A writable legacy `Hymns` folder next to the executable is kept when it already contains files. Otherwise it is not used. Tests inject a temp music root and do not touch the real Music folder.

**WPF sources:** `Services/FileService.cs`, `Hymns/add_media_here.txt`

**Avalonia destination:** a library scanner in Core or Infrastructure that takes the root path from a small path provider. The path provider is the only type that knows Music versus the legacy folder.

**Acceptance criteria:**

- Hidden and system files are skipped.
- Inaccessible directories do not throw out of the scanner.
- The placeholder is created only when the new Music folder is created.
- A legacy folder with files wins. A legacy folder that is missing or not writable does not.

**Required tests:**

- Temp directory with mixed extensions, subfolders, and an empty folder.
- Cache hit, then invalidate, then a new file appears.
- Legacy folder with a file is selected. An empty or unwritable legacy folder falls through to the Music path. The test uses a fake writability check.

## Story 8 — Favorites

**Branch:** `story/8-favorites`  
**Depends on:** 5

**User story:** As an operator, I want to mark tracks as favorites and have that list survive a restart.

**Description:** `IFavoriteStore`, its fake, and a SQLite adapter. `favorites.db` is created in the same app-data directory as story 5. It is not next to the executable and not inside the hymns folder. If an old `favorites.db` already exists beside the executable and the app-data file does not, copy it once. Story 40 deletes that file after the copy. Add, remove, and lookup are case-insensitive.

**WPF sources:** `Services/FavoritesService.cs`

**Avalonia destination:** `src/Adoracion.Core/Interfaces/IFavoriteStore.cs`, SQLite adapter beside the settings adapter.

**Acceptance criteria:**

- Adding the same path twice keeps a single row.
- `C:\Track.mp3` and `c:\track.mp3` are the same favorite on Windows. The comparer is the one from story 7.
- The live database path is under app data.

**Required tests:**

- Fake store: add, remove, duplicate add, empty path.
- SQLite integration: temp app-data directory, case-insensitive round-trip, and a one-time copy from a fake "beside the exe" file.

## Story 9 — Playlist database

**Branch:** `story/9-playlist-database`  
**Depends on:** 3, 5, 8

**User story:** As an operator, I want to save a named playlist and open it later in the same order.

**Description:** `IPlaylistStore`, its fake, and a SQLite adapter. Save replaces items. List names. Load in `SortOrder`. Delete. Exists. Migrate the old schema that keyed items by playlist name to the schema that keys them by playlist id. The database file lives in app data, same as story 5. If an old `playlists.db` exists beside the executable and the app-data file does not, copy it once, then migrate it. Story 40 deletes that file after the copy.

**WPF sources:** `Services/PlaylistService.cs`

**Avalonia destination:** `src/Adoracion.Core/Interfaces/IPlaylistStore.cs`, SQLite adapter in Infrastructure.

**Acceptance criteria:**

- Saving a name that already exists replaces its items and keeps the name.
- Delete removes the playlist and its items.
- An old name-keyed database still loads after migration.

**Required tests:**

- Fake store for save, list, order, delete, and exists.
- SQLite integration on a temp file: order, replace, delete cascade, migration from a fixture of the old tables, and a one-time copy from a fake "beside the exe" `playlists.db`.

## Story 10 — Playlist session

**Branch:** `story/10-playlist-session`  
**Depends on:** 3, 9

**User story:** As an operator, I want to reorder the current playlist, skip tracks, and shuffle without writing SQL.

**Description:** In-memory session: insert, remove, clear, reorder, now-playing, next, previous, shuffle, and a missing-file flag. No SQL. Persistence is story 9. The session calls the store only when a later story asks it to save. Story 37 replaces the Next-wrap rule and the per-skip shuffle rule below. This story stays as the history of the session type.

The navigation rules match WPF and are documented on the type:

- The Next command wraps from the last item to the first.
- End of track at the last item stops. It does not wrap.
- The Previous command wraps from the first item to the last.
- Shuffle picks an index other than the current one when another item exists.

**WPF sources:** playlist handlers in `Main.xaml.cs` (`MoveToNext`, `MoveToPrevious`, `GetNextShuffleIndex`, `RemovePlaylistItem_Click`, `ClearPlaylist_Click`)

**Avalonia destination:** `src/Adoracion.Core` playlist session type.

**Acceptance criteria:**

- Next, end of track, and Previous follow the rules above.
- Shuffle does not return the current index when another item exists.
- Remove renumbers indexes. Clear leaves an empty session.

**Required tests:**

- Insert, remove, reorder, empty session, single item, and missing flag.
- Next at the last item wraps. End of track at the last item stops. Previous at the first item wraps.
- Shuffle with a fixed random source never returns the current index.

## Story 11 — Hotkeys

**Branch:** `story/11-hotkeys`  
**Depends on:** 1

**User story:** As an operator, I want the same keyboard shortcuts as the WPF app.

**Description:** A pure map from key plus modifiers to an action. No window yet. Actions: play/pause (Space), stop or clear search (Esc), focus library search (Ctrl+F), save playlist (Ctrl+S), open playlist (Ctrl+O), volume up (Up), volume down (Down), seek back 5 seconds (Left), seek forward 5 seconds (Right).

**WPF sources:** `Window_PreviewKeyDown` in `Main.xaml.cs`, shortcut table in `README.md`

**Avalonia destination:** `src/Adoracion.Core` hotkey map.

**Acceptance criteria:**

- Unlisted keys return no action.
- The map does not reference Avalonia key enums. Translate at the view.

**Required tests:**

- Each shortcut, a key without the modifier, and an unknown key.

## Story 12 — Transport view model

**Branch:** `story/12-transport-viewmodel`  
**Depends on:** 2, 4, 11

**User story:** As an operator, I want play, pause, stop, seek, and volume on the control surface.

**Description:** Finish the transport against `IPlaybackService`: play, pause, stop, seek, volume, and end-of-track. Remove `Avalonia.Threading` from `PlayerViewModel`. Marshal timer updates through a scheduler the tests can fake. Replace the LibVLC-coupled cases in `tests/Adoracion.Core.Tests/PlaybackServiceTests.cs`.

**WPF sources:** `PlayPauseButton_Click`, `StopButton_Click`, `VolumeSlider_ValueChanged`, `ProgressSlider_*`, `UpdateTimer_Tick` in `Main.xaml.cs`

**Avalonia destination:** `src/Adoracion.App/ViewModels/PlayerViewModel.cs`

**Acceptance criteria:**

- The view model does not need Avalonia types. A scheduler interface lives where the view model can use it without referencing Avalonia.
- End of track raises a single signal the session can use later.
- Volume stays in the range the playback port accepts.

**Required tests:**

- Plain xUnit with `FakePlaybackService` and a fake scheduler: play, pause, stop, seek, volume, time text, and end-of-track. The test does not start Avalonia or an engine.

## Story 13 — Windows native engine

**Branch:** `story/13-windows-engine`  
**Depends on:** 2

**User story:** As a Windows operator, I want audio and video to play without installing anything extra.

**Description:** A Media Foundation adapter for `IPlaybackService` through Vortice.MediaFoundation P/Invoke, guarded by `OperatingSystem.IsWindows()`. Add the Core `VideoFrame` type (width, height, stride, BGRA bytes). The adapter delivers decoded frames as `VideoFrame` and reports the extensions it supports. Media Foundation does not play `.webm`, `.flv`, and some `.mkv` files, so those are not in its list. Do not use the WinRT `MediaPlayer`. Add Vortice.MediaFoundation to `THIRD-PARTY-NOTICES.md`.

**WPF sources:** `Services/PlaybackService.cs` for the behavior the port must match.

**Avalonia destination:** Media Foundation adapter in `src/Adoracion.Infrastructure`, `VideoFrame` in `src/Adoracion.Core`, a short H.264/AAC sample clip under `tests/`.

**Acceptance criteria:**

- The adapter implements `IPlaybackService` without changes to the port.
- No Media Foundation or Vortice type is visible outside the adapter.
- The supported-extension list excludes `.webm` and `.flv`.

**Required tests:**

- Adapter test on the Windows runner with the sample clip: play, pause, seek, duration, end of stream, and at least one `VideoFrame` with the clip's size. Skipped on other operating systems.
- Architecture test from story 2 also forbids Vortice in Core.

## Story 14 — Linux native engine

**Branch:** `story/14-linux-engine`  
**Depends on:** 2, 13

**User story:** As a Linux operator, I want audio and video to play through the GStreamer my desktop already has.

**Description:** A GStreamer adapter for `IPlaybackService`: `playbin` with an `appsink` that outputs BGRA `VideoFrame`s. Bindings or thin P/Invoke to `libgstreamer-1.0`, guarded by `OperatingSystem.IsLinux()`. The adapter reports its supported extensions. A missing GStreamer plugin for a file reports an error through the port. It does not hang.

**WPF sources:** none. Behavior matches story 13.

**Avalonia destination:** GStreamer adapter in `src/Adoracion.Infrastructure`.

**Acceptance criteria:**

- The adapter implements `IPlaybackService` without changes to the port.
- No GStreamer type is visible outside the adapter.
- A missing plugin surfaces as an error, not a silent stall.

**Required tests:**

- The same adapter test as story 13 on the Ubuntu runner, with `gstreamer1.0-plugins-good` and `gstreamer1.0-libav` installed in CI. Skipped on other operating systems.
- Architecture test from story 2 also forbids the GStreamer binding in Core.

## Story 15 — Engine selection and LibVLC option

**Branch:** `story/15-engine-selection`  
**Depends on:** 5, 13, 14

**User story:** As an operator, I want the native engine by default and the option to use LibVLC for files the native engine cannot play.

**Description:**

- An `Engine` setting through `ISettingsStore`: `Native` (default) or `LibVLC`.
- Availability detection behind a small port so tests can fake it. Windows: `libvlc.dll` and `libvlccore.dll` inside the `libvlc/` folder next to the app. Linux: the system libvlc. Flatpak (`FLATPAK_ID` is set): LibVLC is not available.
- Port the existing LibVLC adapter to video callbacks that produce `VideoFrame`. Remove `VideoView` and `VLCViewer`. Add the Avalonia `VideoSurface` control that paints `VideoFrame`s from any engine.
- Replace `VideoLAN.LibVLC.Windows.GPL` with `VideoLAN.LibVLC.Windows` (LGPL), conditioned on the `win-x64` runtime identifier, copied to `libvlc/`. Keep only the plugins the app needs (codecs, demuxers, audio output, video callbacks) through the package's include and exclude lists. Linux builds carry no Windows DLLs.
- A file whose extension the active engine does not support shows a message that suggests LibVLC.
- If the saved engine is LibVLC and LibVLC is missing at startup, fall back to Native and keep the saved choice.
- Add `docs/media-engines.md`:
  - Windows: rerun the installer and tick "LibVLC engine", or use the portable zip.
  - Linux: install libvlc (`apt install vlc libvlc-dev`, plus the dnf and pacman equivalents), and the GStreamer plugin packages for a plain build (`good`, `bad`, `ugly`, `libav`).
  - Flatpak: LibVLC is not available.
- Update `THIRD-PARTY-NOTICES.md` for LibVLCSharp, libvlc, and GStreamer.

**WPF sources:** `Services/PlaybackService.cs`, `VLCViewer` usage in `MediaScreen.xaml.cs`

**Avalonia destination:** engine selector and detection in Core and Infrastructure, `VideoSurface` in `src/Adoracion.App/Controls`, `src/Adoracion.App/Adoracion.App.csproj`, `docs/media-engines.md`.

**Acceptance criteria:**

- Only engine adapters reference LibVLCSharp, Vortice, or GStreamer. No view does.
- The LibVLC option is offered only when detection finds it.
- A missing LibVLC at startup falls back to Native.
- A `linux-x64` publish contains no `libvlc/` folder.

**Required tests:**

- Fake detection: native only, LibVLC found, LibVLC inside Flatpak, and saved LibVLC missing at startup falls back to Native.
- Unsupported extension routes to the "try LibVLC" message.
- Headless: `VideoSurface` paints fake frames and resizes when the frame size changes.
- LibVLC adapter test with the sample clip, skipped when LibVLC is not available on the runner.

## Story 16 — Crossfade

**Branch:** `story/16-crossfade`  
**Depends on:** 5, 12

**User story:** As an operator, I want the next track to fade in when crossfade is on, and to start immediately when it is off.

**Description:** Volume ramp on the playback port, gated by the crossfade setting. The state machine calls `SetVolume`. It does not subscribe to engine events.

**WPF sources:** `HandleCrossfadeTransition`, `RampVolumeAsync`, `CrossfadeToggle_Changed` in `Main.xaml.cs`

**Avalonia destination:** Core state machine, used by the transport view model.

**Acceptance criteria:**

- Crossfade off starts the next item at the current volume.
- Crossfade on ramps from the current volume toward the target in ordered steps.
- Cancelling a ramp restores the target volume.

**Required tests:**

- Fake playback clock: ramp steps, disabled setting, and cancel restores the target volume.

## Story 17 — Duration probe

**Branch:** `story/17-duration-probe`  
**Depends on:** 2, 3, 4, 13, 14

**User story:** As an operator, I want each audio and video row to show its length.

**Description:** Async duration through a metadata port or `IPlaybackService`, then formatted with story 4 onto `MediaFile`. Images have no duration probe. Each engine adapter implements the probe. The view model does not parse engine media.

**WPF sources:** `ParseDurationAsync`, `QueueDurationParse` in `Main.xaml.cs`

**Avalonia destination:** Core port, implementation inside each engine adapter.

**Acceptance criteria:**

- A missing file sets the missing flag and does not throw to the caller.
- Duration text uses the story 4 format.

**Required tests:**

- Fake probe: known duration, failure, and image skipped.
- No engine started.

## Story 18 — Dialog service

**Branch:** `story/18-dialog-service`  
**Depends on:** 1

**User story:** As an operator, I want confirm and error messages that do not depend on a WPF message box.

**Description:** Port the results of the modern message box: confirm, alert, and error. The view model asks an `IDialogService`. The Avalonia window is the adapter.

**WPF sources:** `ModernMessageBox.xaml`, `ModernMessageBox.xaml.cs`

**Avalonia destination:** App service interface plus a view. View models depend on the interface.

**Acceptance criteria:**

- Confirm can return accept or cancel.
- The service does not throw if the user closes the window.

**Required tests:**

- Fake dialog returns accept, cancel, and dismiss.
- Headless test opens the dialog view and checks the default button text.

## Story 19 — Operator shell

**Branch:** `story/19-operator-shell`  
**Depends on:** 12, 15

**User story:** As an operator, I want one window with a library, a playlist, and transport controls.

**Description:** Replace the single-file player layout with three regions. Regions can be empty placeholders until stories 20 and 22. The transport from story 12 stays bound. Video preview uses `VideoSurface` from story 15.

**WPF sources:** `Main.xaml` layout

**Avalonia destination:** `src/Adoracion.App/Views/MainWindow.axaml` and its view model.

**Acceptance criteria:**

- Library, playlist, and transport are separate named regions.
- The window still plays through the transport view model.

**Required tests:**

- Headless: the three regions exist, and the play command is bound.

## Story 20 — Library browser

**Branch:** `story/20-library-browser`  
**Depends on:** 7, 8, 18, 19

**User story:** As an operator, I want to search the library, mark favorites, open folder tabs, play a file, and open the hymns folder.

**Description:** Tabs, search, add, play, remove, open the default hymns folder from story 7, and reveal a file in the file manager through `IFileReveal`. Explorer on Windows. `xdg-open` on Linux. Tests fake the reveal call and do not start a process.

- A favorites toggle on each row and a favorites tab, through `IFavoriteStore` from story 8.
- Folder tabs: the add-tab button opens a tab for one of the configured folders.

**WPF sources:** library handlers in `Main.xaml.cs` (`ApplyLibraryFilter`, `LibraryPlayButton_Click`, `OpenHymnsFolder_Click`, `OpenInExplorer_Click`, `ToggleFavorite_Click`, `AddTabButton_Click`)

**Avalonia destination:** library view model and view in `Adoracion.App`. `IFileReveal` in the App layer.

**Acceptance criteria:**

- Search filters the current tab and clears back to the full list.
- Reveal asks for the file when the path is a file, and for the folder when the path is a directory.
- Open hymns folder uses the resolved default path from story 7.
- Toggling a favorite updates the row and the favorites tab, and persists through the store.
- The add-tab button opens a folder tab, and a folder already open is not added twice.

**Required tests:**

- Filter, empty filter, play command, and reveal request with a fake revealer.
- Favorite toggle on and off with the fake store, and the favorites tab content.
- Add tab, duplicate tab refused, and close tab.
- Headless: the search box, the favorites tab, and the open-folder button exist.

## Story 21 — Removable drives

**Branch:** `story/21-removable-drives`  
**Depends on:** 20

**User story:** As an operator, I want a USB tab that lists external volumes and goes empty when the stick is gone.

**Description:** Tab behavior in Core from a drive list: exclude the system volume, clear a selection that disappeared, show an empty state. `IDriveSource` adapters encode Windows and Linux rules separately. Windows: removable disks and non-system fixed disks. Linux: mounts under `/media` and `/run/media`, not every fixed mount. Do not copy the WPF "any fixed disk except `C:\`" rule into Core. The first runtime adapter may poll. It must not use `WM_DEVICECHANGE` in shared code. macOS volume rules are not implemented here.

**WPF sources:** `Services/DriveService.cs`

**Avalonia destination:** Core drive rules, Windows and Linux adapters in Infrastructure or App.

**Acceptance criteria:**

- A removed selected drive becomes no selection.
- Zero drives shows the empty state and does not throw.
- Linux sample mounts of `/` are not external.

**Required tests:**

- Fake snapshots: system volume excluded, selection cleared, empty list.
- Windows sample snapshots and Linux sample snapshots, with no live USB.

## Story 22 — Playlist panel

**Branch:** `story/22-playlist-panel`  
**Depends on:** 10, 19

**User story:** As an operator, I want to reorder the playlist by dragging, remove a row, and see which item is playing.

**Description:** Double-click plays. Drag and drop reorders. Remove and clear call the session. The current item is highlighted.

**WPF sources:** `PlaylistView_*`, `RemovePlaylistItem_Click`, `ClearPlaylist_Click` in `Main.xaml.cs`

**Avalonia destination:** playlist view and view model.

**Acceptance criteria:**

- Dropping a row calls the session reorder with the new index.
- Clear asks for confirmation through the dialog port from story 18 when the session is not empty.

**Required tests:**

- View model: double-click, reorder, remove, clear, and current-item flag, using the session from story 10.
- Headless: the list shows the bound titles.

## Story 23 — Save and open playlists

**Branch:** `story/23-playlist-dialogs`  
**Depends on:** 9, 10, 18, 22

**User story:** As an operator, I want to name a playlist, open a saved one, and delete one I no longer use.

**Description:** Dialog view model over `IPlaylistStore`. Save, open, and delete. Ctrl+S and Ctrl+O from story 11 invoke these commands.

**WPF sources:** `SaveOpenPlaylistWindow.xaml`, `SaveOpenPlaylistWindow.cs`

**Avalonia destination:** dialog view and view model in `Adoracion.App`.

**Acceptance criteria:**

- Saving over an existing name asks for confirmation.
- Open loads items in stored order into the session.
- Delete removes the name from the list.

**Required tests:**

- View model with the fake store and fake dialog: save new, overwrite confirm and cancel, open order, delete.

## Story 24 — Audience output

**Branch:** `story/24-audience-output`  
**Depends on:** 3, 12, 15

**User story:** As an operator, I want still images on the audience window to fade instead of popping, and videos to play on the audience window.

**Description:** Fade between still images on the audience window. Videos play on the audience window through `VideoSurface` from story 15, fed by the active engine. The audience view model tracks idle, image showing, image fading, and video playing. It does not reference an engine.

**WPF sources:** `TransitionToImage`, `FadeOutBothImages`, `ShowPlaylistImage`, and the video output in `MediaScreen.xaml.cs`

**Avalonia destination:** `src/Adoracion.App/Views/MediaWindow.axaml`, `src/Adoracion.App/Views/ImageViewer.axaml`, and an audience view model.

**Acceptance criteria:**

- An image path shows the image state. A video path shows the video state on `VideoSurface`.
- A missing image sets the missing flag and returns to idle.
- Stopping video returns to idle.

**Required tests:**

- View model: image, video, missing file, fade started then completed, video stopped returns to idle.
- Headless: the image control is visible only in the image state, and `VideoSurface` only in the video state.

## Story 25 — Projector placement

**Branch:** `story/25-projector-placement`  
**Depends on:** 5, 19, 24

**User story:** As an operator, I want the audience window on the projector and the control window on the other display.

**Description:** `IDisplayLayout` over Avalonia `TopLevel.Screens`. Records include id, bounds, work area, primary, and scale. Call `RequestScreenDetails` before trusting names. Handle one monitor, two monitors, and a saved audience screen that is missing. Subscribe to `Changed`. Placement uses Avalonia coordinates. No WinForms and no `HWND`.

- Moving the operator window to the screen opposite the audience screen.
- The operator window's custom maximize fills the work area of its current screen, not the full bounds.

**WPF sources:** `Services/ScreenService.cs`, `Models/ScreenInfo.cs`, `MoveToOppositeScreen` and the custom maximize in `Main.xaml.cs`

**Avalonia destination:** Core display records and selection rules. Avalonia adapter in the App layer.

**Acceptance criteria:**

- One screen: audience and operator share it.
- Two screens: the audience uses `SelectedScreen` when that id exists. Otherwise it uses the non-primary screen.
- A display change re-runs selection.
- With two screens, the operator window lands on the screen that is not the audience screen.
- Maximize uses the work area.

**Required tests:**

- Fake lists: one screen, two screens, saved id missing, primary marked. No real monitor required.
- Opposite-screen target with two screens and with one screen.
- Maximize rectangle equals the work area of the current screen, with a taskbar-sized gap in the fake.

## Story 26 — Audience overlay

**Branch:** `story/26-audience-overlay`  
**Depends on:** 5, 11, 24

**User story:** As an operator, I want scripture text and a background image on the idle audience window, and controls on the audience window when I need them.

**Description:** Apply appearance keys: position, font size, text color, alpha, shadow, border, background enabled, and background path. Invalid numbers fall back to the WPF defaults in `AppearanceSettings`.

- Overlay controls appear when the mouse moves over the audience window and hide after a timeout.
- A play/pause button on the overlay calls the transport.
- Audience-window keys use the hotkey map from story 11.

**WPF sources:** `Helpers/AppearanceSettings.cs`, overlay, mouse-move, and key handlers in `MediaScreen.xaml.cs`

**Avalonia destination:** audience window view model.

**Acceptance criteria:**

- Idle shows the background only when the setting is on and the file exists.
- Text uses the saved string, or the fallback verse when the setting is empty.
- Mouse move shows the controls, and the timeout hides them.
- The play/pause button and audience keys reach the transport.

**Required tests:**

- Parse each key, including a bad number.
- View model: background on, background missing, text position.
- Fake scheduler: controls shown on mouse move and hidden after the timeout.
- Play/pause overlay command and one audience key reach the fake transport.

## Story 27a — Splash screen

**Branch:** `story/27a-splash-layout`  
**Depends on:** 1, 6

**User story:** As an operator, I want a short branded splash that tells me the app is starting.

**Description:** This story creates the theme folder and the first skinnable control. Read "Themes and skins" above before starting. It is the contract for this story.

Theme files:

- Create `src/Adoracion.App/Themes/` with `Icons.axaml` and `DarkTheme.axaml`, and load both from `App.axaml` in the order in "Load order". `FluentTheme` stays first.
- `Icons.axaml`: all 36 icons from "Icons", converted to `StreamGeometry`.
- `DarkTheme.axaml`: sections 1, 2, 3, and 4 complete, with every key and value from the tables. Section 5 gets only the styles the splash uses: `Border.card`, `TextBlock.title`, `TextBlock.muted`, and implicit `PathIcon`. Section 6 gets `SplashCardTheme`. Leave the banners for the rest of sections 5 and 6 in place with a comment that later stories fill them.

Splash:

- `SplashViewModel` in `src/Adoracion.App/ViewModels/`. Properties `StatusText` (string) and `IsBusy` (bool, true by default). Method `SetStatus(string key)` looks the key up through the localization service from story 6 and falls back to the key's default text when it is missing. No Avalonia types and no startup logic.
- Status keys, copied with their English and Spanish text from the WPF `resources/Languages.json` (`https://raw.githubusercontent.com/0r05c0/Adoracion/master/resources/Languages.json`) into this repo's `resources/Languages.json`: `Splash_InitUI` ("Inicializando interfaz..."), `Splash_Hymns` ("Cargando archivos de himnos..."), `Splash_Visualizer` ("Preparando visualizador...").
- `SplashCard` skinnable control in `src/Adoracion.App/Controls/SplashCard.cs`. Its template in `SplashCardTheme` draws, top to bottom and centered: `PART_Logo` (a `PathIcon` with `AppIcon`, 72 px, `Primary`), `PART_Title` (`TextBlock.title` "Adoracion" in `Primary`), `PART_Status` (`TextBlock.muted` bound to `StatusText`), and `PART_Progress` (an indeterminate `ProgressBar` bound to `IsBusy`, `Primary` fill, `BorderColor` track). The card is a `Border.card` with a 2 px `Primary` border and `Radius_Card` corners.
- `SplashWindow` in `src/Adoracion.App/Views/`: borderless (`SystemDecorations="None"`), transparent background, 480 by 300, centered on the primary screen, not in the taskbar, not resizable. Its only content is a `SplashCard` with `Theme="{DynamicResource SplashCardTheme}"`. The window is not shown at startup yet. Story 32 shows it.

**Reference:** the target layout from the WPF app. Match the structure, not the exact pixels.

![Splash reference](reference/splash.png)

**WPF sources:** `SplashScreenWindow.xaml`, `Themes/Icons.xaml`, sections 1 to 3 of `Themes/DarkTheme.xaml`

**Avalonia destination:** `src/Adoracion.App/Themes/`, `src/Adoracion.App/Controls/SplashCard.cs`, `src/Adoracion.App/Views/SplashWindow.axaml`, `src/Adoracion.App/ViewModels/SplashViewModel.cs`.

**Acceptance criteria:**

- `DarkTheme.axaml` reads top to bottom as the six sections, each with its banner and its one-line author hint.
- Every key in the section 1 to 4 tables resolves from `Application.Current` after startup.
- All 36 icon keys resolve to a `Geometry`.
- The splash shows the logo, title, status line, and progress bar from the theme, with no colors or sizes written in `SplashWindow.axaml`.
- A missing status key shows the fallback text and does not throw.

**Required tests:**

- View model: `SetStatus` with a known key, with a missing key, and `IsBusy` defaults to true. Uses a fake localization source.
- Headless: every section 1 to 4 key and every icon key resolves from the application resources. The test keeps the key list as a string array, so a missing key fails with its name.
- Headless: a palette override (a `Styles` added after `DarkTheme.axaml` that sets `Palette_Primary` to `#FF0000`) changes the `Primary` brush color. If this fails because brush resources do not follow `DynamicResource`, switch section 3 to literal colors as "Themes and skins" describes, and change this test to check that overriding `Primary` itself works.
- Headless: `SplashWindow` constructs, and `PART_Logo`, `PART_Title`, `PART_Status`, and `PART_Progress` exist in the `SplashCard` template.

## Story 27b — Player layout

**Branch:** `story/27b-player-layout`  
**Depends on:** 16, 19, 20, 21, 22, 25, 27a

**User story:** As an operator, I want the operator window to look like the WPF player I already know.

**Description:** Rebuild the operator window from skinnable controls so it matches the reference, and so a theme can move its parts. Read "Themes and skins" above before starting. This story changes look and layout. It adds no playback, playlist, or library behavior. Where the reference shows a control whose command or property does not exist yet, add a thin member that calls the existing service, and cover it with a view-model test.

Theme work in `DarkTheme.axaml`:

- Section 5: every remaining style in the section 5 table.
- Section 6: `OperatorLayoutTheme`, `TitleBarTheme`, `TransportBarTheme`, and `PlaylistToolbarTheme`.

Skinnable controls in `src/Adoracion.App/Controls/`:

- `OperatorLayout`. Four content properties: `TitleBarContent`, `LibraryContent`, `PlaylistContent`, `TransportContent`. The default template is a grid: the title bar across the top, the library on the left (about 40 percent), the playlist on the right inside a `Border.panel` with a `Primary` 1 px outline, and the transport across the bottom with the seek bar on its top edge. Each slot is a `ContentPresenter` named `PART_TitleBarSlot`, `PART_LibrarySlot`, `PART_PlaylistSlot`, and `PART_TransportSlot`. A skin can put the slots anywhere.
- `TitleBar`. The window is borderless (`ExtendClientAreaToDecorationsHint="True"`, `ExtendClientAreaChromeHints="NoChrome"`), and this control replaces the system title bar. Pressing `PART_DragArea` starts `BeginMoveDrag` on the parent window, and double-clicking it toggles maximize. The control exposes `MinimizeCommand`, `MaximizeCommand`, `CloseCommand`, and `OpenSettingsCommand` as styled properties that `MainWindow.axaml.cs` sets. Maximize and restore use the work-area placement from story 25 through `WindowPlacement`. The default template, left to right: `PART_Logo` (`AppIcon` in `Primary`) and the text "Adoracion" in `Primary`, then a flexible `PART_DragArea`, then `PART_DisplayPicker` (a `ComboBox` with a `MonitorIcon`, bound to the display list and selection from story 25), `PART_Settings` (`Button.icon`, `SettingsIcon`), `PART_Minimize` (`MinimizeIcon`), `PART_Maximize` (`MaximizeIcon`), and `PART_Close` (`Button.icon.danger`, `CloseIcon`). Height is `Size_TitleBar_Height`.
- `TransportBar`. Data context is `PlayerViewModel`. It binds `TogglePlayPauseCommand`, `StopCommand`, `IsPlaying`, `CurrentTimeMs`, `DurationMs`, `CurrentTimeText`, `DurationText`, `Volume`, `IsMuted`, and `ToggleMuteCommand`. Add `IsMuted` and `ToggleMuteCommand` to `PlayerViewModel`: mute remembers the volume and sets 0, unmute restores it. Previous and next belong to the playlist, so `PlaylistViewModel` gains `PlayPreviousCommand` and `PlayNextCommand`, which move the story 10 session and play the new current item through the same path as a double-click. `TransportBar` has two styled properties, `PreviousCommand` and `NextCommand`. `MainWindow.axaml` binds them to the playlist view model, and the template uses them through `TemplateBinding`. The default template: `PART_Seek` (`Slider.flat`, full width, bound two-way to `CurrentTimeMs` with `Maximum` from `DurationMs`) on top. Below it, on the left, `PART_Preview` (a 100 by 56 `Border.card` that holds the video preview `VideoSurface`, or the visualizer placeholder when audio plays). In the center, `PART_Previous` (`Button.player-control`, `SkipPreviousIcon`), `PART_PlayPause` (`Button.round-large`, `PlayArrowIcon` or `PauseIcon` from `IsPlaying`), `PART_Stop` (`StopIcon`), and `PART_Next` (`SkipNextIcon`). On the right, `PART_Mute` (`Button.icon`, `VolumeUpIcon`, `VolumeDownIcon` below 50, or `VolumeMuteIcon` when muted) and `PART_Volume` (`Slider.flat`, 0 to 100, bound to `Volume`).
- `PlaylistToolbar`. Data context is `PlaylistViewModel`. It binds `OpenPlaylistCommand`, `SavePlaylistCommand`, `IsCrossfadeOn`, `IsShuffleOn`, and `ClearCommand`. Open and save run the story 23 dialog. Crossfade reads and writes the story 16 setting through `ISettingsStore`. Shuffle sets the story 10 session's shuffle flag. Add the members that are missing. The default template, left to right: `PART_Title` (`MusicNoteIcon` and the localized `Label_Playlist` text), `PART_Open` (`Button.icon`, `FolderOpenIcon`, tooltip `Tooltip_OpenPlaylist`), `PART_Save` (`Button.icon`, `SaveIcon`, tooltip `Tooltip_SavePlaylist`), a spacer, then `PART_Crossfade` (`ToggleButton.pill` "Fundido", tooltip `Tooltip_Crossfade`), `PART_Shuffle` (`ToggleButton.pill` "Aleatorio", tooltip `Tooltip_Shuffle`), and `PART_Clear` (`Button.pill` "Limpiar lista", tooltip `Tooltip_ClearPlaylist`).

Views:

- `MainWindow.axaml` becomes an `OperatorLayout` with `Theme="{DynamicResource OperatorLayoutTheme}"` whose four content properties hold the `TitleBar`, `LibraryView`, `PlaylistView` with its `PlaylistToolbar`, and `TransportBar`. The window background is `AppBackground`. Delete the local `ActionBtn`, `ControlBtn`, and `PrimaryBtn` styles, every hex color, and every inline `Path Data`. The "Open File" button and media path text are removed from the window. Opening a file is done from the library.
- `LibraryView.axaml`: a `TabControl` whose tabs are "Himnos" (`Tab_Hymns`, add it to the language file), "Favoritos" (`Tab_Favorites`), and a USB tab whose header is the `USBIcon`, then folder tabs. An `AddIcon` `Button.icon` at the right end of the tab strip runs the add-tab command. Below the tabs, a `TextBox.search` with the placeholder `Placeholder_SearchLibrary` ("Buscar en la librería..."). Rows are `ListBoxItem.sidebar`, each with an `AddIcon` button (add to playlist, tooltip `Tooltip_AddToPlaylist`), a `PlayArrowIcon` button, and the file name. Empty tabs show `Label_LibraryEmpty` or `Label_FavoritesEmpty` as `TextBlock.muted`.
- `PlaylistView.axaml`: a header row of `Border.column-header` cells "#", "Nombre del archivo", "Tipo", "Duración", "Acciones". Rows are `ListBoxItem.playlist`, with the `.current` class on the item that is playing. Each row has the index, name, a type icon (`MusicNoteIcon`, `ClapperboardIcon`, or `ImageIcon`), the duration text from story 17, and a `DeleteIcon` `Button.icon.danger` (tooltip `Tooltip_RemovePlaylistItem`). A missing file row uses `MissingBackground` and `MissingForeground`. The empty state is a large `MusicNoteIcon` in `TextMuted` with `Label_PlaylistEmpty` ("La lista de reproducción está vacía") centered under it.
- Every text above comes from the language file. Copy any missing key, with its English and Spanish text, from the WPF `resources/Languages.json`.

**Reference:** the target layout from the WPF app. Match the structure, not the exact pixels.

![Player reference](reference/player.png)

**WPF sources:** `Main.xaml`, the control styles in `Themes/DarkTheme.xaml` named in the section 5 table

**Avalonia destination:** `src/Adoracion.App/Themes/DarkTheme.axaml`, `src/Adoracion.App/Controls/`, `src/Adoracion.App/Views/MainWindow.axaml`, `LibraryView.axaml`, `PlaylistView.axaml`.

**Acceptance criteria:**

- Every region and control in the reference exists and is bound to a command or property.
- The window moves by dragging the title bar, minimizes, maximizes to the work area, restores, and closes from the custom buttons.
- The empty playlist shows the empty state.
- No file under `src/Adoracion.App/Views/` breaks the "View rules".
- A skin can rearrange the window by replacing `OperatorLayoutTheme` or `TransportBarTheme`, without code changes.

**Required tests:**

- View rules test: scans `src/Adoracion.App/Views/**/*.axaml` for `"#[0-9A-Fa-f]{3,8}"`, `Data="[Mm]`, `<Style`, `.Styles>`, and `StaticResource` except keys ending in `Converter`, and fails with the file name and line number of each hit.
- View model: mute and unmute restore the volume; play previous and play next move the session and play the item; crossfade writes the setting; shuffle sets the session flag; open and save run the fake dialog.
- Headless: in `MainWindow`, every `PART_` name listed for `OperatorLayout`, `TitleBar`, `TransportBar`, and `PlaylistToolbar` exists, and `PART_PlayPause` has the transport's play command.
- Headless: the playlist empty state is visible with an empty playlist and hidden with one item.
- Headless: a test `ControlTheme` for `TransportBar` that puts `PART_Stop` before `PART_PlayPause` is applied through the `TransportBarTheme` key. After layout, the stop button's X is less than the play button's X. This proves positions come from the theme.

## Story 27c — Settings layout

**Branch:** `story/27c-settings-layout`  
**Depends on:** 6, 19, 27a, 27b

**User story:** As an operator, I want one settings window with a sidebar of pages.

**Description:** The settings window shell, built as a skinnable control. Read "Themes and skins" above before starting. Pages are placeholders until stories 28 to 31 and 33 fill them in.

- `SettingsPage` record in `src/Adoracion.App/ViewModels/`: `Id`, `TitleKey`, `IconKey`. Icon keys are strings, so the view model does not reference Avalonia.
- `SettingsViewModel`. `Pages` is the fixed list below, in this order. `SelectedPage` defaults to the first page. `CurrentPage` is the view model for the selected page. Until a later story provides one, it is a `PlaceholderPageViewModel` with the page title and the text "Coming soon".

| Id | Title key | Spanish text | Icon key | Filled by story |
| --- | --- | --- | --- | --- |
| `folders` | `Nav_MediaFolders` | Carpetas de Medios | `FolderIcon` | 29 |
| `language` | `Nav_Language` | Idioma | `LanguageIcon` | 28 |
| `screen` | `Nav_ScreenSelection` | Selección de Pantalla | `MonitorIcon` | 31 |
| `appearance` | `Nav_Appearance` | Apariencia | `ContrastIcon` | 31 |
| `text` | `Nav_TextWallpaper` | Texto y Fondo | `PaletteIcon` | 30 |
| `updates` | `Nav_Updates` | Actualizaciones | `UpdateIcon` | 33 |
| `about` | `Nav_About` | Acerca de | `InfoIcon` | 28 |

- Add `ContrastIcon` to `Icons.axaml` as described in "Icons".
- `SettingsShell` skinnable control and `SettingsShellTheme` in section 6. Default template: on the left, `PART_Sidebar`, `Size_Sidebar_Width` wide, `PanelBackground`, with the `AppIcon` and "Adoracion", the caption `Label_Settings_Title` ("AJUSTES") as `TextBlock.muted`, and a `ListBox` of `ListBoxItem.settings-nav` rows bound to `Pages` and `SelectedPage`. Each row shows a `PathIcon` and the localized title. Avalonia cannot bind a resource key directly, so add `IconKeyConverter` in `src/Adoracion.App/Converters/`. It turns the `IconKey` string into a `Geometry` with `Application.Current.FindResource`, and returns null for an unknown key. The row binds `Data="{Binding IconKey, Converter={StaticResource IconKeyConverter}}"`; the converter is registered in `App.axaml`, not in a view. On the right, `PART_Content`, `AppBackground`, a `ContentControl` bound to `CurrentPage`, with each page's title as `TextBlock.title` and its description as `TextBlock.subtitle`.
- `ListBoxItem.settings-nav` in section 5, if story 27b did not already add it.
- `SettingsWindow` in `src/Adoracion.App/Views/`: title `Title_Settings` ("Ajustes"), 1000 by 640, normal system decorations. Its content is a `SettingsShell` with `Theme="{DynamicResource SettingsShellTheme}"`.
- The `TitleBar` settings button from story 27b opens `SettingsWindow` as a dialog owned by the operator window. Only one settings window is open at a time.

**Reference:** the target layout from the WPF app. Match the structure, not the exact pixels.

![Settings reference](reference/settings.png)

**WPF sources:** `SettingsWindow.xaml` layout, `SettingsNavButtonStyle` in `Themes/DarkTheme.xaml`

**Avalonia destination:** `src/Adoracion.App/Controls/SettingsShell.cs`, `src/Adoracion.App/Views/SettingsWindow.axaml`, `src/Adoracion.App/ViewModels/SettingsViewModel.cs`, `SettingsPage.cs`, `PlaceholderPageViewModel.cs`, section 6 of `DarkTheme.axaml`.

**Acceptance criteria:**

- The sidebar lists the seven pages in the table order, with localized names and their icons.
- Selecting a page shows that page in the content area.
- The settings button on the operator window opens the window, and a second click focuses the open one.
- `SettingsWindow.axaml` follows the "View rules".

**Required tests:**

- View model: page ids in order, the first page selected by default, and `CurrentPage` changes with `SelectedPage`.
- Headless: every page icon key, including `ContrastIcon`, resolves to a `Geometry`.
- Headless: `PART_Sidebar` lists seven items, and selecting the third shows the screen page title in `PART_Content`.

## Story 27 — Themes and user skins

**Branch:** `story/27-themes`  
**Depends on:** 4, 5, 18, 27a, 27b, 27c

**User story:** As an operator, I want light mode, dark mode, and themes I install myself, including skins that change the layout.

**Description:** Add the light theme, find user themes on disk, apply the saved theme at startup, and switch themes without a restart. Read "Themes and skins" above before starting. Themes restyle the layouts from stories 27a, 27b, and 27c, so this story starts after they land.

Core, in `src/Adoracion.Core/Themes/`, with no Avalonia references:

- `ThemeMode` enum: `Dark`, `Light`. Parsing is case-insensitive. Anything else is `Dark`.
- `ThemeManifest` record: `Name`, `Author`, `Mode`, `FilePath`.
- `ThemeManifestReader.TryRead(string text, string filePath)` finds `x:Key="ThemeName">`, `x:Key="ThemeAuthor">`, and `x:Key="ThemeMode">` and reads the text up to the next `<`, trimmed, as WPF `ReadThemeValue` does. It returns null when the name or mode is missing or empty. A missing author becomes `Unknown`.
- `ThemeCatalog.Discover(IEnumerable<string> roots)` lists each root's subfolders and reads every `*.axaml` in them with `ThemeManifestReader`. A root that does not exist is skipped. A file that cannot be read is skipped and logged through `ILoggingService`. Two files with the same name and mode keep the first, ordered by path with the natural sort from story 4.
- `ThemeChoice` record: `Mode`, and `CustomFile` (null for the built-in theme).
- `ThemeSelection.Resolve(string? savedName, string? savedMode, IReadOnlyList<ThemeManifest> catalog)`. The rules match WPF `ApplyThemeByNameAndMode`:
  - An empty name or `default` gives the built-in theme in the saved mode.
  - A custom name with a file in the saved mode gives that file.
  - A custom name with a file only in the other mode gives that file, and its mode.
  - A custom name with no file gives the built-in theme in the saved mode.
- `ThemeSelection.AvailableModes(string name, IReadOnlyList<ThemeManifest> catalog)` returns both modes for `default`. Otherwise it returns the modes that name has files for. This matches WPF `ValidateModeAvailability`.
- `IThemeApplier` port: `ThemeApplyResult Apply(ThemeChoice choice)`. The result says whether it worked and carries the error text when it did not. View models in story 31 call this port.

App:

- `LightTheme.axaml` in `src/Adoracion.App/Themes/`: section 1 with the Light metadata, section 2 with the Light palette column, and section 3 only where a brush does not follow the palette (the `DisplayInfoBackground` gradient). The same banners and author hints as `DarkTheme.axaml`.
- `AvaloniaThemeApplier : IThemeApplier`. It keeps one override slot in `Application.Styles`, directly after `DarkTheme.axaml`. `Apply` removes what is in the slot, then inserts `LightTheme.axaml` for the built-in Light mode, nothing for the built-in Dark mode, or the user file loaded with `AvaloniaRuntimeXamlLoader.Load(text, baseUri)` for a custom theme. It sets `RequestedThemeVariant` to the mode. When loading fails it logs, leaves the slot empty so the base applies, reports the error through `IDialogService` with the text of `Error_ApplyingTheme` ("Error al aplicar el tema:") and the parser message, and returns a failed result.
- The user themes root is `Themes` under the app-data directory from story 5. The app creates it on first start if it is missing.
- At startup, after the container is built and before the operator window shows, the app reads `SettingKeys.ThemeName` and `SettingKeys.ThemeMode`, discovers the catalog, resolves the choice, and applies it. A failure falls back to the built-in Dark theme.
- Add the `Avalonia.Markup.Xaml.Loader` package at the Avalonia version, and list it in `THIRD-PARTY-NOTICES.md` as MIT.

Docs and sample:

- `docs/themes.md`, the theme author guide, in plain language for people who are not developers:
  - Where the themes folder is on Windows, Linux, and Flatpak, and that the settings page has an "Open themes folder" button (story 31).
  - How to start: copy `DarkTheme.axaml` from the repository into a new folder, change the three metadata values, and delete every section you do not want to change.
  - Every key from sections 2, 3, and 4, with what it changes.
  - Every class from section 5, with where it appears.
  - Every skinnable control from the "Skinnable controls" table, with its parts and bindable names, and a short example that moves a button.
  - The icon keys, and how to replace an icon.
  - The safety warning from "User themes".
- `docs/themes/examples/CompactVertical/CompactVertical.axaml`: a sample Dark skin named `Compact Vertical`. It overrides `TransportBarTheme` so the transport buttons stack vertically with play/pause at the top, overrides `OperatorLayoutTheme` so the playlist is on the left and the library on the right, and changes `Palette_Primary` to a green. It is used by the tests below and copied into a temp themes folder by them. It is not installed by default.

**WPF sources:** `Themes/LightTheme.xaml`, `Themes/DarkTheme.xaml`, `DiscoverThemes`, `ReadThemeValue`, `ApplyThemeByNameAndMode`, and `ValidateModeAvailability` in `SettingsWindow.xaml.cs`

**Avalonia destination:** `src/Adoracion.Core/Themes/`, `src/Adoracion.App/Themes/LightTheme.axaml`, `src/Adoracion.App/Services/AvaloniaThemeApplier.cs`, `App.axaml.cs`, `docs/themes.md`, `docs/themes/examples/`.

**Acceptance criteria:**

- Light and Dark both apply, at startup and live.
- A user theme in the themes folder is found by its metadata and applies, and anything it leaves out comes from the base.
- A user theme can move buttons and panels, as the sample skin does.
- A broken user theme shows an error and leaves the app on the base theme.
- An unknown saved theme name or mode does not throw and gives the built-in theme.

**Required tests:**

- Reader: all three keys; a missing author gives `Unknown`; a missing name or mode gives null; extra whitespace is trimmed.
- Catalog on a temp directory: two theme folders, one unreadable or empty file, a missing root, and a duplicate name and mode.
- `Resolve` table: `default` Dark, `default` Light, custom with the saved mode, custom with only the other mode, custom missing, empty name, unknown mode string.
- `AvailableModes`: `default`, a name with both modes, a name with one mode, an unknown name.
- Key parity: `DarkTheme.axaml` defines every section 1 to 4 key. `LightTheme.axaml` defines every section 1 and 2 key. The test reads the files as text, using the same key arrays as story 27a.
- Headless: applying the built-in Light mode changes the `AppBackground` brush color to `#f6f6f8`, and applying Dark changes it back, without recreating the window.
- Headless: applying `CompactVertical` from a temp folder puts `PART_PlayPause` above `PART_Stop` (smaller Y) in `TransportBar`, and `Primary` becomes the sample's green.
- Headless: applying a malformed file returns a failed result, calls the fake dialog service once, and leaves `AppBackground` at the Dark value.

## Story 28 — Settings: general

**Branch:** `story/28-settings-general`  
**Depends on:** 5, 6, 15, 16, 18, 27c

**User story:** As an operator, I want to change language, logging, crossfade, and the media engine from one settings page.

**Description:** General page in the settings shell from story 27c. Language uses story 6. Logging and crossfade use `ISettingsStore`. Crossfade takes effect on the next transition.

Media engine selector:

- A "Media engine" dropdown with "Native (Media Foundation)" or "Native (GStreamer)", named for the current OS, and "LibVLC".
- Native is the default and is always enabled.
- LibVLC is enabled only when story 15 detects it. Otherwise the option is disabled, a short reason appears under it, and there is a link to `docs/media-engines.md`.
- The reason on Windows says to rerun the installer and add the "LibVLC engine" component. On Linux it points to the libvlc install steps. In Flatpak it says LibVLC is not available in this build.
- The choice persists through `ISettingsStore` and applies on the next play, so a track that is playing does not stop.
- If the saved engine is LibVLC and it is missing at startup, the page shows Native selected with the same reason. The saved choice is not deleted.

**WPF sources:** general section of `SettingsWindow.xaml` and `SettingsWindow.xaml.cs`

**Avalonia destination:** settings window and general view model.

**Acceptance criteria:**

- Changes persist through the store.
- Cancel does not write.
- The engine dropdown follows the rules above.

**Required tests:**

- View model with the settings fake: change each value, cancel, and save.
- Engine selector with fake detection: native only, LibVLC found, LibVLC missing with the Windows reason, LibVLC missing with the Linux reason, Flatpak reason, and saved LibVLC missing at startup shows Native.

## Story 29 — Settings: folders

**Branch:** `story/29-settings-folders`  
**Depends on:** 7, 18, 28

**User story:** As an operator, I want to see where the hymns folder is, and add or remove extra media folders.

**Description:** The folders tab lists the default hymns folder from story 7 as the first row. That row shows the full path, has no delete action, and is always scanned. If a legacy `Hymns` folder is the active default, that path is the row the user sees. Extra folders can be added and deleted up to 3 user folders, the cap from `UpdateFolderLimitUI` in the WPF settings window. The default row does not count toward the cap.

**WPF sources:** `AddFolderButton_Click`, `DeleteFolder_Click`, `SaveMediaFolders`, `UpdateFolderLimitUI` in `SettingsWindow.xaml.cs`

**Avalonia destination:** folders page on the settings view model.

**Acceptance criteria:**

- The default row cannot be removed.
- Adding a fourth user folder is refused with a dialog from story 18.
- A deleted user folder disappears from the next scan.

**Required tests:**

- Delete of the default row does nothing.
- Delete of a user folder removes it.
- Add is accepted when there are 0, 1, or 2 user folders, and refused when there are 3. The default row is not counted.

## Story 30 — Settings: appearance

**Branch:** `story/30-settings-appearance`  
**Depends on:** 26, 28

**User story:** As an operator, I want to edit the audience text and background and see those values saved.

**Description:** Editors for the appearance keys from story 26. Saving writes the store. The audience window reads the same keys.

**WPF sources:** overlay and background handlers in `SettingsWindow.xaml.cs`

**Avalonia destination:** appearance page.

**Acceptance criteria:**

- Each control maps to one key.
- A bad color string is refused and the previous value remains.

**Required tests:**

- View model round-trip for text, position, size, colors, shadow, and background path, including one invalid color.

## Story 31 — Settings: display and theme

**Branch:** `story/31-settings-display-theme`  
**Depends on:** 25, 27, 27c, 28

**User story:** As an operator, I want to pick the audience screen and the theme from settings.

**Description:** Fill the `screen` and `appearance` pages of the settings shell from story 27c. The pages follow the "View rules" in "Themes and skins".

Screen page (`Selección de Pantalla`):

- Title `Section_ScreenSelection_Title`, description `Section_ScreenSelection_Description`.
- A dropdown of screens from `IDisplayLayout`. One screen disables the dropdown. The saved screen id is the `SelectedScreen` setting.

Appearance page (`Apariencia del Tema`), matching the settings reference image in story 27c:

- Title `Section_Appearance_Title` ("Apariencia del Tema"), description `Section_Appearance_Description` ("Personaliza cómo se ve Adoracion.").
- Two mode cards side by side, each a `Border.card` button about 150 by 95: "Modo Claro" (`Label_LightMode`, `LightModeIcon`) and "Modo Oscuro" (`Label_DarkMode`, `DarkModeIcon`). The selected card has a 2 px `Primary` border.
- A card is disabled, at 0.3 opacity, when the chosen theme has no file for that mode. `ThemeSelection.AvailableModes` from story 27 decides this, as WPF `ValidateModeAvailability` does.
- Below the cards, the "Custom Accent Theme" dropdown (`Label_CustomTheme`) with a `PaletteIcon`. Its first item is "default" (`Theme_Standard`). The other items are the catalog themes whose mode equals the current mode, shown by `ThemeName` with `ThemeAuthor` as a muted second line.
- An "Open themes folder" `Button.pill` (add `Button_OpenThemesFolder`, English "Open themes folder", Spanish "Abrir carpeta de temas"). It creates the user themes folder from story 27 if it is missing, then reveals it through `IFileReveal`. A "Refresh" `Button.icon` with `UpdateIcon` re-runs discovery, so a theme copied in while the window is open appears.
- Choosing a mode or a theme calls `IThemeApplier.Apply` with the `ThemeSelection.Resolve` result and the change shows at once. It is saved to `ThemeName` and `ThemeMode` through `ISettingsStore` only when the apply succeeds. A failed apply keeps the previous selection in both controls.
- Switching mode while a custom theme is selected keeps that theme if it has the new mode. Otherwise the dropdown returns to "default".

**WPF sources:** `InitializeScreenDropdown`, `ScreenDropdown_SelectionChanged`, `UpdateThemeSelection`, `UpdateCustomThemesDropdown`, `ValidateModeAvailability`, `CustomThemeDropdown_SelectionChanged`, and the mode-card handlers in `SettingsWindow.xaml.cs`

**Avalonia destination:** display and appearance page view models and views, plugged into `SettingsViewModel` from story 27c.

**Acceptance criteria:**

- Choosing a screen persists its id.
- With one screen, the control is disabled and the audience stays on that screen.
- The theme dropdown lists "default" plus the themes for the current mode only.
- A mode card for a mode the chosen theme lacks is disabled.
- A successful choice applies at once and is saved. A failed one is not saved and the controls go back.
- The open-folder button creates the folder when needed and asks `IFileReveal` to show it.

**Required tests:**

- Fake display list: two screens select and persist, one screen disables, missing id falls back.
- Fake catalog and fake applier: the dropdown for Dark and for Light; mode cards enabled for `default`, one disabled for a single-mode theme; a successful apply saves both keys; a failed apply saves nothing and restores the selection; switching mode keeps a two-mode theme and resets a one-mode theme to "default".
- Open themes folder with a temp app-data path and a fake `IFileReveal`: the folder is created and its path is revealed.

## Story 32 — Splash and startup

**Branch:** `story/32-splash-startup`  
**Depends on:** 2, 5, 15, 19, 27a

**User story:** As an operator, I want a short splash and then the operator window, with the real adapters selected for this operating system.

**Description:** Show the splash view from story 27a, compose dependency injection, then open the operator window. This story adds the startup sequence and adapter selection. It does not redesign the splash. This is where the SQLite, media engine, file-reveal, drive, and display adapters are selected. The engine follows the saved setting and the detection from story 15. Selection stays in `App.axaml.cs`.

**WPF sources:** `SplashScreenWindow.xaml`, `SplashScreenWindow.xaml.cs`, `App.xaml.cs`

**Avalonia destination:** `src/Adoracion.App/App.axaml.cs`, splash view.

**Acceptance criteria:**

- Startup resolves `IPlaybackService` and `ISettingsStore` from the container.
- The operator window opens after the splash closes.
- Windows gets Media Foundation, Linux gets GStreamer, unless LibVLC is saved and available.
- Windows gets the Windows drive and file-reveal adapters. Linux gets the Linux ones.

**Required tests:**

- A composition test registers fakes and resolves the operator view model.
- Engine choice with fake detection: native by default, LibVLC when saved and available, native when saved and missing.
- Headless: splash view can be constructed.

## Story 33 — Update check

**Priority:** later  
**Branch:** `story/33-update-check`  
**Depends on:** 18, 32

**User story:** As an operator, I want to know when a newer GitHub release exists.

**Description:** Compare the local version with a release from an `IReleaseSource` port. Applying the update is an OS adapter. The Windows batch script is not shared code and is not executed in tests. A failure to reach GitHub reports no update. It does not crash.

- Windows: notify and offer to apply.
- Plain Linux build: notify only. It does not apply updates.
- Flatpak (`FLATPAK_ID` is set): the check still runs and shows a newer tag. It does not install, because Flatpak updates the app.

**WPF sources:** `Services/UpdateCheckerService.cs`, `Services/IGitHubService.cs`

**Avalonia destination:** Core version compare, fakeable release port, optional Windows apply adapter.

**Acceptance criteria:**

- A higher tag is an update. An equal or lower tag is not.
- A tag may start with `v`.
- The apply adapter is not called by the compare method.
- Flatpak and Linux report a newer tag and do not apply it. Windows offers apply.

**Required tests:**

- Version table: older, equal, newer, `v` prefix, and a thrown client that becomes "no update".
- Fake environment: Flatpak and plain Linux notify without apply, Windows offers apply. The check calls the source on every channel.

## Story 34 — Visualizer

**Priority:** later  
**Branch:** `story/34-visualizer`  
**Depends on:** 12, 24

**User story:** As an operator, I want a simple audience visualizer while audio plays.

**Description:** Visualizer state on the playback port. No audio device in tests. The view shows the state. It does not read engine audio callbacks from the view model. The bars for this story later moved to the operator transport. The audience window does not show them.

**WPF sources:** `InitializeVisualizer`, `VisualizerTimer_Tick`, `ResetVisualizer` in `Main.xaml.cs`

**Avalonia destination:** a small visualizer model and an audience control.

**Acceptance criteria:**

- Stopped playback resets the visualizer.
- Playing audio can update levels through the fake port.

**Required tests:**

- Fake levels: silent, active, and reset on stop. No sound device.

## Story 35 — Windows and Linux packages

**Branch:** `story/35-packages`  
**Depends on:** 32

**User story:** As an operator, I want a Windows build and a Linux build I can run without Visual Studio.

**Description:** Publish `win-x64` and `linux-x64`. Leave the `osx-x64` RID in the project file, and do not publish it. Inno Setup stays the Windows installer only. Test CI already runs from story 1. This story adds the publish workflow.

- The installer offers "LibVLC engine" as an optional component, unchecked by default. It installs `libvlc/`.
- The portable Windows zip includes `libvlc/`, with the LGPL text next to it as `libvlc/COPYING.LIB`.
- The installer copies `LICENSE` and `THIRD-PARTY-NOTICES.md` to the install folder and shows `LICENSE` on its license page.
- The portable zip and the Linux tarball have `LICENSE` and `THIRD-PARTY-NOTICES.md` at their root.

**WPF sources:** `.github/workflows/dotnet-desktop.yml`, `installer_script.iss`

**Avalonia destination:** `.github/workflows`, publish scripts, Windows installer script.

**Acceptance criteria:**

- Publish outputs exist for `win-x64` and `linux-x64` only.
- The `linux-x64` output has no `libvlc/` folder.
- The installer script does not claim to cover Linux.
- The license files are in the installer, the zip, and the tarball.

**Required tests:**

- The publish workflow asserts that `LICENSE` and `THIRD-PARTY-NOTICES.md` are in the installer output, the zip, and the tarball, that the zip has `libvlc/`, and that the tarball does not.

## Story 36 — Linux Flatpak

**Branch:** `story/36-flatpak`  
**Depends on:** 35

**User story:** As a Linux operator, I want to install Adoracion as a Flatpak with access to my music folder and mounted USB sticks.

**Description:** Package the Linux build. Follow [Flatpak sandbox permissions](https://docs.flatpak.org/en/latest/sandbox-permissions.html). Do not copy the .NET 8 lines from the Flatpak .NET sample.

Tasks for this pull request:

- Add `packaging/flatpak/` with a manifest, a `.desktop` file, an AppStream metainfo file, and an icon exported from `adoracion-icon.ico`.
- App id is reverse-DNS from the GitHub repo (`io.github._0r05c0.Adoracion` unless a real id is chosen). The metainfo sets `<project_license>GPL-3.0-or-later</project_license>`.
- Runtime is a current `org.freedesktop.Platform` with the `org.freedesktop.Sdk.Extension.dotnet10` SDK extension.
- Generate offline NuGet sources with the Flatpak .NET generator (`flatpak-dotnet-generator.py` from flatpak-builder-tools). The build does not reach NuGet.
- Playback uses GStreamer from the runtime, plus the runtime's codecs extension for H.264 and AAC. Do not bundle LibVLC. Story 15 detection reports LibVLC as unavailable here.
- `finish-args`: `--share=ipc`, `--socket=x11`, `--device=dri`, `--socket=pulseaudio`, and `--share=network`. Story 47's phone page needs the network share. The sandbox still does not get NetworkManager or hostapd. Use `--socket=x11`, not `fallback-x11`: Avalonia runs on X11 by default, including through XWayland on Wayland desktops, and with `fallback-x11` a Wayland session gets no X11 socket and the app cannot start. Revisit this if the app adopts the early-stage `Avalonia.Wayland` backend.
- Also grant `--own-name=org.mpris.MediaPlayer2.adoracion`. Story 46 publishes MPRIS on that name. The session bus is already available inside Flatpak. Do not grant `--talk-name` for other players.
- No `--filesystem=host` and no blanket `--filesystem=home`. Grant `--filesystem=xdg-music:create` for the default `Adoracion` library. Other hymn folders the user adds go through the file portal. Grant `/media` and `/run/media` for mounted USB sticks.
- The USB tab reads those two mount trees only. Unmounted block devices stay hidden. Say that in the metainfo.
- App data stays in the Flatpak data directory (`~/.var/app/<id>/`), which story 5 already uses.
- Multi-monitor uses the desktop session sockets. No Win32 display API.
- Install `LICENSE` and `THIRD-PARTY-NOTICES.md` to `/app/share/licenses/<app-id>/`.
- CI on Ubuntu runs `flatpak-builder` and `appstreamcli validate`, and fails if either fails.

**WPF sources:** none. Packaging is new.

**Avalonia destination:** `packaging/flatpak/`, Ubuntu workflow job.

**Acceptance criteria:**

- The manifest grants X11, IPC, DRI, PulseAudio, `xdg-music:create`, `/media`, and `/run/media`.
- The manifest owns `org.mpris.MediaPlayer2.adoracion`.
- The manifest does not grant `host` or all of `home`.
- The bundle contains no LibVLC.
- The license files are under `/app/share/licenses/<app-id>/`.

**Required tests:**

- The `flatpak-builder` CI job is the test. The pull request is red when the bundle does not build.
- `appstreamcli validate` passes on the metainfo, including the project license.

## Story 37 — Playlist playback and row actions

**Branch:** `story/37-playlist-playback`  
**Depends on:** 10, 12, 20, 22

**User story:** As an operator, I want the library row buttons and the playlist to add, start, stop, reorder, and shuffle items in a way I can predict during a service.

**Description:** One set of rules for every library tab (Hymns, Favorites, a folder tab, and USB). The playlist has two different marks: the selected row (the click) and the playing row (what the audience hears). They are the same only while that row is actually playing. This story replaces the Next-wrap rule and the per-skip shuffle rule in story 10. Story 10 stays the history of the session type.

Library rows:

- **+** appends the file at the end of the list and does not start it. If that file is already a row, **+** does nothing.
- **Play** on the row appends the file and starts it at once. The current item stops immediately, including on the audience screen. If that file is already a row, do not add a copy: select that row and start it.

Transport:

- Clicking a playlist row only selects it.
- **Play** while stopped starts the selected row. Next and Previous then follow from the row that is playing.
- Nothing selected, nothing playing, and the list is not empty: **Play** starts the first row. With shuffle on, it starts the first row of the shuffle order.
- An empty list: **Play** does nothing.
- **Stop** stops playback and keeps the selected row. **Play** after that starts the selected row. If the operator clicked a different row after stopping, **Play** starts that newer selection.
- **Next** and **Previous** while stopped only move the selection. They do not start playback.
- **Next** and **Previous** while playing start the neighbor and the audience follows.
- **Next** at the last row stops in list order. It does not wrap. With one row, **Next** does nothing. With shuffle on, **Next** at the last row of the current order builds a new order and plays the next song in it. The track ending on that last row still stops.
- **Previous** at the first row still wraps to the last row (story 10). While stopped, that only moves the selection.

Shuffle is a bag, not `Math.random()` on every skip. Turning shuffle on builds one order with a Fisher-Yates shuffle. The playing row stays put. Next and Previous walk that order. Previous goes back through it, so it undoes Next. Turning shuffle off returns to list order and continues from the playing row.

A file added with **+** while shuffle is on is appended in the list and inserted at a random slot among the rows not yet played.

Order, remove, and clear:

- Drag and drop reorders rows. The playing item stays the playing item. The same move is applied to the shuffle order.
- Removing the playing row stops playback.
- **Clear All** while stopped removes every row. While a row is playing, the other rows are removed and that row keeps playing.

**WPF sources:** playlist handlers in `Main.xaml.cs` (`MoveToNext`, `MoveToPrevious`, `GetNextShuffleIndex`, `RemovePlaylistItem_Click`, `ClearPlaylist_Click`)

**Avalonia destination:** `src/Adoracion.Core` playlist session, the library view model, and the playlist view model.

**Acceptance criteria:**

- **+** appends once. A second **+** on the same file does nothing.
- Row play appends and interrupts, or jumps to the existing row and interrupts.
- Transport play starts the selection. After stop, a different click then play starts the new selection.
- Next and Previous while stopped do not start audio or video.
- Next on the last row stops in list order. With shuffle on, that click starts a new order and plays its next song. Previous on the first row wraps the selection.
- Shuffle Next and Previous follow one order. A test double supplies the shuffle, so the test does not call `Random`.
- Dragging the playing row does not change which file is playing.
- Removing the playing row stops. Clear All while playing leaves that one row and keeps it playing. Clear All while stopped leaves an empty list.
- The same **+** and play behavior holds on Hymns, Favorites, a folder tab, and USB.

**Required tests:**

- Session tests for append-once, interrupt, selection versus playing, stop, Next at the end, Previous wrap, shuffle order and undo, insert into the remaining shuffle slots, drag of the playing row, remove of the playing row, and both Clear All cases.
- A headless test that the library **+** and play commands call those session rules, and that Next while stopped does not call play.

## Story 38 — Favorite marks

**Branch:** `story/38-favorites`  
**Depends on:** 8, 20, 22, 37

**User story:** As an operator, I want a star on each playlist row to mark that file as a favorite, and a Favoritos tab that lists those files and lets me remove one.

**Description:** This story replaces the "favorites toggle on each library row" line in story 20. Story 20 stays the history of the tab, search, and empty state. Story 8 still owns `IFavoriteStore`. Story 37 still owns **+** and play on the Favoritos tab. The playlist X still removes only the playlist row. It does not delete the file.

A favorite is a path in the store. The same path is one favorite, including case variants on Windows (story 8). Two playlist rows for one file share one star.

Playlist actions column, left to right:

- The star, then the remove-from-playlist button.
- That button uses `CloseIcon`, not `DeleteIcon`, and it is not a danger (red) button. The tooltip stays `Tooltip_RemovePlaylistItem` ("Remove this item from the playlist"). The command is unchanged: it removes the row only.
- Outline (`StarOutlineIcon`) in the row text color: the file is not a favorite. On a selected row the outline stays light.
- Filled (`StarFilledIcon`) in a new `Favorite` brush: the file is a favorite. Add `Palette_Favorite` (`#f5c518`) and the `Favorite` brush in `src/Adoracion.App/Themes/DarkTheme.axaml` so a skin can recolor it. The fill stays gold on a selected row.
- A click toggles. Outline adds the path and fills the star. Filled removes the path and returns to the outline. The playlist row stays. Playback does not start. The list order does not change.
- Every playlist row for that path updates together, without rebuilding the playlist.

Favoritos tab:

- Lists every path in the store, once, including a favorite that is not in the current playlist and a favorite whose folder tab is closed.
- A path that is also in Himnos, a folder tab, or USB uses that media file, so **+** and play follow story 37.
- A stored path that is not on those tabs still appears. Its name is the file name from the path.
- Search filters this list (story 20).
- Each row keeps **+**, play, and the name, and adds a red X (`Button.icon.danger`) at the right. The X removes the favorite only. It does not delete the file and does not remove playlist rows. Matching playlist stars return to outline.
- An empty list still shows `StarOutlineIcon` and `Label_FavoritesEmpty`.

Himnos, folder, and USB rows do not get a star. The only way to add a favorite is the playlist star. The ways to remove one are that star and the X on the Favoritos tab. The mark survives a restart through story 8.

**Reference:**

![Playlist star in the actions column](reference/playlist-favorite-star.png)

![Filled star and outline star](reference/playlist-favorite-star-states.png)

![Favoritos row with a red X](reference/favorites-tab-remove.png)

**WPF sources:** `ToggleFavorite_Click` in `Main.xaml.cs`. Placement follows these screenshots: the star is on the playlist row, and the remove-from-favorites control is on the Favoritos tab.

**Avalonia destination:** `src/Adoracion.App/Views/PlaylistView.axaml`, `src/Adoracion.App/ViewModels/PlaylistViewModel.cs`, `src/Adoracion.App/Views/LibraryView.axaml`, `src/Adoracion.App/ViewModels/LibraryViewModel.cs`, and the `Favorite` brush in `src/Adoracion.App/Themes/DarkTheme.axaml`.

**Acceptance criteria:**

- A playlist star click adds the path, fills the star, and the file appears on Favoritos.
- A second click on that star, or the Favoritos X, removes the path, clears every star for that path, and drops the Favoritos row.
- The playlist X still removes only the playlist row, and its icon is `CloseIcon`. A favorite whose playlist row was removed stays on Favoritos. The file on disk is unchanged.
- Two playlist rows of the same path share one star.
- **+** and play on a Favoritos row follow story 37.
- The Favoritos tab lists a stored favorite that is not in the open playlist.
- Himnos, folder, and USB rows have no star.

**Required tests:**

- View model: toggle on adds and fills; toggle off removes; the Favoritos X removes the path and clears the playlist star; playlist remove leaves the favorite; duplicate paths share one favorite; a stored path with no playlist row is still listed.
- Headless: a playlist row has the star button, then a `CloseIcon` remove button and no `DeleteIcon`; a Favoritos row has a danger X bound to remove-from-favorites; the filled star uses `StarFilledIcon` and the outline uses `StarOutlineIcon`.

## Story 39 — Hold a still image

**Branch:** `story/39-still-image`  
**Depends on:** 16, 24, 37

**User story:** As an operator, I want a playlist image to stay on the audience screen until I skip, stop, or play something else.

**Description:** v1 does not send an image through LibVLC. It draws the file with an image control and leaves it on the audience screen. This story ports that behavior. An image row does not open in Media Foundation, GStreamer, or LibVLC. Story 24 already shows `ImagePath` and `IsImageVisible` on the audience, and `ImageViewer` on the media window. Story 37 still owns audio and video navigation: Next at the last row stops, Previous wraps, and shuffle stays one order. End of track must not advance an image.

- An image row starts by showing the file. `PlayCurrentAsync` does not call `IPlaybackService.PlayAsync` for it.
- The audience window shows it in `ImageViewer`. The operator miniature shows the same still through `VideoSurface.ShowStill`. `MainWindow.MatchAudience` paints `AudienceViewModel.MiniaturePath`, the image the audience is showing.
- Audio or video clears that still.
- The image stays up until Next, Previous, Stop, Clear of that row, or another item starts.
- A missing file sets the missing flag, shows the dialog, and does not throw.
- Crossfade does not apply to an image. The next audio or video item still crossfades when that setting is on.

**WPF sources:** `ShowPlaylistImage` in `MediaScreen.xaml.cs`, and the image branch of `PlayMediaFile` plus the end-of-track guard in `Main.xaml.cs`

**Avalonia destination:** `PlaylistViewModel`, `AudienceViewModel`, and `MainWindow.MatchAudience`

**Acceptance criteria:**

- Playing an image does not call `PlayAsync`.
- End of track while an image is showing does not change the row.
- Next while that image is showing starts the neighbor.
- The miniature path is the same path the audience is showing.
- Next at the last row still stops. Previous still wraps. Shuffle still uses one order.
- A missing image sets the missing flag and shows the dialog.
- Crossfade does not ramp an image. The next audio or video item still crossfades when the switch is on.

**Required tests:**

- Fakes only. No media engine and no Avalonia window.
- Playing an image does not call `PlayAsync`.
- End of track while an image is showing does not change the row.
- Next while that image is showing starts the neighbor.
- The miniature path is the same path the audience is showing.

## Story 40 — Remove the old database files after copy

**Branch:** `story/40-remove-legacy-databases`  
**Depends on:** 5, 8, 9

**User story:** As an operator, I want the old database files beside the program to disappear after they have been copied into the app-data folder, so a second copy is not left behind.

**Description:** After `settings.db`, `playlists.db`, `favorites.db`, and `UserSettings.json` have been copied or imported into the OS app-data folder, delete the old files beside the executable. Stories 5, 8, and 9 still copy a legacy database only when the app-data file is absent. Delete runs only after that copy, or after the JSON import, has finished and the app-data file exists. When the legacy path and the app-data path are the same file, do not delete it. When the app-data file already existed before this launch, delete the legacy database only when the two files are byte-identical. A different leftover stays. A JSON file that cannot be imported stays. A failed delete is ignored and startup still opens the app-data database. Do not delete the hymns folder, extra media folders, or anything under Music.

**WPF sources:** none. The WPF app kept these files beside the executable.

**Avalonia destination:** `SqliteSettingsStore`, `SqlitePlaylistStore`, and `SqliteFavoriteStore`. `ServiceCollectionExtensions` already points the legacy paths at `AppContext.BaseDirectory`.

**Acceptance criteria:**

- A copied legacy database is removed. The app-data file remains and opens.
- A legacy database that matches the existing app-data file byte for byte is removed.
- A legacy database that differs from the existing app-data file stays.
- The same path is not deleted.
- `UserSettings.json` is removed after its keys have been imported, and only when `settings.db` exists. A file that is not JSON stays.
- A delete that fails does not throw. The app-data database still opens.
- The hymns folder, extra media folders, and files under Music are not deleted.

**Required tests:**

- Temp directories, not the real app-data folder and not the real Music folder.
- Copy, then the source is gone.
- An identical leftover is removed.
- A different leftover stays.
- The same path is not deleted.
- A locked or failing delete does not throw.

## Story 41 — Right-click the library

**Branch:** `story/41-library-context-menu`  
**Depends on:** 6, 7, 20

**User story:** As an operator, I want to right-click the Hymns tab to open that folder, and right-click a library row to reveal that file.

**Description:** Restore the v1 library menus. The Hymns tab shows `Menu_OpenInExplorer` and calls the hymns-folder command (`OpenHymnsFolder_Click`). Each library row shows the same label and reveals that file (`OpenInExplorer_Click`). Favorites, a folder tab, and USB do not get that open-folder tab menu. Story 42 puts a separate drive list on the USB tab when more than one stick is connected. The row menu is on Hymns, Favorites, a folder tab, and USB. A missing file reveals its parent folder. `IFileReveal` is Explorer on Windows and `xdg-open` on Linux. Tests use a fake reveal and do not start a process. The folder button at the bottom stays. The menu uses the `ContextMenu` and `MenuItem` styles already in `DarkTheme.axaml`. The item icon is `FolderOpenIcon`.

Menu text is `Menu_OpenInExplorer` in `resources/Languages.json`, copied from the WPF catalog for every language this repo has.

**WPF sources:** `LocalTabContextMenu` in `Main.xaml` (`Menu_OpenInExplorer`, `OpenHymnsFolder_Click`) and `OpenInExplorer_Click` in `Main.xaml.cs`

**Avalonia destination:** `LibraryView`, `LibraryViewModel`, `LibraryTab`, and `resources/Languages.json`

**Acceptance criteria:**

- The menu appears on the Hymns tab only, and on each library row (Hymns, Favorites, a folder tab, and USB).
- The Hymns action reveals the hymns folder from `HymnLibraryLocation`.
- A row action reveals that file. A missing file reveals its parent folder.
- The label is `Menu_OpenInExplorer`.
- The open-folder button at the bottom stays.
- Tests do not start Explorer or `xdg-open`.

**Required tests:**

- Headless: the Hymns tab and a library row expose the menu and the commands. Favorites, a folder tab, and USB do not expose a tab menu.
- The view model calls `IFileReveal` with the folder or the file. A fake records the path.

## Story 42 — Pick among USB sticks

**Branch:** `story/42-usb-drive-picker`  
**Depends on:** 21

**User story:** As an operator, I want to pick which USB stick to browse when more than one is connected.

**Description:** When more than one external volume is connected, the USB tab offers a checkable menu, as v1 does in `UpdateLibraryTabs` when `RemovableDrives.Count > 1`. Each item is the volume name. The selected volume is marked. Choosing an item sets `DriveList.SelectedId` and lists that root. A later left click on the USB tab, when that tab is already selected, opens the same menu. The first click still selects the tab. One volume shows the USB tab and has no picker. Zero volumes leave the tab hidden and do not throw. A refresh clears `SelectedId` when that volume is gone, and the tab then lists a volume that remains. Windows lists removable disks and non-system fixed disks. Linux lists mounts under `/media` and `/run/media` only. Do not copy the WPF "every fixed disk except `C:`" rule. Snapshots stand in for live devices. No `WM_DEVICECHANGE`. The menu uses the `ContextMenu` and `MenuItem` styles already in `DarkTheme.axaml`.

**WPF sources:** `UpdateLibraryTabs` in `Main.xaml.cs`, `DriveService.RemovableDrives`

**Avalonia destination:** `LibraryView`, `LibraryViewModel`, `LibraryTab`, and `DriveList`

**Acceptance criteria:**

- One drive: the USB tab shows that drive and has no picker.
- Zero drives: the tab stays hidden and nothing throws.
- Two or more drives: the USB tab offers each volume by name. The current one is marked. Choosing one sets `DriveList.SelectedId` and lists that root.
- A drive that disappears clears the selection when it was the selected one, and the tab follows a drive that remains.
- Snapshots stand in for live devices. No `WM_DEVICECHANGE`.

**Required tests:**

- A fake `IDriveSource`: one drive has no menu; two drives list both and the selection switches the folder; a removed selected drive clears; an empty snapshot leaves the tab empty.


## Story 43 — Double-click a playlist row

**Branch:** `story/43-playlist-double-click`  
**Depends on:** 16, 18, 22, 37, 39

**User story:** As an operator, I want to double-click a playlist row to start it, and a single click to only select it.

**Description:** Story 22 played a row on double-click. Story 37 replaced that with select-only: `PlaylistView.axaml` binds `SelectedItem`, and `PlaylistView.axaml.cs` uses the pointer for drag-and-drop. This story puts double-click play back. v1 `PlaylistView_MouseDoubleClick` plays `PlaylistView.SelectedItem`, shows an error and stays put when the file is missing, and uses `HandleCrossfadeTransition` when crossfade is on.

- A single click only selects the row. Next and Previous while stopped only move the selection. They do not start playback. Story 37 Next, Previous, shuffle, and stop stay as they are.
- A double-click starts that row and the audience follows. The current item stops immediately.
- A missing file shows the error through `IDialogService`, sets the missing flag, and does not change which row is playing.
- When crossfade is on, fade into that row through the existing crossfade type. An image does not crossfade. Story 39 holds it.
- A double-click on the star or the remove button does not play. A drag that moves the pointer is a reorder, not a play.

**WPF sources:** `PlaylistView_MouseDoubleClick` and `HandleCrossfadeTransition` in `Main.xaml.cs`

**Avalonia destination:** `PlaylistView`, `PlaylistViewModel`

**Acceptance criteria:**

- A single click, and Next or Previous while stopped, only move the selection.
- A double-click starts that row. The audience follows, and the current item stops immediately.
- A missing file shows the dialog, sets the missing flag, and leaves the playing row where it is.
- Crossfade on ramps the volume. Crossfade off starts at the current volume. An image does not ramp.
- A double-click on the star or the remove button does not play. A drag that moves the pointer reorders and does not play.

**Required tests:**

- Fakes only for playback, the dialog, and the clock.
- Double-click calls play on that index.
- A second single click does not call play.
- A missing path calls the dialog and does not call play.
- Crossfade on ramps the volume. Crossfade off starts at the current volume.

## Story 44 — Bars that follow the music

**Branch:** `story/44-music-bars`  
**Depends on:** 12, 13, 14, 15, 34

**User story:** As an operator, I want the transport bars to move with the music, and the playing playlist row to show an animated mark.

**Description:** Story 34 reads `IPlaybackService.VisualizerLevels` on the audience window. The port still defaults to an empty list, and Media Foundation, GStreamer, and LibVLC never publish levels, so those bars stay hidden. v1 draws 15 random bars in `VisualizerContainer`, in the small card on the left of the transport, under the time remaining. v1 also hides the playlist index of the playing row and shows three short animated bars (`MiniVisualizer`). Those v1 bars do not read audio. This story reads audio for the operator card only.

The operator card sits on the left of the player controls. Time remaining is on top, in the existing time format (`mm:ss`, or `hh:mm:ss` from one hour). About 15 bars sit underneath. Their heights follow levels from 0 to 1 published by the playback port. Silence keeps them short. Stop and pause clear the motion. The audience window does not show visualizer bars. The video miniature stays (`PART_Preview`).

While a playlist row is the one playing, its `#` column hides the index and shows three short bars. Those bars are the v1 animation: each one grows and shrinks on its own. They do not follow the levels. Any other row shows its index. Stop brings the index back.

Each engine publishes levels from inside its adapter. GStreamer tees the audio, keeps `autoaudiosink`, and reads a level meter on the other branch. Media Foundation reads samples in front of the audio renderer without replacing it. LibVLC copies PCM from an audio callback and still sends the sound to the speakers. A callback that only listens must not silence playback. The view model reads `VisualizerLevels` only. It does not reference an engine type. Tests publish levels through a fake port and do not open a sound device.

Bar brushes and sizes are `DynamicResource` keys in `DarkTheme.axaml`. Views do not use hex colors for the bars.

**WPF sources:** `VisualizerContainer` and `TimeLeftTextBlock` in `Main.xaml`, `MiniVisualizer` in the playlist index cell, `InitializeVisualizer`, `VisualizerTimer_Tick`, and `ResetVisualizer` in `Main.xaml.cs`

**Avalonia destination:** `PlayerViewModel`, `PlaylistItem`, `PlaylistView`, `TransportBarTheme`, the three engine adapters, and `docs/themes.md`

**Acceptance criteria:**

- The card on the left of the transport shows the time remaining and about 15 bars. The video miniature stays.
- Bar height follows levels from 0 to 1. Silence keeps the bars short. Stop and pause clear the motion.
- The audience window does not show visualizer bars.
- The playing row hides its index and shows three animated bars. They do not follow levels. Any other row keeps its index. Stop brings the index back.
- GStreamer still sends sound to `autoaudiosink` and reads a level branch. Media Foundation does not replace the audio renderer. LibVLC does not silence playback.
- The view model does not reference an engine type. Tests do not open a sound device.

**Required tests:**

- Fake levels move the card bars. Silence and stop reset them. The playing row shows its mark without reading levels. A row that is not playing keeps its index.
- A GStreamer launch description still contains `autoaudiosink` and a level branch. The test reads the string and does not build a pipeline.

## Story 45 — Windows thumbnail buttons

**Branch:** `story/45-thumbnail-toolbar`  
**Depends on:** 12, 37, 39

**User story:** As an operator, I want previous, play/pause, stop, and next on the Windows taskbar thumbnail, using the same actions as the transport bar.

**Description:** The WPF app has no thumbnail toolbar. This story adds one. The caller talks to a port. Only the Windows adapter talks to the shell. Linux, Flatpak, and macOS register a no-op, so view models and the toolbar sync never branch on the operating system.

`IThumbnailToolbarService` lives in `Adoracion.Core`:

- `SetButtons` takes the button list.
- `ClearButtons` hides the toolbar.
- `ButtonClicked` reports the button id when the operator clicks one.

`ThumbnailButton` carries the id, the tooltip text, the icon kind, and whether the button is enabled. The ids are `Previous`, `PlayPause`, `Stop`, and `Next`. The icon kinds are `Previous`, `Play`, `Pause`, `Stop`, and `Next`. The port has no window handle, no `HICON`, and no Avalonia type.

`NullThumbnailToolbarService` lives in `Adoracion.Core`. `SetButtons` and `ClearButtons` return. `ButtonClicked` does not fire.

`WindowsThumbnailToolbarService` lives in `Adoracion.App`, beside `WindowsFileReveal`. `Adoracion.Infrastructure` does not reference Avalonia, and this adapter needs the window. `App.axaml.cs` registers it the same way it registers `IFileReveal`: the Windows service on Windows, the null service on every other OS. `StartupSelection` names that choice. The view models do not call `OperatingSystem.IsWindows()`.

The composition root calls `Bind` on the concrete Windows service with the operator window, from that window's `Opened` handler, when `TryGetPlatformHandle()` has a handle. The audience window and the splash are not bound. `Bind` is not on the port. It keeps the wndproc delegate alive on the service and installs `Win32Properties.AddWndProcHookCallback`. Calling that hook before the Win32 platform implementation exists drops the callback, so `Opened` is the point that has both the handle and the implementation. On close, the service removes the hook and releases the shell object.

Shell rules, all inside the Windows adapter:

- Create `ITaskbarList3` with `CoCreateInstance` (`CLSID_TaskbarList` `56FDF344-FD6D-11d0-958A-006097C9A090`, IID `EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF`) and call `HrInit` once. A failed `HrInit` leaves the toolbar absent and does not throw.
- Add the buttons once the shell has created the taskbar button. `RegisterWindowMessage("TaskbarButtonCreated")` is that signal. `Opened` can run after the message has already been delivered, so `Bind` tries the add when buttons are already queued, and a failed add is retried when the message arrives. A successful add is never repeated.
- `ThumbBarAddButtons` runs once per window, with at most 7 buttons. This story always sends the same four, in transport order: Previous, Play/Pause, Stop, Next. Later `SetButtons` calls go through `ThumbBarUpdateButtons` with those same ids. A list whose length differs from the added list is ignored.
- `ClearButtons` updates those buttons to hidden (`THBF_HIDDEN`). The shell has no remove. A clear before the first add stays empty.
- A click is `WM_COMMAND` (`0x0111`) with `HIWORD(wParam) == THBN_CLICKED` (`0x1800`) and `LOWORD(wParam)` equal to the button id. The hook handles that case and leaves every other message alone. Button ids sit in a private range so they do not collide with menu commands.
- Buttons stay up after a click. Do not set `THBF_DISMISSONCLICK`.
- The COM calls use `LibraryImport` and `ComWrappers`. The `THUMBBUTTON` layout is pack 8 and blittable: mask, id, bitmap, icon pointer, 260 `WCHAR`s, flags, with the pointer and the struct padded to 8 bytes (552 bytes on 64-bit). No `ComImport`, no `ByValTStr`, and no new package. The vtable order stays inside the adapter. `HrInit`, `ThumbBarAddButtons`, and `ThumbBarUpdateButtons` are the only methods this story calls.
- Each icon is an `HICON` the adapter creates and destroys. Theme geometries are not the taskbar icons. A skin does not recolor this toolbar, and `docs/themes.md` gains no binding.

`MediaThumbnailToolbar` is created in `OpenAudience` with the operator window's `PlayerViewModel`, its `PlaylistViewModel`, and the port. It is not a second resolve of those view models. It calls `SetButtons` when play state, the playlist count, or the held image changes, and `ClearButtons` when the operator window closes. A click runs the matching transport command: `PlayPreviousCommand`, `TogglePlayPauseCommand`, `StopCommand`, `PlayNextCommand`. Story 37 and story 39 stay inside those commands.

The four buttons:

- Previous, Play/Pause, Stop, Next, in that order.
- Play/Pause shows the Play icon and `Tooltip_TaskbarPlay` while playback is stopped, including while an image is held. It shows the Pause icon and `Tooltip_TaskbarPause` while `IsPlaying` is true.
- The other tooltips are `Tooltip_TaskbarPrevious`, `Tooltip_TaskbarStop`, and `Tooltip_TaskbarNext`, in English and Spanish.
- An empty playlist disables all four and shows Play.
- A playlist with rows enables Previous, Play/Pause, and Next. Stop is enabled while playing or while an image is held.

**WPF sources:** none.

**Avalonia destination:** `IThumbnailToolbarService` and `NullThumbnailToolbarService` in `Adoracion.Core`. `WindowsThumbnailToolbarService`, `MediaThumbnailToolbar`, and the registration in `App.axaml.cs`. Tooltip keys in `resources/Languages.json`.

**Acceptance criteria:**

- The port is `SetButtons`, `ClearButtons`, and `ButtonClicked`. View models do not reference Avalonia, a window handle, or `OperatingSystem.IsWindows()`.
- Windows registers the shell adapter. Linux and macOS register the null service. The null service accepts `SetButtons` and `ClearButtons` and never raises a click.
- The operator window is the only bound window. `Bind` runs from that window's `Opened` handler.
- The toolbar is Previous, Play/Pause, Stop, Next. Playing shows Pause. Stopped, and a held image, show Play.
- An empty playlist disables all four. Stop is enabled while playing or while an image is held.
- A click runs that transport command once. The preview stays open.
- The first successful shell add is the only add. Later updates, and a clear, use the update method. A clear hides the buttons.
- A failed `HrInit` does not throw. Tests do not call `CoCreateInstance` and do not open a window.

**Required tests:**

- Fakes only. No Avalonia window, no taskbar, and no `ole32`.
- The null service ignores set and clear.
- Playing records a Pause icon. Stopped, and a held image, record a Play icon. An empty playlist records four disabled buttons. Stop is enabled for playback and for a held image.
- A raised click runs Previous, Play/Pause, Stop, or Next once. Closing the operator window clears the toolbar.
- The command decoder maps `THBN_CLICKED` and one of the four ids to that button. Another `WM_COMMAND`, and any other message, map to no button.
- The button struct size is 552.

## Story 46 — System media controls

**Branch:** `story/46-system-media`  
**Depends on:** 12, 37, 39, 45

**User story:** As an operator, I want the playing hymn on the system media controls, and I want play, pause, stop, next, previous, and seek from that shell to run the same actions as the transport.

**Description:** Two native layers stay separate. Story 45 is the Windows taskbar thumbnail (`IThumbnailToolbarService`): previous, play/pause, stop, and next on the hover preview. This story is the system media session. On Windows that is System Media Transport Controls: the Quick Settings media flyout, the lock screen, and hardware media keys. On Linux that is MPRIS on the session bus: GNOME, KDE, XFCE, and Wayland media applets, and the same hardware keys. macOS registers a no-op. The macOS plan at the bottom of this file names the adapter that will replace it. Do not add that adapter in this story.

On Windows both layers run together. The thumbnail adapter and this adapter do not call each other and do not share a window hook. A hardware key arrives as a system-media command. It is not also a thumbnail click. Both end in the transport commands from story 37 and story 39.

The project stays one `net10.0` project. Do not add `net10.0-windows10.0.19041.0`, `net10.0-macos`, a Windows App SDK package, or the WinRT `MediaPlayer`. Those targets would split the project. The Windows adapter reaches System Media Transport Controls through `combase.dll`.

`ISystemMediaService` lives in `Adoracion.Core`:

- `Publish` takes one `SystemMediaSnapshot`.
- `Clear` returns the session to stopped with no title and disables every control.
- `CommandRequested` reports a `SystemMediaCommand`.

`SystemPlaybackState` is `Stopped`, `Playing`, or `Paused`. `SystemMediaSnapshot` carries the state, the title, the position, the duration, an optional artist, an optional album, and an optional art path. `SystemMediaCommand` carries a kind and, for seek, the absolute position. The kinds are `Play`, `Pause`, `Toggle`, `Stop`, `Next`, `Previous`, and `Seek`. The port has no window handle, no WinRT type, no D-Bus type, and no Avalonia type.

`NullSystemMediaService` lives in `Adoracion.Core`. `Publish` and `Clear` return. `CommandRequested` does not fire.

`WindowsSystemMediaService` and `LinuxSystemMediaService` live in `Adoracion.App`, beside the file-reveal adapters. `App.axaml.cs` registers them the same way it registers `IThumbnailToolbarService`. `StartupSelection` names Windows, Linux, or the null service. macOS gets the null service. View models do not call `OperatingSystem.IsWindows()` or `OperatingSystem.IsLinux()`.

`SystemMediaSync` is created in `OpenAudience` with the operator window's `PlayerViewModel`, its `PlaylistViewModel`, the port, and `IUiScheduler`. It is not a second resolve of those view models, and it is not inside `MediaThumbnailToolbar`. It publishes when play state or the current row changes, and it calls `Clear` when the operator window closes. A command can arrive off the operator thread. The sync posts it through the scheduler before it runs a transport command. The test scheduler runs inline.

The sync reads `IsPlaying`, `CurrentTimeMs`, `DurationMs`, and the playlist row whose `IsCurrent` is true. It does not reference an engine. The title is that row's `Title`. Artist and album stay empty: `MediaFile` has no artist or album field. The snapshot still carries those fields.

State and which controls are enabled:

- An empty playlist is `Stopped`, with an empty title. Play, pause, stop, next, previous, and seek are disabled.
- A playlist with rows, and no current audio, video, or image, is `Stopped` with an empty title. Play, next, and previous are enabled. Pause, stop, and seek are disabled. The selected row is not now playing.
- A held image (story 39) is `Stopped`. The title is the image title. The art path is that file. Play, stop, next, and previous are enabled. Pause and seek are disabled.
- When `IsPlaying` is true, the state is `Playing`. Play, pause, stop, next, and previous are enabled. Seek is enabled when `DurationMs` is greater than zero. The title is the current row.
- Paused is `IsPlaying` false while a current audio or video row remains. Stop clears that row, so a stopped transport is not paused. Enables match playing.

Position is the playhead. `SystemMediaPace` publishes a position change immediately when the state or the current row changes, and when the playhead moves while playback is not running. While playing, another position publish waits until a second has passed since the last one. The shell interpolates with the playback rate. Tests pass the clock.

A command runs the transport once:

- `Play` runs `TogglePlayPauseCommand` only when playback is not running.
- `Pause` runs it only when `IsPlaying` is true.
- `Toggle` always runs it.
- `Stop` runs `StopCommand`.
- `Next` runs `PlayNextCommand`. `Previous` runs `PlayPreviousCommand`.
- `Seek` sets `CurrentTimeMs` to the position in milliseconds. A held image, a stopped transport, and a duration of zero ignore seek.

Windows, all inside `WindowsSystemMediaService`:

- `Bind` is not on the port. The composition root calls it from the operator window's `Opened` handler, when `TryGetPlatformHandle()` has a handle, at the same point as `WindowsThumbnailToolbarService.Bind`. The audience window and the splash are not bound. Calls stay on that UI thread. Do not call `CoInitializeEx` again.
- Activate the class `Windows.Media.SystemMediaTransportControls` with `RoGetActivationFactory` (`combase.dll`) for `ISystemMediaTransportControlsInterop`, IID `ddb0472d-c911-4a1f-86d9-dc3d71a95f5a`. `WindowsCreateString` and `WindowsDeleteString` build the class name. `GetForWindow` then asks for `ISystemMediaTransportControls`, IID `99fa3ff4-1742-42a6-902e-087d41f965ec`. The handle must be a top-level window of this process.
- A missing export or a failed `GetForWindow` leaves the integration off and does not throw. Playback continues.
- `Publish` sets the playback status (`Stopped` 2, `Playing` 3, `Paused` 4), enables the buttons from the snapshot, and updates the music display (title, artist, and album only when present). Call the display updater's update method or the flyout stays stale. The timeline start is zero, the end is the duration, and the position is the playhead. The rate is 1 while playing and 0 otherwise, so a pause does not keep the flyout moving. `Clear` sets status `Closed` (0) and disables every button.
- A shell button maps through an internal decoder. `Play` is 0, `Pause` is 1, `Stop` is 2, `Next` is 6, and `Previous` is 7. `Record` (3), `FastForward` (4), `Rewind` (5), `ChannelUp` (8), and `ChannelDown` (9) map to no command. A position change from the shell is a `Seek` with an absolute `TimeSpan`.
- Art is optional. The adapter reads `ArtPath` only when the file is PNG or JPEG and at most 1 MB. A larger file, another type, or a failed read omits the thumbnail. This story does not read ID3 tags and does not add a tag library. Audio and video send no art. A skin does not recolor this flyout, and `docs/themes.md` gains no binding.

Linux, all inside `LinuxSystemMediaService`:

- The package is `Tmds.DBus.Protocol` (MIT, https://github.com/tmds/Tmds.DBus.Protocol), referenced by `Adoracion.App`. The implementation pull request adds it under MIT in `THIRD-PARTY-NOTICES.md`. Do not add the older `Tmds.DBus` package. A source generator is not required. Tmds types stay inside this adapter. Core does not reference the package.
- Connect to the session bus (`DBUS_SESSION_BUS_ADDRESS`). A missing bus leaves the integration off and does not throw. Own `org.mpris.MediaPlayer2.adoracion` at `/org/mpris/MediaPlayer2`. A name that is already taken leaves this instance off and does not throw. `Clear` does not release the name. Process exit drops it.
- Implement `org.mpris.MediaPlayer2` and `org.mpris.MediaPlayer2.Player` only. Do not implement TrackList or Playlists.
- Root: `CanQuit` false and `Quit` returns without exiting. `CanRaise` false and `Raise` returns without focusing a window. `HasTrackList` false. `Identity` is `Adoracion`. `DesktopEntry` is `FLATPAK_ID` when that variable is set, and is omitted otherwise. `SupportedUriSchemes` is `file`. `SupportedMimeTypes` lists the audio, video, and image types the library scan accepts, with no wildcard.
- Player: `PlaybackStatus` is `Playing`, `Paused`, or `Stopped`. `Rate` is 1 while playing and 0 otherwise. `MinimumRate` and `MaximumRate` are 1. `CanControl` is true while a snapshot is published and false after `Clear`. `CanPlay`, `CanPause`, `CanGoNext`, `CanGoPrevious`, and `CanSeek` follow the enable rules above. Metadata uses `mpris:trackid` (`/org/mpris/MediaPlayer2/Track/{index}` from the row index), `mpris:length` in microseconds, `xesam:title`, `xesam:artist` as a string array (empty when the artist is missing), and `xesam:album` when present. `mpris:artUrl` is a `file://` URI only for a held local image. `Position` is microseconds. Emit `PropertiesChanged` when a published value changes.
- `Play`, `Pause`, `PlayPause`, `Stop`, `Next`, and `Previous` map to those commands. `Seek` adds its microsecond offset to the last published position, clamps it to the duration, and emits `Seek`. `SetPosition` is ignored when the track id is not the current track. `Volume` reports the transport volume as a fraction of 100. A write is ignored. This story does not add a volume command.
- Story 36's manifest owns `org.mpris.MediaPlayer2.adoracion`. This story does not create the Flatpak manifest.

**WPF sources:** none.

**Avalonia destination:** `ISystemMediaService`, `NullSystemMediaService`, and the snapshot and command types in `Adoracion.Core`. `WindowsSystemMediaService`, `LinuxSystemMediaService`, `SystemMediaSync`, `SystemMediaPace`, and the registration in `App.axaml.cs` and `StartupSelection`. `Tmds.DBus.Protocol` in `THIRD-PARTY-NOTICES.md`.

**Acceptance criteria:**

- The port is `Publish`, `Clear`, and `CommandRequested`. View models do not reference Avalonia, a window handle, WinRT, D-Bus, or `OperatingSystem`.
- Windows registers the SMTC adapter. Linux registers the MPRIS adapter. macOS registers the null service. The null service accepts `Publish` and `Clear` and never raises a command.
- The operator window is the only bound window. `Bind` runs from that window's `Opened` handler. Linux needs no window.
- Story 45 keeps its own adapter. A system-media command does not click a thumbnail button.
- Playing, paused, stopped, a held image, and an empty playlist publish the state and the enables above. The title is the current row. Artist and album are empty.
- `Play` while playing does nothing. `Pause` while not playing does nothing. `Toggle`, `Stop`, `Next`, and `Previous` run that transport command once. `Seek` sets `CurrentTimeMs`. A held image and a stopped transport ignore seek.
- Position publishes immediately when the track or the state changes, and at most once a second while playing.
- A failed SMTC activation or a missing session bus does not throw. `Quit` does not exit the process.
- The target framework stays `net10.0`. Tests do not call `RoGetActivationFactory`, do not open a session bus, and do not open a window.

**Required tests:**

- Fakes only. No Avalonia window, no `combase`, and no D-Bus connection.
- The null service ignores publish and clear.
- Playing records `Playing`. A current audio row with `IsPlaying` false records `Paused`. Stopped, a held image, and an empty playlist record `Stopped`. A held image keeps its title and enables stop. An empty playlist disables every control. Artist and album are empty.
- A raised `Play` while paused runs toggle once. `Play` while playing does not. `Pause` while playing runs toggle once. `Pause` while stopped does not. `Toggle`, `Stop`, `Next`, and `Previous` run once. `Seek` sets the millisecond position. `Seek` on a held image does not. Closing the operator window clears the session.
- The SMTC decoder maps buttons 0, 1, 2, 6, and 7 to play, pause, stop, next, and previous. Buttons 3, 4, 5, 8, and 9 map to no command.
- The MPRIS map uses `Playing`, `Paused`, and `Stopped`, a length in microseconds, an artist array, `CanQuit` false, the bus name `org.mpris.MediaPlayer2.adoracion`, and the object path `/org/mpris/MediaPlayer2`. `Quit` and `Raise` produce no command.
- The pace publishes a track change immediately and holds a playing position inside the same second.

## Story 47 — Phone remote

**Branch:** `story/47-phone-remote`  
**Depends on:** 12, 27c, 37, 46

**User story:** As an operator, I want a switch in Settings that starts a remote on my phone, and a QR code I can scan so the phone opens that page.

**Description:** The desktop app runs a small local HTTP server. A fresh install does not listen. The only switch that starts it is a new Settings section, Remote Control. The phone opens the page in its browser. There is no phone app. mDNS is not this story.

The section is a sidebar page, id `remote`, placed after `playback` and before `screen`. The order is `folders`, `language`, `playback`, `remote`, `screen`, `appearance`, `text`, `wallpaper`, `updates`, `about`. Title key `Nav_RemoteControl`, English "Remote Control", Spanish "Control remoto". Icon `RemoteIcon`, a phone glyph on the 24-unit grid in `Icons.axaml`. `SettingsViewModel` takes an optional `RemoteSettingsViewModel`. Selecting the page sets `CurrentPage` to that view model. The test that lists nine page ids, and the headless test that treats the fourth sidebar item as Screen Selection, gain this page: ten items, and Screen Selection is the fifth.

`RemoteSettingsView.axaml` follows the view rules. Its switch is a `ToggleButton` with `Classes="pill"`, bound to `IsEnabled`. The default is off. The saved key is `SettingKeys.RemoteEnabled`. A port box edits `SettingKeys.RemotePort`. The default is `8765`. A saved port outside 1–65535 is `8765`.

- Off: nothing is listening, the access point is down, and the QR images, the address, and the passphrase are hidden. `QrPng` and `WifiQrPng` are null.
- On: the server starts. The page shows `AddressText` (for example `192.168.1.42:8765`), `UrlText`, and `QrPng` for that URL. When the laptop is not joined to Wi-Fi, it also shows `WifiQrPng`, the SSID, and the passphrase.
- Turning the switch off stops the server and the access point and hides both QR codes. The same stop runs when the process exits. A saved "on" starts the host when the operator window opens. The splash does not listen.
- Changing the port while the switch is on restarts the listener and replaces the token, so the old QR stops working.

![Phone remote](reference/web-remote.png)

**Host.** Started only by that switch. One BCL `HttpListener` in the App project. No ASP.NET package. It binds loopback and private IPv4 only (RFC 1918). A public address is not a listen address. Tests pass an explicit port and loopback, so they do not need 8765 to be free. A failed bind shows `HostError`, leaves the switch off, writes `RemoteEnabled` false, and does not throw.

`IRemoteControlHost` lives in `Adoracion.Core`:

- `Start` takes the port, the listen addresses, and the token. It returns whether it is listening and the error text when it is not.
- `Stop` closes the listener.
- `Publish` takes one `RemoteSnapshot`.
- `CommandReceived` reports a `RemoteCommand`.

The port has no `HttpListener` type. `RemoteControlSync` is created in `OpenAudience` with the operator window's `PlayerViewModel`, its `PlaylistViewModel`, the host, and `IUiScheduler`. It is not a second resolve of those view models. A command can arrive off the operator thread. The sync posts it through the scheduler before it runs a transport command. The test scheduler runs inline.

Each start generates an 8-character token from an alphabet without `0`, `O`, `1`, `l`, or `I`. The QR and the typed URL carry `?k=`. `GET /`, `POST /command`, and `GET /events` without that token are 404. The token is not logged, and it is not written to the settings store.

- `GET /` serves one self-contained HTML page from an embedded resource. No CDN, no external font, and no external icon file. The page is in the saved language. Its look is the phone mockup above. The app theme does not recolor it.
- `POST /command` takes one JSON object:
  - `{"command":"play"}`, `pause`, `toggle`, `stop`, `next`, `previous`
  - `{"command":"seek","positionMs":12000}`
  - `{"command":"setVolume","volume":40}` with `volume` from 0 to 100
  - `{"command":"playIndex","index":0}` with a zero-based row
  - `{"command":"shuffle","enabled":true}`
- A body that is not that JSON, and an unknown command, produce no command. Volume outside 0–100 is clamped. A negative or missing index does nothing.
- `GET /events` is a Server-Sent Events stream. Each event is one JSON snapshot: `state` (`playing`, `paused`, or `stopped`), `title`, `positionMs`, `durationMs`, `volume`, `shuffle`, and `rows`. A row is `index` (zero-based), `title`, `durationText`, and `current`. The row list is sent when it changes. Artist and album are absent, matching story 46. The page adds one to `index` when it draws the row number.

Commands use the story 46 guards, and story 37 and story 39 stay inside the transport:

- `play` runs `TogglePlayPauseCommand` only when playback is not running.
- `pause` runs it only when `IsPlaying` is true.
- `toggle` always runs it.
- `stop` runs `StopCommand`. The phone page has no stop button. The command still exists.
- `next` runs `PlayNextCommand`. `previous` runs `PlayPreviousCommand`.
- `seek` sets `CurrentTimeMs`. A held image, a stopped transport, and a duration of zero ignore seek.
- `setVolume` sets `Volume`.
- `playIndex` calls `PlayRowAsync` for that row. An index past the end does nothing. A missing file follows story 43: the dialog, the missing flag, and the playing row stays.
- `shuffle` sets `IsShuffleOn`.

`RemotePace` publishes immediately when the track, the state, the volume, the shuffle flag, or the row list changes. While playing, another position publish waits until a second has passed since the last one. Tests pass the clock.

**Access point.** Only while the switch is on and `IWirelessLink.IsStationAssociated` is false. Ethernet with a private address still shows that address as text. The hotspot does not remove it. While the access point is up, the URL QR uses the gateway the adapter reports, because a phone that just joined the access point reaches the gateway. The host listens on that gateway as well as on loopback and the other private addresses.

`IWirelessLink` reports `IsStationAssociated` and the private IPv4 addresses. `IWirelessAccessPoint.Start` returns the SSID, the passphrase, the gateway, and a failure reason. `Stop` brings the access point down. Both ports are faked in tests. A start that returns no gateway is a failure.

- SSID `DIRECT-Adoracion-` plus four digits. WPA2 passphrase, 10 characters, from the same alphabet as the token. The Wi-Fi QR text is `WIFI:T:WPA;S:<ssid>;P:<pass>;;`. The passphrase is not logged.
- Linux uses NetworkManager through `Tmds.DBus.Protocol`, which story 46 already references. The connection is an access point with shared IPv4 and a WPA-PSK key. Tmds types stay inside this adapter. Do not add a package.
- Windows tries the hosted-network API in `wlanapi` inside the adapter. Do not add a Windows target framework or WinRT. A failure sets `AccessPointError` and does not throw. Playback continues.
- macOS registers the unavailable adapter. The HTTP host still runs.
- Flatpak gains `--share=network` on the story 36 manifest so the LAN server works. Do not create that manifest in this story. The sandbox does not get NetworkManager or hostapd. `StartupSelection` names the unavailable access-point adapter when `FLATPAK_ID` is set, including on Linux.
- The access point stops when the switch turns off and when the process exits.
- Captive portal is best-effort, and only while the access point is up. A second listen on port 80 answers `/generate_204`, `/gen_204`, `/hotspot-detect.html`, `/connecttest.txt`, and `/ncsi.txt` with a redirect to the tokenized phone URL. Those paths are not served on the remote port. If port 80 cannot be bound, the Wi-Fi QR and the URL QR still show, and the page shows `Remote_Captive`: English "The browser will not open by itself. Scan the page code." and Spanish "El navegador no se abrirá solo. Escanee el código de la página."

**Phone page.** Fixed colors, copied from the reference picture. Background `#0B0E14`. One card, slightly lighter, large corner radius. Accent `#3B82F6` for the current row, the progress fill, and the play button.

- Header: a small blue music-note tile, the word Adoracion, a search button, and an overflow button.
- Search filters the list on the phone by title. It does not search the hymn library and sends no command.
- Overflow opens a volume slider. That is the only `setVolume` control. The main screen has no volume slider.
- List header: `Remote_UpNext` ("UP NEXT" / "A CONTINUACIÓN") and `Remote_Tracks` ("{0} Tracks" / "{0} pistas"). Each row shows the 1-based index, the hymn title, and the duration on the right. The current row is a blue rounded bar and replaces the index with three bars that animate on their own. Those bars do not follow audio levels, the same rule as story 44. Tapping a row sends `playIndex`.
- The second line under a row title, and the line under the big title, stay empty. The HTML source does not contain the words artist or album. `MediaFile` has neither, so the page does not invent them.
- Below the card: the current title, large and centered, then a seek bar with elapsed time on the left and duration on the right. Dragging or tapping the bar sends `seek`.
- Transport row, centered: shuffle, previous, a large circular play/pause button, next. Shuffle shows the on state when the session shuffle is on and sends `shuffle`. Play shows the play glyph while stopped or paused, and pause while `playing`. The repeat glyph is drawn and disabled. The player has no repeat mode, and the button sends no command.
- An empty playlist shows `0 Tracks`, no current title, and disables shuffle, previous, play, next, and seek.
- Stable ids for the test: `up-next`, `track-count`, `now-title`, `seek`, `elapsed`, `duration`, `search`, `volume`, and buttons `shuffle`, `previous`, `play`, `next`, `repeat`.

**Settings page.** Theme keys only. `QRCoder` (MIT, https://github.com/codebude/QRCoder) is referenced by `Adoracion.App` and listed in `THIRD-PARTY-NOTICES.md`. The view model exposes `UrlText` and `WifiPayload` as strings. `QrPng` and `WifiQrPng` are the PNG bytes. A converter registered in `App.axaml` turns those bytes into an image. Tests assert the strings, not the pixels. [docs/themes.md](themes.md) lists `IsEnabled`, `Port`, `AddressText`, `UrlText`, `QrPng`, `WifiQrPng`, `SsidText`, `PassphraseText`, `HostError`, and `AccessPointError` on `RemoteSettingsViewModel`.

**WPF sources:** none.

**Avalonia destination:** `IRemoteControlHost`, `IWirelessLink`, `IWirelessAccessPoint`, the snapshot, the command reader, and `RemotePace` in `Adoracion.Core`. `RemoteControlHost`, `RemoteControlSync`, `RemoteSettingsViewModel`, `RemoteSettingsView.axaml`, the Linux and Windows access-point adapters, and the registration in `App.axaml.cs` and `StartupSelection`. `RemoteIcon` in `Icons.axaml`. The phone page embedded in the App project. Keys in `resources/Languages.json`. `QRCoder` in `THIRD-PARTY-NOTICES.md`. The settings page row in `docs/themes.md`.

**Acceptance criteria:**

- The Remote Control switch defaults to off. Off leaves nothing listening and hides the QR, the address, and the passphrase. On starts the host and shows the URL QR. Off again stops the host and the access point.
- The sidebar lists `remote` after `playback`. The title is Remote Control, and the icon key is `RemoteIcon`.
- The host binds loopback and private IPv4 only. A missing or wrong token is a 404. The token is not stored.
- `play`, `pause`, `toggle`, `stop`, `next`, and `previous` follow the story 46 guards and run that transport command once. `seek` sets `CurrentTimeMs` and is ignored for a held image, a stopped transport, and a duration of zero. `setVolume` clamps to 0–100. `playIndex` starts that row. `shuffle` sets the session flag. An unknown command does nothing.
- Playing, paused, stopped, and a held image publish the story 46 states, plus the rows. Artist and album are absent. A playing position inside the same second is not published again.
- The served page has the ids above. `repeat` is disabled. The source does not contain artist or album.
- A station that is associated does not start an access point. No station starts the fake access point and shows the `WIFI:` payload. A failed start shows `AccessPointError` and still shows an ethernet address. The URL QR uses the gateway while the access point is up.
- Flatpak gets `--share=network` and the unavailable access-point adapter. A failed bind or a refused hotspot does not throw. The target framework stays `net10.0`.

**Required tests:**

- Loopback only. No Wi-Fi radio, no NetworkManager, no window, and no media engine. The settings sidebar test may open a headless window, as the existing page-list test does.
- A bad or missing token is refused. A known command becomes one transport call. `seek`, `setVolume`, and `playIndex` carry their numbers. `shuffle` sets the session flag. An unknown command does nothing.
- Playing, paused, stopped, and a held image publish the snapshot rules from story 46, plus the playlist rows. A playing position inside the same second is not published again. The served page contains `up-next`, the seek times, and the transport buttons, and it does not contain an artist or album string.
- With a station associated, the page shows the private address and does not start an access point. With no station, a fake access point starts and the page shows the Wi-Fi payload. A failed start shows the failure and still shows any ethernet address.
- The switch defaults to off. Turning it on starts the host and reveals the QR. Turning it off stops the host and the access point and hides the QR.
- The page ids include `remote` after `playback`. `RemoteIcon` resolves to a geometry.

## Story 48 — Mini player

**Branch:** `story/48-mini-player`  
**Depends on:** 12, 27b, 37, 43, 44

**User story:** As an operator, I want a small always-on-top player I can switch to, and an arrow that brings the operator window back.

**Description:** The WPF app has no mini player. This story adds one. It is a second window on the same `PlayerViewModel` and the same `PlaylistViewModel` the operator window already uses. It is not a second resolve of those view models. There is no new port. `Topmost` is Avalonia's hint. Do not add a Win32 `HWND_TOPMOST` call or a Wayland layer-shell. Windows, X11, Wayland, and macOS may stack the window differently. The audience window stays visible the whole time. It is not owned by the operator window, and this story does not hide it. The card does not paint video. The audience window and the operator preview stay the only video surfaces, and the `FrameReady` path is unchanged. Story 45 stays bound to the operator window. Story 46 does not move.

Opening the card hides the operator window. It does not close that window, so the playlist, the window position, and the preview stay. The return arrow shows the operator window where it was, activates it, and hides the card.

`PlayerViewModel` gains `IsMiniPlayerOpen`, `ShowMiniPlayerCommand`, and `ShowOperatorCommand`. `ShowMiniPlayerCommand` sets the flag. `ShowOperatorCommand` clears it. Neither command calls `IPlaybackService`. The view model does not reference Avalonia. The window code reads the flag and shows or hides the windows.

`PlaylistViewModel` gains two strings:

- `CountText`, from `Label_MiniPlayerCount`. English `{0} tracks`. Spanish `{0} pistas`. `{0}` is `Items.Count`.
- `NowPlayingTitle`. While a row is current, that row's `Title`. While stopped, `SelectedItem.Title`. Otherwise empty. `MediaFile` has no artist and no album. There is no second line under the title.

**Operator window.** `TransportBar` gains `PART_MiniPlayer`, last in the right-hand cluster of `TransportBarTheme`, after `PART_Volume`, so the default skin sits it at the bottom-right of the operator window. The icon is `PictureInPictureIcon`. The tooltip is `Tooltip_MiniPlayer`, English "Mini player", Spanish "Reproductor pequeño". The command is `ShowMiniPlayerCommand`.

**Window.** `MiniPlayerWindow` is created once in `OpenAudience`, beside the operator window, and kept for the life of that window. `desktop.MainWindow` stays the operator window. The card is a lookless `MiniPlayer` with `MiniPlayerTheme` in section 6 of `DarkTheme.axaml`. The window background is transparent. The card paints `PanelBackground`, a 1 px `BorderColor` outline, and `Radius_Window`. The playing row and the round play button use `Primary`. No hex in the view.

- `SystemDecorations="None"` and `WindowDecorations="None"`.
- `Topmost="True"`.
- `CanResize="False"`.
- `Size_MiniPlayerWidth` is 380, in section 4, so a skin can change the width. The row list fits about four rows and scrolls. When the current row changes, that row stays in view.
- `ShowInTaskbar="True"` while the card is showing, so the app keeps a taskbar button after the operator window hides. `ShowInTaskbar="False"` while the card is hidden, so it is not a second button.
- The header is `PART_DragArea`. Pressing it starts `BeginMoveDrag`, the same way `TitleBar` does. The first show sits 24 px in from the bottom-right of the work area on the screen that held the operator window. Hiding the card stores that `PixelPoint`. The next show uses the stored point, moved back inside the work area when the screen no longer contains it.
- The same `OperatorHotkeys` instance `OpenAudience` already builds is attached to the card, so playback keys keep working while the operator window is hidden.
- A window the operator window owns is hidden with it and shown again with it. Settings and the playlist dialog are owned windows. Hiding them does not call `Close`. `SettingsWindow` disposes its view model on `Closed`, so this path must not close it.
- `Closing` on the card cancels and runs `ShowOperatorCommand`. It does not quit. The operator window's close button is still how the app exits. That close, and app exit, close the card for real so a hidden card cannot keep `ShutdownMode.OnLastWindowClose` alive.

**Card, top to bottom.** The glow in the reference picture is the desktop behind the window.

- Header: the word Adoracion on the left, and `PART_Count` (`CountText`) on the right.
- `PART_Rows` lists `Items`. A row is the index, the title, and `DurationText`. The playing row binds `ShowsBars`: the index hides and the three bars from story 44 show, on a `Primary` highlight. Those bars animate on their own. They do not follow levels. A single click sets `SelectedItem`. A double-click calls `PlayRowAsync`. A drag does not reorder this list. There is no star, no remove button, and no type icon. A missing file still uses `MissingBackground`. `PlayRowAsync` is unchanged, including the story 43 missing-file dialog. An empty list shows `EmptyText`.
- A divider, then `PART_NowPlaying`: `NowPlayingTitle` only.
- `PART_Seek`: the slider bound two-way to `CurrentTimeMs`, with `Maximum` from the seek maximum the transport already uses. `PART_Elapsed` is `CurrentTimeText`. `PART_Duration` is `DurationText`. The seek row stays visible.
- Control row, left to right: `PART_Return` (`ReturnArrowIcon`, `ShowOperatorCommand`, tooltip `Tooltip_RestoreWindow`, English "Operator window", Spanish "Ventana del operador"), `PART_Previous`, `PART_PlayPause` (`Button.round-large`, `PlayArrowIcon` or `PauseIcon` from `IsPlaying`, `TogglePlayPauseCommand`), `PART_Next`, and `PART_Shuffle`. Shuffle is a `ToggleButton` bound two-way to `IsShuffleOn`, drawn with `ShuffleIcon`. There is no stop button and no volume slider on this card. Those stay on the operator transport. The reference picture draws the outward arrow in the left slot. The card uses `ReturnArrowIcon`, the opposite direction, because that button brings the operator window back.

`MiniPlayer`'s data context is `PlayerViewModel`. Playlist values are styled properties the window sets from the shared `PlaylistViewModel`, and the template reads them with `TemplateBinding`: `Items`, `NowPlayingTitle`, `CountText`, `IsShuffleOn`, `PreviousCommand`, and `NextCommand`. Previous and next are the playlist commands `TransportBar` already uses. This is the same split story 27b uses for previous and next.

The three icons are original `StreamGeometry` values in `Icons.axaml`, on the 24-unit grid. Do not copy them from an icon set. `PictureInPictureIcon` is a large window with a smaller window in the corner. `ReturnArrowIcon` points down and to the left. `ShuffleIcon` is two arrows that cross.

**Reference:**

![Mini player](reference/mini-player.png)

**WPF sources:** none.

**Avalonia destination:** `MiniPlayer`, `MiniPlayerWindow`, `MiniPlayerTheme`, `PART_MiniPlayer` on `TransportBar`, the three icons, `IsMiniPlayerOpen` and the two commands on `PlayerViewModel`, `CountText` and `NowPlayingTitle` on `PlaylistViewModel`, and the show/hide wiring in `OpenAudience`. Keys in `resources/Languages.json`. The `TransportBar` and `MiniPlayer` rows in `docs/themes.md`.

**Acceptance criteria:**

- `ShowMiniPlayerCommand` sets `IsMiniPlayerOpen` and hides the operator window without closing it. `ShowOperatorCommand` clears the flag, shows the operator window, and hides the card. Neither command calls the playback port.
- The audience window stays visible in both states.
- `PART_MiniPlayer` is the last control in the transport's right-hand cluster and uses `PictureInPictureIcon`. `PART_Return` uses `ReturnArrowIcon`.
- The card is borderless, topmost, and not resizable. It is in the taskbar only while it is showing.
- Closing the card restores the operator window and does not exit. Closing the operator window closes the card.
- An owned settings window that is open hides with the operator window and returns with it. Its `Closed` handler does not run.
- A row shows the index, the title, and the duration. The playing row shows `ShowsBars` and hides the index. `NowPlayingTitle` is that row while it is current, and the selected row while stopped. No binding path is `Artist` or `Album`.
- The control row is return, previous, play/pause, next, shuffle. Seek shows the elapsed time and the duration. Shuffle still writes the session flag.
- `docs/themes.md` lists `PART_MiniPlayer` on `TransportBar`, and the `MiniPlayer` parts and bindable names from this story.
- The new views follow the view rules.

**Required tests:**

- View model, with a fake playback port: `ShowMiniPlayerCommand` sets `IsMiniPlayerOpen` and does not call play, pause, stop, or seek. `ShowOperatorCommand` clears the flag and does not call the port. `NowPlayingTitle` is the current row while one is current, and the selected row while stopped. `CountText` follows `Items.Count`. Setting `IsShuffleOn` still writes the session flag.
- Headless: `PART_MiniPlayer` exists and its icon is `PictureInPictureIcon`. The card's `PART_Return` icon is `ReturnArrowIcon`. The card window has no system decorations, `Topmost` is true, and `CanResize` is false. `ShowInTaskbar` is true while the card is showing and false while it is hidden.
- Showing the card hides the operator window and leaves it unclosed. The return command shows the operator window and hides the card. An audience window opened beside them stays visible either way.
- Closing the card restores the operator window. Closing the operator window closes the card. A settings window shown with the operator window as owner is hidden and shown again, and it is not closed.
- A row shows the index, the title, and the duration. The playing row shows the bars and hides the index. The large title is that row. The control row order is return, previous, play/pause, next, shuffle.
- The view-rules scan passes for the new AXAML.

## Future: macOS

Not a current pull request. The ports from the Windows and Linux work stay as they are.

- Publish `osx-x64` and a signed `.app` when distribution is actually wanted.
- `IFileReveal` adapter using `open -R`.
- `IDriveSource` adapter for `/Volumes`.
- A native engine adapter (AVFoundation) that produces `VideoFrame`, and optional LibVLC macOS binaries inside the LibVLC adapter.
- There is no Flatpak equivalent.
- Story 45's no-op stays the thumbnail toolbar. There is no Dock button bar in that story.
- Story 46's no-op stays the system media port until this plan starts. The macOS adapter then fills `MPNowPlayingInfoCenter` and subscribes to `MPRemoteCommandCenter` (play, pause, toggle, next, previous, and change playback position) behind `ISystemMediaService`. Objective-C interop stays inside that adapter. There is no `net10.0-macos` target and no second project.

Do not start this work while stories 1–36 are open.
