# MW5 Mod Manager

**v0.4.0 - public beta** | [Downloads and releases](https://github.com/Ketzui/MW5-Mod-Manager/releases)

A lightweight Windows utility for MechWarrior 5: Mercenaries (Steam, app 784080). Built by gamers, for gamers. Unofficial; not affiliated with Piranha Games or Steam.

## Founding Design Philosophy

- No always-online requirement.
- No mandatory account.
- No advertisements.
- No subscriptions.
- No telemetry.
- No forced updates.
- No paywalls.
- No unnecessary startup delays.
- **Integrity First**.

**Just useful software that respects the player.**

## Features
- Enable/disable mods and edit load order without running MW5.
- Discover downloaded Steam Workshop mods without first launching MW5.
- Compare overlapping asset paths and readable payloads: green check = no detected conflict or identical copies, red = differing copies, ? = incomplete evidence, dash = disabled. These indicators do not guarantee runtime compatibility.
- Import/export portable mod profiles; missing mods are reported, not downloaded.
- Access Steam DLC settings, mods directory and crash history; save and launch MW5.
- Automatically discover alternate Steam libraries; select a game folder manually if needed.
- Reversible startup video toggle with missing/duplicate-state protection; MW5 must be closed.
- Dark wrapped hover previews and scrollable right-click details.
- Nonblocking public GitHub release checks at startup and on demand. No GitHub account or CLI required. An update opens the release page, never silently installs a binary.

## Installation
1. Download the ZIP from Releases (or the checked-in release package if no release entry is visible yet).
2. Extract into a writable folder you own, not the game directory.
3. Close MW5 and run MW5Manager.exe. This unsigned beta may trigger Windows reputation warnings. Verify SHA-256 and source before deciding to run it; do not disable antivirus.
4. A fresh game installation may need to launch MW5 once to generate modlist.json. If needed, select the folder containing MechWarrior.exe and MW5Mercs.
5. Local settings/history/profiles are in Settings beside the executable. Before an update, close the manager and back up Settings, replace the executable and preserve your settings.

Workshop discovery reflects local files, including cached items; it does not subscribe or download mods. The manager is Steam/Windows specific. Tested on one Windows installation; others may reveal issues. Report bugs through Issues without personal paths, credentials, saves or unredacted crash logs.

## DLC playthrough
The checklist and optional AI recovery prompt are separate documentation. Recovery is experimental and NOT built into the manager. Back up saves, target only expired and unplayed campaigns, and test a separate copy. Do not upload private saves or game assets here.

## Build from source
With Windows/.NET Framework 4.x, execute Source\Build.ps1 in PowerShell. The development regression test mode expects local test fixtures deliberately not included; do not run it against a live installation.

## License
[PolyForm Noncommercial 1.0.0](LICENSE). Free for permitted noncommercial uses; commercial use requires separate permission. Source-available, not OSI open source. See NOTICE.txt. No game assets or third-party mods are distributed.

Game names and trademarks belong to their respective owners.
