# Themes

Adoracion can wear a theme the way old Winamp could wear a skin. A theme changes colors, sizes, corner radius, icons, and where buttons and panels sit. You do not need to be a developer to make one. You copy a file, change the lines you care about, and delete the rest.

Install a theme only from a source you trust. A theme is a XAML file. The app loads it from your own themes folder and can create the controls that file names. The app never downloads a theme for you.

## Where themes live

User themes sit next to the app's settings database, in a `Themes` folder:

- Windows: `%LOCALAPPDATA%\Adoracion\Themes`
- Linux: `~/.local/share/Adoracion/Themes`
- Flatpak: the sandbox's local application data, usually `~/.var/app/<app id>/data/Adoracion/Themes`

Each theme is its own folder. Put one `.axaml` file in that folder for each mode the theme supports (Dark, Light, or both). The app creates the `Themes` folder the first time it starts. Story 31 adds an **Open themes folder** button on the settings page. That button creates the folder if it is missing and opens it in the file manager.

The built-in files live in the repository, not in that folder:

- `src/Adoracion.App/Themes/DarkTheme.axaml` is the complete base. It is always loaded.
- `src/Adoracion.App/Themes/LightTheme.axaml` replaces the palette for light mode.
- `src/Adoracion.App/Themes/Icons.axaml` holds the default icon shapes.
- `docs/themes/examples/CompactVertical/CompactVertical.axaml` is a sample skin. It is not installed for you.

The app loads Fluent, then the icons, then `DarkTheme.axaml`, then one override. Anything the override leaves out stays as it is in the base.

## How to start

1. Copy `DarkTheme.axaml` into a new folder under your themes folder. Name the file however you like, as long as it ends in `.axaml`.
2. Change the three metadata lines. Keep each value on one line, in this form: `<x:String x:Key="ThemeName">My Theme</x:String>`.
   - `ThemeName` is the name you will pick in settings.
   - `ThemeAuthor` is your name. If you delete it, the app shows Unknown.
   - `ThemeMode` is `Dark` or `Light`.
3. Delete every section you do not want to change. A missing key falls back to the dark base.
4. Restart is not required after story 27. Choosing the theme applies it. Until the picker lands in story 31, a test or a saved setting named `ThemeName` and `ThemeMode` selects it.

Changing a color in section 2 recolors the app. The brushes in section 3 follow those colors, so you do not copy section 3 unless you want a brush that does not follow the palette. The transport card gradient `DisplayInfoBackground` is one of those.

Avalonia 12 does not allow a `ControlTheme` as a direct child of the root `<Styles>`. Put layout templates in `<Styles.Resources>`, as the sample skin does.

## Section 2 — palette

These are the colors. Change one to recolor everything that uses it.

| Key | What it changes |
| --- | --- |
| `Palette_Primary` | Buttons, the current row, selected settings, the word Adoracion |
| `Palette_OnPrimary` | Text and icons that sit on a primary button |
| `Palette_Background` | The window background |
| `Palette_Surface` | Panels and rows |
| `Palette_Hover` | The color under the pointer |
| `Palette_Border` | Outlines |
| `Palette_TextStrong` | Main text |
| `Palette_TextSoft` | Secondary text |
| `Palette_TextFaint` | Captions and empty-state text |
| `Palette_Danger` | Delete and close |
| `Palette_MissingBackground` | A playlist row whose file is missing |
| `Palette_MissingForeground` | The text on that missing row |

## Section 3 — names used by the windows

Views use these names, not the palette names. Each brush follows the palette, except the gradient, `SettingsPageBackground`, and `AudienceBackground`.

