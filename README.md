# VisualMediaOrganizer

A local, single-user web app for bringing photos and videos from a source folder into a structured library.
New files land in a **pending import**, where you decide for each item which **collection** (a group within a year)
it belongs to, or that it is irrelevant. Confirmed files are copied, hash-verified, into
`library/<year>/<collection>/`, where you can add labels, a location and people. All metadata lives in SQLite.

## Prerequisites

- Windows
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Optional: [ffmpeg](https://ffmpeg.org/) for video thumbnails and HEIC/HEIF/WebP thumbnails.
  Version 7 or newer is recommended (older versions render HEIC tile grids badly).

## Configuration

The machine-specific settings live in `%APPDATA%\VisualMediaOrganizer\config.json`. If this file is missing at startup,
the app creates it with placeholders, reports an error on the console and in the log, and stops. Fill in the values
(backslashes are escaped as `\\` in JSON) and start the app again:

```json
{
  "MediaStorePath": "D:\\Media",
  "FfmpegPath": "C:\\Tools\\ffmpeg\\bin\\ffmpeg.exe"
}
```

`MediaStorePath` is the absolute path of an **existing** folder that will hold the media store:

- The folder must exist. The app never creates it, because a missing folder might be a typo or a disconnected drive.
- The database is always `<MediaStorePath>\VisualMediaOrganizer.db`. There is no connection string to configure.
- The app creates these subfolders: `library/`, `trash/`, `thumbnails/`, `staging/` and `db_backups/`.
- The URL and port come from `VisualMediaOrganizer/Properties/launchSettings.json`.

`FfmpegPath` is optional: the **absolute path** of the ffmpeg executable.
If the value is empty, still the placeholder, not an absolute path or the file does not exist, ffmpeg is not used: videos, HEIC/HEIF and WebP
images then show a placeholder instead of a thumbnail. The path cannot be changed in the app; the Settings page shows
it read-only and can test it.

Logs are written to the console and to `%APPDATA%\VisualMediaOrganizer\logs\` (one file per day, the last 14 are kept).

## Run

```
dotnet run --project VisualMediaOrganizer
```

At startup the app checks the configuration, creates the media store subfolders, applies the database patches,
recovers from an interrupted scan or import, and repairs file moves that an earlier stop interrupted
(from the move journal `store_moves.json` in the media store).

The JSON API lives under `/api` (see "HTTP API" in [specification.md](specification.md)). Every `POST`/`PUT`/`DELETE` request must send
`Content-Type: application/json`; requests without a payload send `{}`. Errors are returned as ProblemDetails.

## Using the app

The browser opens at the URL of the launch profile. The pages:

- **Dashboard**: overall progress, one card per year with links to what is still missing, the last import.
- **Import**: enter the absolute path of a folder and scan it (optionally prestructured as `<year>/<collection>/…`).
  Review the pending import: decide a collection or "irrelevant" for every item, then complete or cancel it.
  The import history is listed below.
- **Library**: filter by year and collection in the sidebar tree and with the filter bar (kept in the URL), select
  tiles (click, Ctrl+click, Shift+click, drag a rectangle, select all matching) and apply collection, irrelevant,
  labels, location and people from the action panel. Tiles that no longer match the filter after an action disappear
  and the selection is cleared. Double-click opens the viewer (`#item=<id>` links to it).
- **Collections**: create, rename (renames the folder), merge within a year, delete empty collections.
- **Tags**: labels, locations and people: create, rename, merge, delete.
- **Settings**: paths, ffmpeg test, verify store, database backup, rebuild thumbnails, empty trash.

The background-jobs indicator in the header shows running scans, imports and verifications.

Library actions that move files (collection changes, mark irrelevant, collection rename and merge) move them right
away, as part of the action. If a file cannot be moved (for example because another program has locked it), the whole
action is undone and an error names the file.

Run the tests with:

```
dotnet test
```

## Project layout

| Project | Purpose |
|---|---|
| `Apollo` / `Apollo.Sqlite` | Generic SQLite access: transactions, patches, row parsing, backup |
| `VisualMediaOrganizer` | The web app: `Domain` (entities, rules), `Application` (use cases, guards, recovery), `Infrastructure` (DB patches, repositories and read queries, file system, thumbnails, file moves and move journal, jobs), `Startup`, `Api` (endpoint groups, SSE), `wwwroot` |
| `VisualMediaOrganizer.Tests` | MSTest unit tests |

The realized requirements are listed in [specification.md](specification.md); the technical overview and the important
files and folders are in [architecture.md](architecture.md).

## Future ideas

- Undo of the last action(s)
- Keyboard shortcuts for the Library and the Viewer
