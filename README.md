# Hourglass Sleep Timer

A small Windows countdown timer that sleeps, hibernates, shuts down, restarts or locks the PC, turns the screen off,
sounds an alert or opens a file. It comes with nine animated timepieces, from a sundial to a living ship.

## Build

Run `build.cmd` on Windows 10 or 11. It uses the C# compiler and WPF libraries that ship with Windows, so there is nothing to download.
It produces `SleepTimer.exe`, a single file with no other dependencies.

## Command line

| Option | What it does |
| --- | --- |
| `/tray` | Start hidden in the notification area |
| `/install`, `/uninstall` | Install or remove for the current user (add `/quiet` for no messages) |
| `/test [seconds]` | Dry run: never sleeps, saves settings or installs |

Settings are kept in `%APPDATA%\HourglassSleepTimer`. See [CHANGELOG.md](CHANGELOG.md) for what's new.

Made by Benjavalanche and Claude Opus 5.6.