| Key | Follows | Where it shows |
| --- | --- | --- |
| `AppBackground` | `Palette_Background` | Operator window |
| `AudienceBackground` | a literal black, not the palette | The audience window and the transport miniature. The area a picture or a video does not cover stays black in light mode |
| `SettingsPageBackground` | a literal, not the palette | Settings window and page. Dark is `#111521`. Light is `#f6f6f8`. The sidebar stays `PanelBackground` |
| `PanelBackground` | `Palette_Surface` | Cards, menus, the settings sidebar |
| `MiniPlayerGlassBackground` | `Palette_Surface` at 72% opacity | The mini player card on a machine above the low-RAM line |
| `ItemBackground` | `Palette_Surface` | List rows |
| `HoverBackground` | `Palette_Hover` | Pointer over a row or button |
| `Primary` | `Palette_Primary` | Primary buttons and accents |
| `OnPrimary` | `Palette_OnPrimary` | Content on a primary button |
| `TextPrimary` | `Palette_TextStrong` | Titles and row names |
| `TextSecondary` | `Palette_TextSoft` | Subtitles |
| `TextMuted` | `Palette_TextFaint` | Status and empty text |
| `BorderColor` | `Palette_Border` | Outlines |
| `Danger` | `Palette_Danger` | Destructive buttons |
| `MissingBackground` | `Palette_MissingBackground` | Missing playlist rows |
| `MissingForeground` | `Palette_MissingForeground` | Text on those rows |
| `VisualizerBar` | `Palette_Primary` | The bars in the transport card |
| `MiniVisualizerBar` | `Palette_OnPrimary` | The three bars on the playing playlist row |
| `DisplayInfoBackground` | a gradient, not the palette | The transport visualizer card. Dark runs `#02003A` to `#00000e`. Light runs `#000000` to `#026957`. |
| `PrimaryColor` | the primary color, for animation | Motion that needs a color rather than a brush |
| `OnPrimaryColor` | the on-primary color | The same, for content on primary |
| `TextSecondaryColor` | the soft text color | The same, for secondary text |

## Section 4 — sizes and shapes

| Key | What it changes |
| --- | --- |
| `Size_PlayerControl` | Previous, stop, and next |
| `Size_LargeButton` | Play and pause |
| `Size_MiniButton` | Small icon buttons, including the title bar |
| `Size_PillButton_Height` | Pill buttons and the crossfade and shuffle switches |
| `Size_PlayIcon` | The icon inside play and pause |
| `Size_Icon` | Every other icon |
| `Size_TitleBar_Height` | The operator title bar |
| `Size_Sidebar_Width` | The settings sidebar |
| `Radius_Small` | Rows and menu items |
| `Radius_Control` | Text boxes, combo boxes, and tabs |
| `Radius_Card` | Cards, the splash, and panels |
| `Radius_Pill` | Crossfade, shuffle, clear, and the other pills. The v1 corner is 12 |
| `Spacing_Panel` | Padding inside a panel |
| `FontSize_Title` | Page and splash titles |
| `FontSize_Body` | Ordinary text |
| `FontSize_Caption` | Captions and column headers |
| `FontSize_TimeRemaining` | The time still to play, above the transport bars |
| `FontSize_TrackTitle` | The playing file name between the seek bar and the visualizer |
| `Size_VisualizerCardWidth` | The width of the transport level card and of the small preview |
| `Size_VisualizerCardHeight` | The height of the transport level card and of the small preview |
| `Size_VisualizerBarWidth` | One bar in the transport card |
| `Size_VisualizerBarHeight` | The full height of those bars |
| `Size_VisualizerBarGap` | The space between bars, on the card and on a row |
| `Size_MiniVisualizerBarWidth` | One of the three bars on the playing row |
| `Size_MiniVisualizerBarHeight` | The full height of those three bars |
| `Radius_VisualizerBar` | The corner radius of a level bar |
| `Size_MiniPlayerWidth` | The width of the mini player card |
| `Size_MiniPlayerListHeight` | The height of the mini player row list, about four rows |
| `Size_Swatch` | A color cell on the text page |
| `Size_ColorChip` | The color square in a hex field |
| `Size_ColorPickerWidth` | The hex field that opens the color picker |
| `Size_ColorPickerPanelWidth` | The floating color picker panel |
| `Size_ColorPickerSvHeight` | The saturation square in the color picker |
| `Size_ColorPickerHueHeight` | The hue bar in the color picker |
| `Size_ColorPickerThumb` | A color picker handle |

## Section 5 — control classes

