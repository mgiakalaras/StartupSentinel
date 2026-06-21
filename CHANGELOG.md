# Changelog

## v0.1.7

- Added an About window.
- Added detailed app information.
- Added detailed creator information for Marios Giakalaras / Μάριος Γιακαλάρας.
- Added GitHub-only support messaging: star, share, report bugs, suggest improvements.
- Added buttons for:
  - GitHub profile
  - Project on GitHub
  - Report issue
- Added centralized project/author/link metadata in `AppInfo`.
- Added an About button to the main window.
- Updated the window title to include the app version.
- Removed donation/payment wording completely.
- Fixed a duplicate local variable in `UpdateSummary()` that could block compilation.

## v0.1.6.2

- Fixed startup exception caused by checkbox events firing before the filtered collection view was initialized.

## v0.1.6.1

- Fixed C# compile error in scheduled task scanner caused by implicit `out var` with a dynamic COM object.

## v0.1.6

- Added app icon assets and executable/window icon.
- Added read-only discovery of scheduled tasks with logon/startup triggers.
- Added scheduled-task visibility filter.
- Added removable/read-only UI indicator.

## v0.1.5

- Added `StartupApproved` cleanup scanning.
- Added disabled/cleanup record view.
- Added status column and cleanup type information.
- Added Select disabled workflow.

## v0.1.4

- Fixed broken multiline string in admin restart confirmation.

## v0.1.3

- Renamed app identity to Startup Sentinel.
- Added Restart as admin button.
- Expanded registry startup locations.

## v0.1.2

- Added Windows system theme support.

## v0.1.1

- Fixed missing `System.IO` imports.

## v0.1.0

- Initial WPF prototype.
