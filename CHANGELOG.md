# Changelog

Every set of changes gets a new minor version (2.1.0, 2.2.0, …).

## 2.1.0

- **Windows: panels stay visible during Show Desktop (Win+D).** Show Desktop raises the desktop over every app.
  The panels now follow it up, and go back behind your apps when you switch to one. They also stay visible when
  shown from the tray or with the shortcut while the desktop is showing. Works alongside wallpaper apps that draw
  behind the desktop icons.
- **Installer: upgrades no longer fail with "Access to the path … is denied".** It clears read-only marks on
  installed files, moves a locked copy of itself aside, and closes leftover copies of the setup program. If its
  own copy still can't be updated, the install finishes with a note instead of failing.
- **CI:** macOS jobs use the `macos-15` image. The Linux download no longer waits for the macOS tests.

## 2.0.0

- New macOS and Linux app (Avalonia) sharing `DesktopGridfinity.Core` with the Windows app. See
  [docs/platform-support.md](docs/platform-support.md).

## 1.2.0

- Windows visual refresh (Phase 1).