A window asks for a look by adding a class, for example `Classes="pill"`. You can restyle the class in your theme. Hover, pressed, disabled, checked, and selected states use the same class with `:pointerover`, `:pressed`, `:disabled`, `:checked`, or `:selected`.

| Class or control | Where it appears |
| --- | --- |
| `Button.round-large` | Play and pause |
| `Button.player-control` | Previous, stop, and next |
| `Button.pill` and `ToggleButton.pill` | Clear, crossfade, shuffle, and other pills. Off uses the surface fill, a border, and semibold secondary text. On uses the primary fill and on-primary text |
| `Button.primary` | The filled action on a settings page, such as save and add folder |
| `Button.icon` | Icon buttons such as settings, open, and save |
| `Button.mode` | Light and dark cards on the appearance page. Add `selected` on the current mode |
| `Button.swatch` | A color cell on the text page. Add `selected` on the current color |
| `TextBlock.value` | The number at the end of a text-page slider label |
| `ToggleSwitch.settings` | A settings switch that shows On or Off |
| `Button.pos` | One cell of the overlay-position monitor. Add `selected` on the current cell |
| `Button.icon.danger` | Close and delete |
| `Button.primary` | The filled button on the save and open playlist dialog |
| `Slider.flat` | The seek bar and the volume slider |
| `TextBox.search` | Library search. Add `duplicate` when a playlist name is already saved |
| `TextBox.field` | A text box on a settings page. Add `invalid` when the media-folder path is not a folder |
| `ComboBox` and `ComboBoxItem` | The display picker and settings dropdowns |
| `ComboBox.plain` | A dropdown drawn inside `Border.icon-field` |
| `TabItem` | Tab headers |
| `ScrollBar` | Every list |
| `ContextMenu` and `MenuItem` | Row menus |
| `ToggleSwitch` | Settings switches |
| `ListBoxItem.playlist` | A playlist row. Add `current` on the row that is playing |
| `ListBoxItem.sidebar` | A library row |
| `ListBoxItem.preview` | A short row in a dialog |
| `ListBoxItem.settings-nav` | A settings page in the sidebar. The selected row uses `Primary` for the text and the icon, in semibold, with no fill. The pointer fills the row with `Primary` and `OnPrimary` |
| `Border.column-header` and `TextBlock.column-header` | Playlist column titles, and the shortcut table headings |
| `Border.card` | The splash card and the settings cards |
| `Border.card.preview` | The operator preview, small on the transport or large under the library. The fill stays `AudienceBackground`, so a light card color does not cover the picture |
| `Border.keycap` | A key name on the playback shortcut list |
| `LevelBar.level-bar` | One bar in the transport card. `Scale` comes from each `CardBars` item. The fill grows from the vertical center |
| `Border.mini-level-bar` | One of the three bars on the playing playlist row. Add `a`, `b`, or `c` for that bar's animation |
| `Border.icon-field` | A settings dropdown with a leading icon |
| `Border.monitor` | The overlay-position grid |
| `Border.panel` | The library and playlist panels |
| `Border.playlist-row.missing` | A playlist row whose file is missing |
| `TextBlock.title` | Page and splash titles |
| `TextBlock.section` | A heading inside a settings page |
| `TextBlock.field` | The label above a settings control |
| `TextBlock.subtitle` | The line under a page title |
| `TextBlock.muted` | Status lines and empty states |
| `HyperlinkButton` | Links in settings |
| `PathIcon` | Every icon |
| `Path.library-spin` | The arc that spins while a library tab is scanning. It uses `LoadingIcon` |

## Skinnable controls

These controls have no layout of their own. The theme's `ControlTheme` decides where the parts sit. The theme key is the control name plus `Theme`, and the window binds it with `Theme="{DynamicResource TransportBarTheme}"`. A part name starts with `PART_`. You may leave a part out. The control ignores a missing part.

Bindings use the names below. Renaming one breaks skins that already use it.

