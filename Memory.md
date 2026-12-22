# Memory

Durable facts for the Avalonia port. Update this file when a story merges: what landed, and the next story id.

## Mission

Port WPF Adoracion to this Avalonia app. One feature per pull request, with tests in that same pull request. The backlog is [docs/avalonia-migration-stories.md](docs/avalonia-migration-stories.md). Agent rules are [AGENTS.md](AGENTS.md).

## Repos

- Source behavior: https://github.com/0r05c0/Adoracion branch `master`.
- Work happens in this workspace.

## Decisions

- CUPID is the design rule. An interface exists only when a second implementation or a test double needs it. No MediatR.
- Repository ports. SQLite is the first database adapter. `settings.db`, `playlists.db`, and `favorites.db` live in the OS app-data directory, not the install directory and not the Music folder.
- Native engine by default: Media Foundation on Windows (Vortice P/Invoke, not WinRT), GStreamer on Linux. LibVLC is optional. On Windows it comes from the LGPL `VideoLAN.LibVLC.Windows` package in `libvlc/`, an optional installer component. Linux uses the system libvlc. Flatpak has no LibVLC.
- Every engine delivers a Core `VideoFrame`, painted by one `VideoSurface` control. `VideoView` and `VLCViewer` go away in story 15. Engine types stay inside their adapter. View models do not reference Avalonia.
- The media engine selector lives on Settings: general (story 28). A missing LibVLC falls back to Native.
- License is GPL-3.0-or-later. `LICENSE` and `THIRD-PARTY-NOTICES.md` land in story 1. A new package updates the notices in the same pull request.
- CI runs `dotnet test` on Windows and Ubuntu from story 1. Story 35 adds a publish workflow for `win-x64` and `linux-x64`. The `osx-x64` runtime identifier stays in the project and is not published. The test workflow uses the .NET 10 SDK already on the GitHub image. `actions/setup-dotnet` on Windows starts `pwsh -Sta` again to confirm that SDK, and that process sometimes exits with `SynchronizationLockException` before tests run. The `punycode` line in that log is a Node deprecation warning.
- OS ports for file reveal, drives, and displays. One desktop project. No separate Windows or Linux projects.
- The default hymns library is `Adoracion` under the user's Music folder. It is a fixed, non-deletable row on the Settings folders tab. A writable legacy `Hymns` folder next to the executable is kept when it already contains files.
- Ship Windows and Linux, including a Flatpak. macOS is a later plan. Do not start it while stories 1–36 are open.
- .NET 10, Avalonia 12, CommunityToolkit.Mvvm, xUnit.
- A test that checks a collection has one item uses `Assert.Single`, not `Assert.Equal(1, collection.Count)`. `Assert.Equal(1, …)` stays for indexes and counters. xUnit rule xUnit2013.
- Official Avalonia and Flatpak notes live in the stories file.
- A machine under 5 GB is low RAM. Still images stay at 1920 wide. Engine video output stays inside 1280×720, and the playback switch for that cap stays checked and disabled. A larger machine can turn the 720p cap on. Wi-Fi Direct starts off the UI thread. The phone remote sends library tabs only when they change, and a playhead update carries transport state. The UI paints only the newest waiting video frame, and each video surface reuses its bitmap.

## Themes

- Visual pictures fade on the audience window. Stop fades the picture out to the idle screen. Play fades the picture in. Next and previous dissolve from the outgoing item into the next one: a still stays fully opaque while the next still fades in, and a video keeps the outgoing frame over the next video. The idle wallpaper stays covered for that change.
- The app is skinnable like old Winamp: themes change colors, sizes, shapes, icons, and layout. The contract is "Themes and skins" in the stories file.
- Built-in files: `src/Adoracion.App/Themes/DarkTheme.axaml` (complete base, six sections: metadata, palette, semantic colors, sizes and shapes, general controls, layout templates), `LightTheme.axaml` (metadata and palette only), and `Icons.axaml` (the 36 WPF icon keys as `StreamGeometry`).
- Load order: `FluentTheme`, `Icons.axaml`, `DarkTheme.axaml`, then one override layer (`LightTheme.axaml` or a user theme). Missing keys fall back to the base.
- Layout is skinnable through lookless controls (`OperatorLayout`, `TitleBar`, `TransportBar`, `PlaylistToolbar`, `SettingsShell`) with a `ControlTheme` keyed `<Control>Theme`.
- User themes: `<app data>/Adoracion/Themes/<folder>/*.axaml`, found by the `ThemeName`, `ThemeAuthor`, and `ThemeMode` text, loaded with `AvaloniaRuntimeXamlLoader`. Settings keys `ThemeName` and `ThemeMode`.
- Reference screenshots of the WPF look are in `docs/reference/`.

