# Media engines

Adoracion plays with the native engine unless Settings stores `LibVLC` and that engine is present. A missing LibVLC at startup uses the native engine and leaves the saved choice unchanged. On a machine under 5 GB, engine video output is capped at 1280×720 and the playback switch for that cap stays checked and disabled. A larger machine can turn the same cap on from Playback settings.

## Windows

The native engine is Media Foundation. It is part of Windows.

LibVLC is optional. Rerun the installer and tick "LibVLC engine", or use the portable zip, which places the LGPL libraries in a `libvlc` folder beside the app. The app loads `libvlc.dll` and `libvlccore.dll` from `libvlc/win-x64`, or from `libvlc` when the libraries sit there directly. It does not use a normal VLC install or the GPL build.

## Linux

The native engine is the GStreamer already installed with the desktop. A plain build needs the plugin packages:

- Debian and Ubuntu: `apt install gstreamer1.0-plugins-good gstreamer1.0-plugins-bad gstreamer1.0-plugins-ugly gstreamer1.0-libav`
- Fedora: `dnf install gstreamer1-plugins-good gstreamer1-plugins-bad-free gstreamer1-plugins-ugly gstreamer1-plugin-libav`
- Arch: `pacman -S gst-plugins-good gst-plugins-bad gst-plugins-ugly gst-libav`

LibVLC is optional. Install the VLC package: `apt install vlc`, `dnf install vlc`, or `pacman -S vlc`. The app loads `libvlc.so.5` through the system linker, including multiarch folders such as `/usr/lib/aarch64-linux-gnu`. The `libvlc-dev` package is not required.

## Flatpak

LibVLC is not available. Playback stays on GStreamer.
