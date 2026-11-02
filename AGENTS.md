# Agent rules

Read [Memory.md](Memory.md) at the start of migration work. Implement the next story in [docs/avalonia-migration-stories.md](docs/avalonia-migration-stories.md). One feature, one pull request, and the tests for that feature are in the same pull request.

Create a branch per story. The default branch is `master`: branch from it, open the pull request against it, and let CI run on pushes to it. After the story is complete, check that tests pass and the build is ok before starting the next story.

## Ports

Database, video, file reveal, USB, and displays stay behind the ports in the stories file. Media engines, SQLite, `explorer.exe`, WinForms, and `HWND` do not leave their adapters. Shared code must be safe on Windows and Linux.

Do not add a macOS adapter while stories 1–36 are open. Do not add a separate Windows or Linux project. Do not put AXAML in `Adoracion.Core`. View models do not reference Avalonia types.

## Media engines

The native engine is the default: Media Foundation on Windows, GStreamer on Linux. LibVLC is optional. On Windows it comes only from the LGPL `VideoLAN.LibVLC.Windows` package in a `libvlc/` folder, never from the GPL build or a VLC install. Linux uses the system libvlc. Flatpak has no LibVLC.

LibVLCSharp, Media Foundation (Vortice), and GStreamer types stay inside their engine adapter. Engines deliver a Core `VideoFrame`, and the `VideoSurface` control paints it. No view references an engine library. Do not copy `PlaybackService.Player`, `VLCViewer.Initialize(MediaPlayer)`, or `--vout=direct3d11` into shared code.

## Design

CUPID is the design rule: one job, constructor injection, and domain names. No new interface unless a second implementation or a test double needs it. Do not add MediatR. This file supersedes the pattern list in [base_architecture.md](base_architecture.md).

Shared services are singletons. View models are transient. Only `App.axaml.cs` resolves the container.

## Themes

The app is skinnable: a theme can change colors, sizes, shapes, icons, and the position of buttons and panels. The full contract is "Themes and skins" in [docs/avalonia-migration-stories.md](docs/avalonia-migration-stories.md).

- `src/Adoracion.App/Themes/DarkTheme.axaml` is the complete base theme and the starting point for new themes. Keep it readable: six numbered sections, a banner on each, and one author hint per section.
- Views use theme keys through `{DynamicResource}`. No hex colors, inline geometry, or `<Style>` blocks in views. Icons come from `Themes/Icons.axaml` by key.
- A new visual region is a lookless `TemplatedControl` with a `ControlTheme` in `DarkTheme.axaml`. Renaming a view-model member that a template binds to breaks user skins, so update `docs/themes.md` in the same pull request.
- User themes load only from the app-data `Themes` folder. Never download themes.

## License

The app is GPL-3.0-or-later. A pull request that adds a package also adds it to `THIRD-PARTY-NOTICES.md`. Do not add GPL-only binaries, such as the GPL libvlc build.

## After a story merges

Update [Memory.md](Memory.md) with what landed and the next story id.