## Baseline

Already in the repo, and not a finished story:

- Solution split: App, Core, Infrastructure, Contracts.
- Dependency injection and logging.
- Partial playback: `IPlaybackService`, `PlaybackService`, `PlayerViewModel`, basic main window.
- Stubs: `MediaWindow`, `VLCViewer`, `ImageViewer`.
- `FilePickerService` uses Avalonia `StorageProvider`.
- Playback tests still call LibVLC. `PlaybackService` still exposes LibVLC types and `--vout=direct3d11`. `PlayerViewModel` still uses `Avalonia.Threading`.
- The Windows LibVLC package reference is wrong today: `VideoLAN.LibVLC.Windows.GPL` under a `-windows` condition that is never true on `net10.0`. Story 15 replaces it.

## Next work

Story 36: the Linux Flatpak. Its finish-args include `--share=network` for the phone page. Story 38, favorite marks, is still open.

Story 47 landed: a Remote Control switch in Settings starts a phone page on loopback and private IPv4. The switch defaults to off, and a saved "on" starts only after the splash closes. The page QR carries an 8-character token that is not stored. Play, pause, toggle, stop, next, previous, seek, volume, a row, and shuffle follow the transport guards. A playing position inside the same second waits. With no Wi-Fi station, an access point shows a `WIFI:` QR. The host listens with sockets so Windows does not need an http.sys reservation. Flatpak and macOS refuse the access point. The target framework stays `net10.0`. Tests use loopback and fakes.

Story 48 landed: the mini player is an always-on-top card on the same transport and the same playlist. Opening it hides the operator window without closing it. The picture-in-picture button shows that window again, activates it, and hides the card. Closing the card does the same. Closing the operator window closes the card. An owned settings window hides and returns with the operator window, and its close handler does not run. The audience window stays visible. The card lists the index, the title, and the duration. The playing row shows the three bars and hides the index. The large title is the current row, or the selected row while stopped. Shuffle still writes the session flag. The miniature setting shows the same preview at the top of the card, clipped to the card's rounded corners. A machine above the low-RAM line uses a blurred transparent card. A 4 GB machine keeps the solid card. Tests use a fake playback port and a headless window.

Story 33 landed: the updates page compares the assembly version with the latest stable release on `0r05c0/Experimental-adoracion`. A higher tag, including a leading `v`, is an update. An equal, lower, or unreadable tag is not. A source that throws is no update. Linux and Flatpak both run the check and show the new tag. Flatpak adds that Flatpak installs the update. Neither installs. Windows offers install, and the compare does not call the installer. The Windows script waits for the process and copies the zip. Tests do not run that script. A dev build is version `0.0.0.0`. A tagged publish stamps the tag without the `v`.

Story 46 landed: now playing is published to the Windows media flyout and to Linux MPRIS. The port is `ISystemMediaService`. macOS registers a no-op. Play, pause, toggle, stop, next, previous, and seek run that transport command once. An empty playlist disables every control. A held image stays stopped, keeps its title, and enables stop. A track change publishes immediately, and a playing position inside the same second waits. The Windows flyout shows Adoracion: the process AppUserModelID is set before the first window, and a Start Menu shortcut carries the same id. Tests use a fake port and do not open a window, combase, or a session bus. The thumbnail toolbar stays a separate adapter.

Story 45 landed: the Windows taskbar thumbnail shows previous, play/pause, stop, and next. The port is `IThumbnailToolbarService`. Linux and macOS register a no-op. A click runs that transport command. An empty playlist disables all four. Stop is enabled while playing or while an image is held. Tests use a fake port and do not open a window.