| Control | Theme key | Parts | Names a skin can bind |
| --- | --- | --- | --- |
| `OperatorLayout` | `OperatorLayoutTheme` | `PART_TitleBarSlot`, `PART_LibrarySlot`, `PART_PlaylistSlot`, `PART_TransportSlot`, `PART_LibraryPreview` | `TitleBarContent`, `LibraryContent`, `PlaylistContent`, `TransportContent`. `PART_LibraryPreview` is the large preview under the library. It is shown when `ShowLargePreview` is true, and a click on it runs `TogglePreviewCommand`. The library list keeps the space above it. While the audience is idle, the preview shows the idle wallpaper and verse. `PART_LibraryPreviewBezel` is the rounded frame drawn over that picture |
| `TitleBar` | `TitleBarTheme` | `PART_DragArea`, `PART_Logo`, `PART_DisplayPicker`, `PART_Settings`, `PART_Minimize`, `PART_Maximize`, `PART_Close` | `MinimizeCommand`, `MaximizeCommand`, `CloseCommand`, `OpenSettingsCommand`, `Screens`, `SelectedScreen` |
| `TransportBar` | `TransportBarTheme` | `PART_Seek`, `PART_NowPlaying`, `PART_Levels`, `PART_Preview`, `PART_PreviewBezel`, `PART_Previous`, `PART_PlayPause`, `PART_Stop`, `PART_Next`, `PART_Volume`, `PART_Mute`, `PART_MiniPlayer` | `TogglePlayPauseCommand`, `StopCommand`, `IsPlaying`, `CurrentTimeMs`, `DurationMs`, `CurrentTimeText`, `DurationText`, `RemainingText`, `CardTimeText`, `ToggleCardTimeCommand`, `CardBars`, `Volume`, `IsMuted`, `ToggleMuteCommand`, `ShowMiniPlayerCommand`, `MiniPlayerTip`, `NowPlayingTitle`. Previous and next are `PreviousCommand` and `NextCommand` on the control. `PART_NowPlaying` is the playing file name, between the seek bar and the visualizer. It is empty while playback is stopped. `PART_Levels` is the card with the card time and the bars. It uses `DisplayInfoBackground`. The bars grow from the center. A click anywhere on the card runs `ToggleCardTimeCommand`, which switches `CardTimeText` between the time already played and the time still to play. Each `CardBars` item has `Scale`. A playlist row that is playing binds `ShowsBars` in place of `Index`. The three bars animate in the theme. `PART_MiniPlayer` is the last control in the right-hand cluster and opens the mini player. `IsPreviewExpanded` and `TogglePreviewCommand` move the preview. `ShowMiniature` hides both previews when it is false. `ShowSmallPreview` is the small transport preview, and `ShowLargePreview` is the large library preview. A click on `PART_Preview` runs that command. `PART_Preview` sits immediately to the right of `PART_Levels` and uses `Size_VisualizerCardWidth` and `Size_VisualizerCardHeight`, the same size as that card. `PART_PreviewBezel` is the rounded frame drawn over the picture. While the preview is expanded, `PART_Preview` is hidden and `PART_LibraryPreview` shows the same picture at the width of the library column. A second click puts the small preview back beside the level card. While the audience is idle, both previews show the idle wallpaper and verse. |
| `MiniPlayer` | `MiniPlayerTheme` | `PART_Chrome`, `PART_DragArea`, `PART_Preview`, `PART_Count`, `PART_Rows`, `PART_NowPlaying`, `PART_Seek`, `PART_Elapsed`, `PART_Duration`, `PART_Return`, `PART_Previous`, `PART_PlayPause`, `PART_Next`, `PART_Shuffle` | `TogglePlayPauseCommand`, `IsPlaying`, `CurrentTimeMs`, `SeekMaximumMs`, `CurrentTimeText`, `DurationText`, `ShowOperatorCommand`, `RestoreTip`, `ShowMiniature`. Playlist values are on the control: `Items`, `SelectedItem`, `NowPlayingTitle`, `CountText`, `EmptyText`, `IsEmpty`, `IsShuffleOn`, `PreviousCommand`, `NextCommand`, `UsesGlass`. A row has `Index`, `Title`, `DurationText`, `ShowsBars`, and `IsMissing`. `ShowsBars` hides the index and shows the three animated bars. There is no artist and no album. `PART_Preview` is shown when `ShowMiniature` is true, and it paints the same picture as the operator miniature. `PART_Chrome` clips that preview to the card corner radius. `PART_Return` uses `PictureInPictureIcon`, the same icon that opens the card. `UsesGlass` is true above the low-RAM line: `PART_Chrome` then uses `MiniPlayerGlassBackground`. A machine under that line keeps `PanelBackground`. |
| `PlaylistToolbar` | `PlaylistToolbarTheme` | `PART_Title`, `PART_FileActions`, `PART_Open`, `PART_Save`, `PART_Crossfade`, `PART_Shuffle`, `PART_Clear` | `TitleText`, `OpenPlaylistCommand`, `SavePlaylistCommand`, `OpenTip`, `SaveTip`, `IsCrossfadeOn`, `CrossfadeText`, `CrossfadeTip`, `IsShuffleOn`, `ShuffleText`, `ShuffleTip`, `ClearCommand`, `ClearText`, `ClearTip`. The default template keeps the note and the playlist label in `PART_Title`, and open and save together in `PART_FileActions`, with a wider gap between those two groups. |
| `PlaylistFileDialog` | `PlaylistFileDialogTheme` | `PART_Title`, `PART_Close`, `PART_NameLabel`, `PART_Name`, `PART_ClearName`, `PART_Selector`, `PART_Delete`, `PART_Duplicate`, `PART_ItemsLabel`, `PART_Preview`, `PART_Cancel`, `PART_Accept` | `TitleText`, `IsSaveMode`, `IsOpenMode`, `NameLabel`, `Name`, `NameTaken`, `NamePlaceholder`, `ClearNameCommand`, `FilteredNames`, `SelectedName`, `FilterText`, `SelectPlaceholder`, `DeleteCommand`, `DeleteTip`, `DuplicateText`, `ItemsLabel`, `Preview`, `RemovePreviewCommand`, `RemoveTip`, `CancelText`, `AcceptText`, `AcceptCommand`. A preview row has `Title`. |
| `ColorPicker` | `ColorPickerTheme` | `PART_Field`, `PART_Chip`, `PART_HexLabel`, `PART_Popup`, `PART_Panel`, `PART_Sv`, `PART_SvHue`, `PART_SvThumb`, `PART_Hue`, `PART_HueThumb`, `PART_DropChip`, `PART_Hex` | `Color` and `IsDropDownOpen` on the control. `PART_Field` opens `PART_Popup`. `PART_Panel` is the floating picker. `PART_Sv` sets saturation and value. `PART_Hue` sets the hue. `PART_Hex` accepts a hex color, with or without the hash |
| `SettingsShell` | `SettingsShellTheme` | `PART_Sidebar`, `PART_Content` | `Pages`, `SelectedPage`, `CurrentPage`, `SettingsCaption`. A page has `Title` and `IconKey`. The placeholder page has `Title` and `Description`. The playback page is a `PlaybackSettingsPage` whose `Settings` is the general settings page. That page lists `ShortcutsTitle`, `ShortcutKeyHeader`, `ShortcutActionHeader`, and `Shortcuts`. Each shortcut has `Key` and `Action`. It also binds `CrossfadeForwardLabel`, `CrossfadeForwardMs`, and `CrossfadeForwardText` for the forward skip on next, from 0 to 10000 milliseconds. It binds `CapVideo720Label`, `CapVideo720`, and `CanChangeCapVideo720` for the 720p engine cap. A machine under 5 GB shows that switch checked and disabled. It binds `ShowMiniatureLabel` and `ShowMiniature` for the operator preview. A missing saved value leaves the preview shown. The wallpaper page is a `WallpaperSettingsPage` whose `Settings` is the text draft, and its sidebar icon is `ImageIcon`. The remote page is a `RemoteSettingsViewModel` with `IsEnabled`, `Port`, `IsMdnsEnabled`, `MdnsLabel`, `IsAccessPointEnabled`, `AccessPointLabel`, `ShowAccessPointOption`, `WifiDirectTitle`, `ControlConnectionTitle`, `NoNetworkNotice`, `CanUseRemoteControl`, `ShowNoNetworkNotice`, `AddressText`, `UrlText`, `PairPinButtonLabel`, `CreatePairPinCommand`, `PairPinLabel`, `PairPinText`, `PairPinExpiresText`, `ShowPairPin`, `WifiPayload`, `QrPng`, `WifiQrPng`, `SsidText`, `PassphraseText`, `HostError`, `AccessPointError`, and `CaptiveText`. `ShowAddress`, `ShowQr`, `ShowWifi`, `ShowPassphrase`, `ShowHostError`, `ShowAccessPointError`, and `ShowCaptive` show those parts. Its sidebar id is `remote` and its icon is `RemoteIcon`. The updates page is an `UpdatesSettingsViewModel` with `Title`, `Description`, `CheckText`, `CheckCommand`, `InstallText`, `InstallCommand`, `ShowInstall`, `StatusText`, `ShowStatus`, `FlatpakText`, `ShowFlatpakNote`, `ReleaseLinkText`, `ReleaseAddress`, `ShowReleaseLink`, `ShowProgress`, `Progress`, and `ProgressText`. Language, logging, crossfade, crossfade forward, the media engine, the audience screen, and a theme choice are stored when the selection changes. The mouse wheel selects the next or previous page, and leaves the wheel alone when it is over a slider or a scroller that can still move. |

