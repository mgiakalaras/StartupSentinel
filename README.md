# Startup Sentinel

Startup Sentinel is a small Windows utility for reviewing and cleaning startup entries safely.

It is built with **C# / WPF / .NET 8** and is designed as a practical Visual Studio example project.

## Current features

- Scans classic startup locations:
  - Registry `Run`
  - Registry `RunOnce`
  - policy `Explorer\\Run`
  - legacy `RunServices` / `RunServicesOnce`
  - current-user Startup folder
  - all-users Startup folder
- Scans Windows `StartupApproved` records used by Task Manager / Settings for Enabled / Disabled state.
- Shows disabled / cleanup-record-only entries so the Task Manager startup list can be cleaned.
- Detects logon/startup scheduled tasks in read-only mode.
- Uses backups before supported removals.
- Moves Startup folder files/shortcuts to quarantine instead of deleting them permanently.
- Supports restoring saved backups.
- Follows the Windows light/dark app theme.
- Includes an app icon.
- Includes an About window with project information, author information, and GitHub-only support links.

## Important safety note

Startup Sentinel does **not** uninstall applications and does **not** delete application `.exe` files.

For supported entries, it removes the startup registration or leftover disabled startup state record.

Scheduled tasks are currently discovery-only/read-only until XML backup and restore support is implemented.

## Support

There are no PayPal, Buy Me a Coffee, or donation buttons in the app.

If you find the project useful, support it through GitHub-only actions:

- Star the repository.
- Share the project.
- Report bugs.
- Suggest improvements.

## App data

Backups and quarantine files are stored under:

```text
%LOCALAPPDATA%\\StartupSentinel
```

## Created by

Marios Giakalaras / Μάριος Γιακαλάρας