Story 44 landed: the transport card shows the time remaining and about 15 bars that follow levels from the playback port for the whole item. Silence keeps them short. Pause and stop clear the motion. The video miniature stays. The audience window does not show visualizer bars. The playing playlist row hides its index and shows three bars that animate on their own, the same way v1 did. Those bars do not follow the levels. Stop brings the index back. GStreamer keeps autoaudiosink. Its level branch drops the old buffer, and the read loop does not wait inside the video sink. Media Foundation reads samples in front of the renderer for the whole item. The meter stays on the clock, with a lead so samples are not dropped as late. A rateless tap would stop after the one-second preroll. A clock pause does not clear the bars. LibVLC copies PCM, including a chunk longer than one second, and still sends it to the speakers. Tests use a fake port and do not open a sound device.

Story 43 landed: double-click a playlist row to start it. A single click, and Next or Previous while stopped, only move the selection. A missing file shows the dialog, sets the missing flag, and leaves the playing row where it is. Crossfade on ramps the volume. Crossfade off starts at the current volume. An image does not ramp. A double-click on the star or the remove button does not play, and a drag that moves the pointer reorders.

Story 42 landed: when more than one USB stick is connected, the USB tab lists each volume by name and marks the current one. Choosing one sets `DriveList.SelectedId` and lists that root. One stick has no picker. No sticks leaves the tab hidden. A removed selection clears, and the tab follows a stick that remains. Tests use a fake drive snapshot.

Story 41 landed: right-click the Hymns tab to reveal that folder, and right-click a library row to reveal that file. Favorites, a folder tab, and USB have no open-folder tab menu. A missing file reveals its parent folder. The label is `Menu_OpenInExplorer`. The folder button at the bottom stays. Tests use a fake reveal and do not start a process.

Story 40 landed: after settings.db, playlists.db, favorites.db, and UserSettings.json are copied into the app-data folder, the old files beside the executable are deleted. An identical leftover is removed. A different leftover stays. The same path is not deleted. A failed delete is ignored and the app-data database still opens. The hymns folder, extra media folders, and files under Music stay.

Story 39 landed: an image row is shown on the audience window and the operator miniature. It does not open in the media engine. End of track leaves that row in place. Next and previous start the neighbor, stop clears it, and removing that row clears it. A missing file sets the missing flag and shows a dialog. Crossfade does not ramp an image. The next audio or video item still crossfades when that setting is on.

Story 35 landed: publish builds a self-contained `win-x64` zip and a `linux-x64` tarball. The zip includes `libvlc/` and `libvlc/COPYING.LIB`. The tarball has no `libvlc/` folder. The Windows installer offers "LibVLC engine" unchecked and shows `LICENSE`. `osx-x64` stays in the project and is not published.

Story 34 landed: visualizer levels come from the playback port. A later correction draws those bars on the operator transport only. The audience window does not show them. Tests do not open an audio device.

Story 32 landed: the splash shows and closes before the operator window opens. Windows selects Media Foundation, the Windows drive list, and Explorer. Linux selects GStreamer, the Linux drive list, and xdg-open. LibVLC is used only when it is saved and detection finds it.

Story 31 landed: the screen page stores the audience display, and one screen disables the dropdown. The appearance page applies a theme at once and saves it only when that succeeds. Opening the themes folder creates it and reveals it.

Story 30 landed: the text and wallpaper page edits the audience appearance keys. Save writes the store the audience reads. A color that is not hex is refused and the previous value stays.

Story 29 landed: the folders page lists the hymns folder as a fixed row and stores up to three extra folders. A fourth folder shows a dialog. A deleted folder is left out of the next scan.

Story 28 landed: the language page edits language, logging, crossfade, and the media engine. Cancel discards the draft. A missing LibVLC shows Native and leaves the saved LibVLC choice stored. The about page shows the v1 card: app name, assembly version, description, and links to the website, release notes, support, and the license.

Story 27 landed: light and dark apply at startup, user themes are found by their metadata, and a skin can move the transport. A theme that fails to load shows an error and leaves the dark base in place. The author guide is `docs/themes.md`.

Story 27c landed: `SettingsShell` with seven placeholder pages, `ContrastIcon`, and one settings window opened from the title bar. A second click focuses the open window.

