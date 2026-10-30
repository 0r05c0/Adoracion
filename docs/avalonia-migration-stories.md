# Avalonia migration stories

Step-by-step backlog for porting [Adoracion](https://github.com/0r05c0/Adoracion) (`master`, WPF) onto this Avalonia solution. One feature, one branch, one pull request. A story is not done until its tests are in that same pull request.

Source of behavior: `https://github.com/0r05c0/Adoracion` branch `master`. Solution shape: [base_architecture.md](../base_architecture.md). Design rules that override that file: [AGENTS.md](../AGENTS.md). Current facts and the next story: [Memory.md](../Memory.md).

Stories 1–32 are the worship-player parity path. Stories 33 and 34 are lower priority. Story 36 follows story 35. macOS is a later plan at the bottom of this file. Do not start it while stories 1–36 are open.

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

Every engine delivers frames as a Core `VideoFrame` (width, height, stride, BGRA bytes). One Avalonia `VideoSurface` control paints them, on the operator window and on the audience window. No view references an engine library. `VideoView` and its floating-window overlay workaround are removed in story 15. Dependency injection registers the interface only. The composition root in `App.axaml.cs` may see the concrete adapter. View models and Core may not.

Do not add a generic SQL bus. Repository methods stay domain-shaped: `SavePlaylist`, `GetFavorites`, `GetSetting`. Another database or another video engine is a new adapter class, not an edit to playlist or transport rules.

Do not create separate Windows and Linux projects, and do not create the Avalonia mobile template (`Android`, `iOS`, `Browser`). A small OS branch uses `OperatingSystem.IsWindows()` or `OperatingSystem.IsLinux()` inside the adapter. `Adoracion.Core` has no AXAML. Avalonia's own template names a project Core and puts views there. Do not follow that naming.

Shared services are singletons. View models are transient. Only `App.axaml.cs` resolves the container. Do not use `Microsoft.Maui.Essentials`. It does not cover Linux.

## Media engines

- Windows default: Media Foundation through P/Invoke (Vortice.MediaFoundation), with calls guarded by `OperatingSystem.IsWindows()`. Do not use the WinRT `MediaPlayer`, because it needs a `-windows` target framework. The project stays one `net10.0` project.
- Linux default: GStreamer `playbin` with an `appsink`, through bindings or thin P/Invoke to `libgstreamer-1.0`.
- LibVLC is optional on both operating systems:
  - Windows ships it from the `VideoLAN.LibVLC.Windows` NuGet package (LGPL build), never the GPL build and never a VLC install. Publish `win-x64` only. Keep the plugins the app needs (codecs, demuxers, audio output, video callbacks) and drop the rest, such as skins, Lua, streaming, and visualizers. The binaries go in a `libvlc/` folder next to the app. The engine is available when that folder exists. The installer offers it as an optional component, unchecked by default. The portable zip includes it.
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

**Description:** `ISettingsStore` in Core, its in-memory fake in the test projects, and a SQLite adapter. Keys include language, logging, crossfade, media engine, theme name, theme mode, selected screen, overlay appearance keys, and the extra media-folder list. Import `UserSettings.json` once when the database has no row for that key. Database files go in the OS app-data directory, not the install directory and not the Music folder. If an old `settings.db` exists beside the executable and the app-data file does not, copy it once.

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

**Description:** `IFavoriteStore`, its fake, and a SQLite adapter. `favorites.db` is created in the same app-data directory as story 5. It is not next to the executable and not inside the hymns folder. If an old `favorites.db` already exists beside the executable and the app-data file does not, copy it once. Add, remove, and lookup are case-insensitive.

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

**Description:** `IPlaylistStore`, its fake, and a SQLite adapter. Save replaces items. List names. Load in `SortOrder`. Delete. Exists. Migrate the old schema that keyed items by playlist name to the schema that keys them by playlist id. The database file lives in app data, same as story 5. If an old `playlists.db` exists beside the executable and the app-data file does not, copy it once, then migrate it.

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

**Description:** In-memory session: insert, remove, clear, reorder, now-playing, next, previous, shuffle, and a missing-file flag. No SQL. Persistence is story 9. The session calls the store only when a later story asks it to save.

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
- Availability detection behind a small port so tests can fake it. Windows: the `libvlc/` folder next to the app. Linux: the system libvlc. Flatpak (`FLATPAK_ID` is set): LibVLC is not available.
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

**Description:** A borderless, rounded, centered card with an accent border. It shows the logo, the "Adoracion" title, a localized status line such as "Inicializando interfaz...", and an indeterminate progress bar. A splash view model exposes the status text. This story has no startup logic. Story 32 drives the splash during startup.

**Reference:** the target layout from the WPF app. Match the structure, not the exact pixels.

![Splash reference](reference/splash.png)

**WPF sources:** `SplashScreenWindow.xaml`

**Avalonia destination:** splash view and view model in `Adoracion.App`.

**Acceptance criteria:**

- The card shows the logo, title, status line, and progress bar.
- The status text comes from the language file, with a fallback when the key is missing.
- The view model does not reference Avalonia.

**Required tests:**

- View model: the status text changes, and a missing key falls back.
- Headless: the logo, title, status, and progress bar exist.

## Story 27b — Player layout

**Branch:** `story/27b-player-layout`  
**Depends on:** 16, 19, 20, 21, 22, 25

**User story:** As an operator, I want the operator window to look like the WPF player I already know.

**Description:** Restyle `MainWindow.axaml` to match the reference. This story changes layout and bindings to existing view models only. It adds no new behavior.

- A borderless window with a custom title bar: logo, display picker, settings button, and minimize, maximize, and close buttons. Maximize uses the work-area rule from story 25.
- Library tabs Himnos, Favoritos, and USB, with an add-tab button and a search box that has a clear button.
- A playlist header with the title, folder and save icons, and buttons labelled Fundido, Aleatorio, and Limpiar lista.
- Playlist columns #, name, type, duration, and actions, and an empty state.
- A full-width seek bar, a preview tile, transport buttons, and a volume control.

**Reference:** the target layout from the WPF app. Match the structure, not the exact pixels.

![Player reference](reference/player.png)

**WPF sources:** `Main.xaml`

**Avalonia destination:** `src/Adoracion.App/Views/MainWindow.axaml`, `LibraryView.axaml`, and `PlaylistView.axaml`.

**Acceptance criteria:**

- Every region and control in the reference exists and is bound to an existing command or property.
- The window can be moved, minimized, maximized to the work area, and closed from the custom title bar.
- The empty playlist shows the empty-state text.

**Required tests:**

- Headless: each named region and control exists and is bound to the existing command or property.
- Headless: the empty-state text is visible when the playlist is empty.

## Story 27c — Settings layout

**Branch:** `story/27c-settings-layout`  
**Depends on:** 6, 19

**User story:** As an operator, I want one settings window with a sidebar of pages.

**Description:** A settings window shell with a left sidebar: logo and the pages Carpetas de Medios, Idioma, Selección de Pantalla, Apariencia, Texto y Fondo, Actualizaciones, and Acerca de. The selected page appears in the content area. Pages are placeholders until stories 28–31 and 33 fill them in. The settings button from story 27b opens this window. A navigation view model holds the page list and the selected page, and does not reference Avalonia.

**Reference:** the target layout from the WPF app. Match the structure, not the exact pixels.

![Settings reference](reference/settings.png)

**WPF sources:** `SettingsWindow.xaml` layout

**Avalonia destination:** settings window and navigation view model in `Adoracion.App`.

**Acceptance criteria:**

- The sidebar lists every page in the WPF order, with localized names.
- Selecting a page shows that page in the content area.
- The settings button on the operator window opens the window.

**Required tests:**

- View model: the page order, a default page, and selection changes.
- Headless: the sidebar lists every page, and selecting a page swaps the content.

## Story 27 — Themes

**Branch:** `story/27-themes`  
**Depends on:** 5, 27a, 27b, 27c

**User story:** As an operator, I want light mode, dark mode, and a named accent.

**Description:** Map `ThemeMode` and `ThemeName` to Avalonia theme variants. Unknown names fall back to the default accent. Themes restyle the layouts from stories 27a, 27b, and 27c, so this story starts after they land.

**WPF sources:** `Themes/LightTheme.xaml`, `Themes/DarkTheme.xaml`, `ApplyThemeByNameAndMode` in `SettingsWindow.xaml.cs`

**Avalonia destination:** App theme resources and a small resolver.

**Acceptance criteria:**

- Light and dark both resolve.
- An unknown accent name resolves to the default and does not throw.

**Required tests:**

- Resolver table: light, dark, known accent, unknown accent.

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
**Depends on:** 25, 27, 28

**User story:** As an operator, I want to pick the audience screen and the theme from settings.

**Description:** Screen dropdown from `IDisplayLayout`. One screen disables the dropdown. Theme mode and accent use story 27. The saved screen id is the `SelectedScreen` setting.

**WPF sources:** `InitializeScreenDropdown`, `ScreenDropdown_SelectionChanged`, theme handlers in `SettingsWindow.xaml.cs`

**Avalonia destination:** display and theme pages.

**Acceptance criteria:**

- Choosing a screen persists its id.
- With one screen, the control is disabled and the audience stays on that screen.

**Required tests:**

- Fake display list: two screens select and persist, one screen disables, missing id falls back.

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
- Flatpak (`FLATPAK_ID` is set): the update check is off, because Flatpak updates the app.

**WPF sources:** `Services/UpdateCheckerService.cs`, `Services/IGitHubService.cs`

**Avalonia destination:** Core version compare, fakeable release port, optional Windows apply adapter.

**Acceptance criteria:**

- A higher tag is an update. An equal or lower tag is not.
- A tag may start with `v`.
- The apply adapter is not called by the compare method.
- No check runs inside Flatpak. No apply runs on Linux.

**Required tests:**

- Version table: older, equal, newer, `v` prefix, and a thrown client that becomes "no update".
- Fake environment: Flatpak skips the check, plain Linux notifies without apply, Windows offers apply.

## Story 34 — Visualizer

**Priority:** later  
**Branch:** `story/34-visualizer`  
**Depends on:** 12, 24

**User story:** As an operator, I want a simple audience visualizer while audio plays.

**Description:** Visualizer state on the playback port. No audio device in tests. The view shows the state. It does not read engine audio callbacks from the view model.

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
- `finish-args`: `--share=ipc`, `--socket=x11`, `--device=dri`, and `--socket=pulseaudio`. Use `--socket=x11`, not `fallback-x11`: Avalonia runs on X11 by default, including through XWayland on Wayland desktops, and with `fallback-x11` a Wayland session gets no X11 socket and the app cannot start. Revisit this if the app adopts the early-stage `Avalonia.Wayland` backend.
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
- The manifest does not grant `host` or all of `home`.
- The bundle contains no LibVLC.
- The license files are under `/app/share/licenses/<app-id>/`.

**Required tests:**

- The `flatpak-builder` CI job is the test. The pull request is red when the bundle does not build.
- `appstreamcli validate` passes on the metainfo, including the project license.

## Future: macOS

Not a current pull request. The ports from the Windows and Linux work stay as they are.

- Publish `osx-x64` and a signed `.app` when distribution is actually wanted.
- `IFileReveal` adapter using `open -R`.
- `IDriveSource` adapter for `/Volumes`.
- A native engine adapter (AVFoundation) that produces `VideoFrame`, and optional LibVLC macOS binaries inside the LibVLC adapter.
- There is no Flatpak equivalent.

Do not start this work while stories 1–36 are open.