This sample stacks play above stop. The same idea moves any other part: put the named parts in the order and place you want.

```xml
<ControlTheme x:Key="TransportBarTheme" TargetType="controls:TransportBar">
  <Setter Property="Template">
    <ControlTemplate>
      <StackPanel>
        <Button Name="PART_PlayPause" Command="{Binding TogglePlayPauseCommand}"/>
        <Button Name="PART_Stop" Command="{Binding StopCommand}"/>
      </StackPanel>
    </ControlTemplate>
  </Setter>
</ControlTheme>
```

`docs/themes/examples/CompactVertical/CompactVertical.axaml` does that, puts the playlist on the left, and turns the primary color green.

The control types need this namespace on the root when the file is loaded from your themes folder:

`xmlns:controls="clr-namespace:Adoracion.App.Controls;assembly=Adoracion.App"`

## Icons

`Icons.axaml` holds one `StreamGeometry` per icon. A theme replaces an icon by defining the same key again.

```xml
<StreamGeometry x:Key="PlayArrowIcon">M8,5 L19,12 L8,19 Z</StreamGeometry>
```

The keys are `AppIcon`, `DesktopWindowsIcon`, `ExpandMoreIcon`, `MonitorIcon`, `LayoutIcon`, `SettingsIcon`, `MinimizeIcon`, `MaximizeIcon`, `CloseIcon`, `SkipPreviousIcon`, `PlayArrowIcon`, `StopIcon`, `SkipNextIcon`, `VolumeDownIcon`, `VolumeUpIcon`, `VolumeMuteIcon`, `PauseIcon`, `FolderIcon`, `LanguageIcon`, `PaletteIcon`, `InfoIcon`, `DeleteIcon`, `AddIcon`, `LightModeIcon`, `DarkModeIcon`, `SearchIcon`, `SaveIcon`, `UpdateIcon`, `FolderOpenIcon`, `MusicNoteIcon`, `StarFilledIcon`, `StarOutlineIcon`, `USBIcon`, `ImageIcon`, `QuestionMarkIcon`, `ClapperboardIcon`, `ContrastIcon`, `PictureInPictureIcon`, `ReturnArrowIcon`, `ShuffleIcon`, and `LoadingIcon`. `PictureInPictureIcon` is a large window with a smaller window in the corner. `ReturnArrowIcon` points down and to the left. `ShuffleIcon` is two arrows that cross. `LoadingIcon` is the open arc that spins on a library tab while that folder is scanned.

Windows draw them with `<PathIcon Data="{DynamicResource PlayArrowIcon}"/>`.