Story 27b landed: the operator window is an `OperatorLayout` with a custom title bar, library, playlist toolbar, and transport. Control styles for those parts live in `DarkTheme.axaml`. Mute restores the volume. Previous and next play the moved row.

Story 27a landed: `Themes/Icons.axaml` and `DarkTheme.axaml` sections 1 to 4. The splash card from that story is gone; startup uses the native splash. A palette override recolors the `Primary` brush.

## Landed

- Story 1: headless window smoke test, `FakePlaybackService`, temp-directory helper, GitHub Actions `dotnet test` on Windows and Ubuntu, `LICENSE` (GPL-3.0-or-later), `THIRD-PARTY-NOTICES.md`, and a notices test that reads shipped package references. Playback tests no longer require a media engine.
- Story 2: playback stays behind `IPlaybackService`. The container registers the port only. LibVLC types stay in the adapter and `VLCViewer`. The shared `--vout=direct3d11` flag is gone.
- Story 3: `MediaType`, `MediaFile`, and extension classification for image, audio, and video. Unknown and empty extensions stay unknown.
- Story 4: natural hymn-name order and transport time text (`mm:ss`, or `hh:mm:ss` from one hour). Negative times show `00:00`.
- Story 5: `ISettingsStore`, in-memory fake, and SQLite `settings.db` under the OS app-data directory. Missing JSON keys import once. A legacy database beside the executable is copied once.
- Story 6: interface text from `resources/Languages.json`. A missing key returns the fallback. The chosen language is saved through `ISettingsStore` and loaded on the next start.
- Story 7: hymn library scan. A writable legacy `Hymns` folder with files wins. Otherwise the library is `Adoracion` under Music, and the placeholder is written only when that folder is created. Hidden and system files are skipped. The scan is cached until invalidated.
- Story 8: `IFavoriteStore` and SQLite `favorites.db` under app data. Duplicate and case-variant paths stay one row on the Windows comparer. A legacy file beside the executable is copied once.
- Story 9: `IPlaylistStore` and SQLite `playlists.db` under app data. Saving a name replaces its items. Delete removes the playlist and its items. A name-keyed database is migrated, and a legacy file beside the executable is copied once.
- Story 10: in-memory playlist session. Next wraps from the last item. End of track at the last item stops. Previous wraps from the first item. Shuffle skips the current index when another item exists. Remove renumbers indexes. Clear leaves the session empty.
- Story 11: hotkey map from a key and modifiers to an action. Unlisted keys and a key missing its modifier return no action. The map does not use Avalonia key types. Seek shortcuts move five seconds.
- Story 12: transport view model. Play, pause, stop, seek, and volume go through `IPlaybackService`. Clock ticks are posted through a scheduler. End of track raises one signal. Volume stays in the range 0 to 100. The view model does not reference Avalonia.
- Story 13: Media Foundation adapter on Windows. It implements `IPlaybackService` and delivers BGRA `VideoFrame`s. `.webm`, `.flv`, and `.mkv` are outside its extension list. The sample clip test is skipped off Windows. Vortice stays inside the adapter.
- Story 14: GStreamer adapter on Linux. It implements `IPlaybackService` and delivers BGRA `VideoFrame`s from playbin. A missing plugin becomes an error. The sample clip test is skipped off Linux. CI installs the GStreamer plugin packages. The binding stays inside the adapter.
- Story 15: native engine by default. LibVLC is offered only when detection finds it, and a saved LibVLC choice falls back to native when the library is missing. `VideoSurface` paints frames. The optional Windows package is the LGPL build, copied for `win-x64` only.
- Story 16: crossfade. Off starts the next item at the current volume. On ramps from the current volume toward the target. Cancel restores the target volume. The ramp calls `SetVolume` and does not subscribe to the engine.
- Story 17: duration probe. Audio and video rows get a formatted length. Images are skipped. A missing file sets the missing flag. A probe failure does not throw. Each engine adapter implements the probe.
- Story 18: dialog service. Confirm, alert, and error go through `IDialogService`. Closing the window returns dismiss and does not throw. The default button is OK.
- Story 19: operator shell. The window has library, playlist, and transport regions. The play command stays bound to the transport view model. The preview is a `VideoSurface`.
- Story 20: library browser. Search filters the current tab. Favorites update the row, the favorites tab, and the store. Add tab opens one configured folder and refuses a duplicate. Reveal asks for a file or a folder through `IFileReveal`. Open hymns uses the story 7 path. Tests fake reveal and do not start a process.
- Story 21: removable drives. The USB tab hides the system volume, clears a selection that disappeared, and stays empty without throwing. Windows lists removable and non-system fixed disks. Linux lists `/media` and `/run/media` only. Snapshots stand in for a live device.
- Story 22: playlist panel. Double-click plays a row and marks it current. A drop reorders the session. Remove deletes a row. Clear asks for confirmation when the session is not empty.
- Story 23: save and open playlists. Ctrl+S and Ctrl+O open the dialog. An empty playlist does not open save. A new name saves the preview. A name that already exists stays disabled and shows an error. Removing a save preview row changes only what gets saved. Open loads the chosen order into the playlist and stops the playing row. Removing an open preview row writes the store immediately, and the last row deletes that playlist. Delete asks first. A missing file is marked when the playlist opens.
- Story 24: audience output. An image path shows the image state. A video path shows the video state. A missing image returns to idle. A fade starts and then completes on the next image. Stopping video returns to idle. The view model does not reference an engine.
- Story 25: projector placement. One screen is shared. Two screens put the audience on the saved id, or on the non-primary screen when that id is missing. A display change re-runs selection. The operator window targets the other screen. Maximize fills the work area.
- Story 26: audience overlay. Appearance keys fall back when a number is invalid. The idle background shows only when it is enabled and the file exists. Empty text uses the fallback verse. Mouse move shows the controls, and the scheduler hides them. Play/pause and the space key reach the transport.
- Story 27a: dark theme, the 36 icons, and a splash card that is not shown at startup.
- Story 27b: the operator window is built from skinnable title bar, library, playlist, and transport controls.
- Story 27c: the settings window lists seven placeholder pages and opens once from the title bar.
- Story 27: light theme, user-theme discovery, and applying the saved theme at startup. A broken theme shows an error and stays on the dark base.
- Story 28: general settings. Language, logging, crossfade, and the media engine save together. Cancel writes nothing. A missing LibVLC shows Native and keeps the stored choice. The about page shows the v1 card: app name, assembly version, description, and links to the website, release notes, support, and the license.
- Story 29: media folders. The hymns folder is a fixed row. Up to three extra folders are stored, and a fourth is refused with a dialog. A deleted folder is left out of the next scan.
- Story 30: text and wallpaper. The page edits audience text, position, size, colors, shadow, and the background path. Save writes those keys. A color that is not hex is refused.
- Story 31: display and theme. The screen page stores the audience display. One screen disables the dropdown, and a missing id falls back. The appearance page lists the themes for the current mode, applies a choice at once, and saves it only when that succeeds. Opening the themes folder creates it and reveals it.
- Story 32: splash and startup. The splash closes before the operator window opens. The container resolves playback and settings. Windows uses Media Foundation, its drive list, and Explorer. Linux uses GStreamer, its drive list, and xdg-open. A saved LibVLC choice is kept only when detection finds it.
- Story 33: the updates page compares the assembly version with the latest stable release on `0r05c0/Experimental-adoracion`. A higher tag is an update. A thrown source is no update. Linux and Flatpak notify and do not install. Flatpak says Flatpak installs the update. Windows offers install, and the compare does not call the installer. A dev build is `0.0.0.0`. A tagged publish stamps that tag.
- Story 34: visualizer levels come from the playback port. A later correction draws those bars on the operator transport only. The audience window does not show them. The view model does not read an engine audio callback.
- Story 35: Windows and Linux packages. The publish workflow checks `LICENSE` and `THIRD-PARTY-NOTICES.md` in the installer output, the zip, and the tarball. The zip has `libvlc/` and `libvlc/COPYING.LIB`. The tarball does not. The installer is Windows only and leaves "LibVLC engine" unchecked. `osx-x64` is not published.
- Story 37: playlist playback and row actions. Library plus appends once. Library play jumps or appends and interrupts. The selected row and the playing row differ while stopped. Transport play starts the selection. Stop keeps the selection. Next and previous move the selection when stopped and follow playback when playing. Next at the last row stops in list order. With shuffle on, that click builds a new order and plays the next song. The operator miniature clears when the audience hides the video. Shuffle uses one Fisher-Yates order until that click. Clear while playing keeps the playing row.
- Story 39: a playlist image stays on the audience window and the operator miniature until Next, Previous, Stop, Clear of that row, or another item. The media engine does not open it. End of track does not advance it. A missing file sets the missing flag and shows a dialog. Crossfade does not ramp the image. The next audio or video item still crossfades when that setting is on.
- Story 40: legacy settings.db, playlists.db, favorites.db, and UserSettings.json are deleted after they are copied or imported into the app-data folder. An identical leftover is removed. A different leftover stays. The same path is not deleted. A failed delete is ignored. The hymns folder, extra media folders, and files under Music stay.
- Story 41: the Hymns tab menu reveals the hymns folder, and a library row menu reveals that file. Favorites, a folder tab, and USB have no open-folder tab menu. A missing file reveals its parent folder. The label is `Menu_OpenInExplorer`. The folder button at the bottom stays. Tests fake reveal and do not start a process.
- Story 42: the USB tab lists each connected stick when more than one is present and marks the current one. Choosing one sets `DriveList.SelectedId` and lists that root. One stick has no picker. No sticks leaves the tab hidden. A removed selection clears, and the tab follows a stick that remains. Tests use a fake drive snapshot.
- Story 43: double-click a playlist row to start it. A single click only selects. A missing file shows the dialog, sets the missing flag, and leaves the playing row where it is. Crossfade on ramps the volume. Crossfade off starts at the current volume. An image does not ramp. The star, the remove button, and a drag do not play.
- Story 44: the transport card shows the time remaining and about 15 bars that follow levels from the playback port for the whole item. Silence keeps them short. Pause and stop clear the motion. The video miniature stays. The audience window does not show visualizer bars. The playing row hides its index and shows three bars that animate on their own. Those bars do not follow the levels. Stop brings the index back. GStreamer keeps autoaudiosink. Its level branch drops the old buffer, and the read loop does not wait inside the video sink. Media Foundation reads samples in front of the renderer for the whole item. The meter stays on the clock. A rateless tap would stop after the one-second preroll. A clock pause does not clear the bars. LibVLC copies PCM, including a chunk longer than one second, and still plays it. Tests do not open a sound device.
- Story 45: the Windows taskbar thumbnail shows previous, play/pause, stop, and next. The port is `IThumbnailToolbarService`. Linux and macOS register a no-op. A click runs that transport command. An empty playlist disables all four. Stop is enabled while playing or while an image is held. Tests use a fake port and do not open a window.
- Story 47: the Remote Control switch starts a phone page on loopback and private IPv4. Off leaves nothing listening. A saved "on" starts after the splash closes. The token is not stored. Commands follow the transport guards. A playing position inside the same second waits. No Wi-Fi station shows a `WIFI:` QR. The host listens with sockets so Windows does not need an http.sys reservation. Flatpak and macOS refuse the access point. Tests use loopback and fakes.
- Story 48: the mini player hides the operator window and shows an always-on-top card on the same transport. The picture-in-picture button, and closing the card, bring the operator window back. Closing the operator window closes the card. An owned settings window hides and returns with it and is not closed. The audience window stays visible. The playing row shows three bars instead of the index. The large title is the current row, or the selected row while stopped. Shuffle still writes the session flag. The miniature setting shows the preview on the card, clipped to the rounded corners. A machine above the low-RAM line uses a blurred transparent card. Tests use a fake playback port and a headless window.
- Story 46: now playing is published to the Windows media flyout and to Linux MPRIS. The port is `ISystemMediaService`. macOS registers a no-op. Play, pause, toggle, stop, next, previous, and seek run that transport command once. An empty playlist disables every control. A held image stays stopped, keeps its title, and enables stop. A track change publishes immediately, and a playing position inside the same second waits. The Windows flyout shows Adoracion: the process AppUserModelID is set before the first window, and a Start Menu shortcut carries the same id. Tests use a fake port and do not open a window, combase, or a session bus. The thumbnail toolbar stays a separate adapter.
