# VisualMediaOrganizer – Specification

VisualMediaOrganizer is a local web app for one user. It brings photos and videos from a source folder into a structured
**library**. New files first land in a **pending import** (the staging area). There the user decides, for each
item, which **collection** it belongs to (a collection is a group within a year), or that it is irrelevant. Confirmed
files are copied, hash-verified, into `library/<year>/<collection>/`. In the library they can be given **labels**,
**locations** and **people**. All metadata lives in SQLite. There is no login and no user identity.

This document lists the requirements the current code implements. Functional requirements are numbered `F-n` and
non-functional requirements `N-n`. For the technical structure, see [architecture.md](architecture.md).

---

## Functional requirements

### Configuration and startup

**F-1** The configuration lives in `%APPDATA%\VisualMediaOrganizer\config.json` (`Environment.SpecialFolder.ApplicationData`), not in `appsettings.json`. It has two keys:
- `MediaStorePath`
- `FfmpegPath`

**F-2** A missing `config.json` is created with the placeholders `<MEDIA_STORE_PATH>` and `<FFMPEG_PATH>`. The app then writes an error to the console and the log, and stops.

**F-3** If `config.json` is not valid JSON or is empty, the app stops with a clear error and never overwrites the file. The file may contain comments and trailing commas, and property names are not case-sensitive.

**F-4** `MediaStorePath` must be an absolute path to an existing folder; otherwise the startup stops with a clear error. This includes the case where the placeholder was never replaced.
- The app never creates this folder itself, because a missing folder may be a typo or a disconnected drive.
- The app creates only its subfolders.

**F-5** `FfmpegPath` is optional. It is used only if it is an absolute path to an existing file.
- An empty value, the placeholder, a relative path or a missing file means ffmpeg is not used.
- There is no lookup on `PATH`.
- A warning is logged once, the first time ffmpeg would be used.
- The path cannot be changed from inside the app.

**F-6** The database is always `<MediaStorePath>\VisualMediaOrganizer.db`. Nothing can change this: there is no connection string in the configuration, and the database itself never overrides the media store path or the port.

**F-7** At startup, before requests are served, the app runs these steps in order:
1. create the media store subfolders
2. enable WAL mode
3. apply the database patches
4. run the startup recovery (F-71 to F-75)

**F-8** If the startup fails because of a configuration error, the process exits with code 1.

**F-9** The URL, the port and opening the browser come from the launch profile (`Properties/launchSettings.json`). The app contains no port configuration and no code that opens a browser.

### Media store

**F-10** Everything the app stores is kept under `MediaStorePath`:
```
<MediaStorePath>/
  VisualMediaOrganizer.db
  store_moves.json                      ← move journal; exists only while a library action is moving files
  library/<year>/<collection>/<file>    ← library items
  trash/<year>/<collection>/<file>      ← former library items marked irrelevant
  thumbnails/<first 2 chars of sha256>/<sha256>_<small|large>.jpg
  staging/thumbnails/<sha256>_<small|large>.jpg   ← thumbnails of the pending import
  db_backups/
```

**F-11** Paths stored in the database are relative to `MediaStorePath`. There are two exceptions, both holding absolute paths:
- the staging tables (source files)
- `ImportJob.RootPath`, which is for information only

**F-12** Any relative store path that would resolve outside the media store is refused.

### Supported file types

**F-13** Supported file types are defined in code, in a single registry. Extensions are matched case-insensitively.

| Extension | Media type | MIME type | Browser can display | Thumbnail via |
|---|---|---|---|---|
| `jpg`, `jpeg` | Image | `image/jpeg` | yes | System.Drawing |
| `png` | Image | `image/png` | yes | System.Drawing |
| `gif` | Image | `image/gif` | yes | System.Drawing |
| `bmp` | Image | `image/bmp` | yes | System.Drawing |
| `tif`, `tiff` | Image | `image/tiff` | no | System.Drawing |
| `webp` | Image | `image/webp` | yes | ffmpeg |
| `heic` | Image | `image/heic` | no | ffmpeg |
| `heif` | Image | `image/heif` | no | ffmpeg |
| `mp4` | Video | `video/mp4` | yes | ffmpeg |
| `mov` | Video | `video/quicktime` | yes | ffmpeg |
| `m4v` | Video | `video/x-m4v` | yes | ffmpeg |
| `webm` | Video | `video/webm` | yes | ffmpeg |
| `avi` | Video | `video/x-msvideo` | no | ffmpeg |
| `mkv` | Video | `video/x-matroska` | no | ffmpeg |
| `3gp` | Video | `video/3gpp` | no | ffmpeg |

**F-14** The app reads these file-system metadata: size, creation time and last-write time.

For System.Drawing image formats it also reads the EXIF orientation (tag `0x0112`, values 1–8):
- It uses `Image.FromStream(stream, false, false)`, which does not decode the whole image.
- For all other formats, and on any read error, the orientation is null.

No other EXIF or container metadata is read or stored.

### Domain model and state rules

**F-15** A **library item** (`MediaItem`) is identified by its SHA-256, which is unique. Its fields are:
- file size, and the raw file creation and modification times
- `FileTimestampUtc`, initialized to the earlier of the creation and modification time; the user can edit it, and the change is stored in the database only
- `Year`
- media type, original file name, extension, MIME type and orientation
- a mandatory collection
- the stored path
- the import job that brought it in

**F-16** An **irrelevant item** (`IrrelevantItem`) is kept in its own table. It has the same file data as a library item and the `ImportJobId` that marked it irrelevant (for a former library item, the job that imported it). It has no collection and no tags.

Its `StoredPath` points into `trash/` for a former library item. It is null in two cases:
- the item was marked irrelevant in staging, so it was never copied
- the trash has been emptied

**F-17** A hash is in at most one of `MediaItem` and `IrrelevantItem`.
- Every move between the two tables deletes the row from one table and inserts it into the other in the same transaction.
- Library → irrelevant happens only by marking an item irrelevant.
- Irrelevant → library happens only by completing a pending import.

**F-18** `StoredPathKey` (the stored path, `Normalize(FormC).ToUpperInvariant()`) is unique in both tables, so two items can never claim the same file name on case-insensitive Windows. In `IrrelevantItem` it is unique only where it is not null.

**F-19** A **collection** has a `Year`, a `Name` and a `NormalizedName` (NFC, upper-case invariant).
- `(Year, NormalizedName)` is unique, so a name may repeat in different years.
- A create or rename that collides with another collection of the same year is rejected. The message names the existing collection, for example "A collection 'Holiday Italy' already exists in 2023".

**F-20** A collection name must be a valid folder name:
- no `\ / : * ? " < > |` and no control characters
- no leading or trailing spaces, and no trailing dot
- not a reserved Windows name (`CON`, `PRN`, `AUX`, `NUL`, `COM1`–`COM9`, `LPT1`–`LPT9`)
- at most 100 characters

**F-21** Collections are never deleted automatically. They are deleted only explicitly (F-62).

**F-22** **Labels**, **people** and **locations** are three tag tables of the same shape: `Name`, `NameKey`, `UsageCount`, `LastUsedUtc`.
- Names are trimmed, must not be empty, and are unique and case-sensitive.
- `UsageCount` is the number of library items that carry the tag. It is kept up to date in the same transaction as every change.
- `LastUsedUtc` is updated whenever the tag is applied.
- An item can carry any number of tags of each kind, but each tag only once.

**F-23** For each tag kind an item can be marked as checked and having none: "No label", "No location" or "No person".
- Setting the mark removes all tags of that kind from the item.
- Adding a tag of that kind clears the mark.
- The mark can also be cleared on its own.
- A request that both sets the mark and adds tags of the same kind is rejected.

**F-24** The processing flags are derived and cannot be set directly:
- `IsLabeled` = at least one label, or "No label".
- `IsLocated` = at least one location, or "No location".
- `IsPeopleTagged` = at least one person, or "No person".
- `IsFullyProcessed` = all three.

**F-25** A library item's year always equals the year of its collection. The year and the collection are always changed together, in one transaction.

**F-26** Only library items have tags. Staged items and irrelevant items never have any.

**F-27** File names, labels, people and locations each have a search key: `Normalize(FormC).ToUpperInvariant()`, computed whenever the name is inserted or renamed.
- Search queries are normalized the same way and compared against the key.
- This makes search case-insensitive for non-ASCII letters too, for example `ö` matches `Ö`.

### Scan

**F-28** The user enters one absolute source folder (the root) for each import. The app rejects a root that:
- is not absolute
- does not exist
- is not a folder
- lies inside the media store (including `trash/`)
- contains the media store. The error is "The selected folder contains the media store. Choose a folder outside of it."

**F-29** A scan cannot start while a pending import exists or while a scan or import completion is running.

**F-30** The walk is recursive and collects only supported extensions. Hidden and system files are included.
- Folders that cannot be listed are skipped and reported as an `Inaccessible` warning; they never abort the scan.
- Junctions and symbolic links to folders are not followed.

**F-31** The app computes the SHA-256 of every file on every scan.
- It streams the file and runs with bounded parallelism (half the processor count, at least 1).
- There is no hash cache.

**F-32** Files are classified by hash:
- `New`: no decision yet (`Undecided`).
- `KnownIrrelevant`: the hash is in `IrrelevantItem`. The decision is preset to `Irrelevant`.
- `AlreadyInLibrary`: the hash is in `MediaItem`. It needs no decision and is never imported again.

**F-33** The same hash found several times becomes one staged item that lists every source path; the extra copies are counted as duplicates. The file data comes from the copy with the earliest `FileTimestampUtc`.

**F-34** Warnings never abort a scan. The kinds are:
- `Unreadable`: the file is locked or cannot be read. It is not staged.
- `NameTooLong`: the file name has more than 100 characters, or the source path has 260 or more. It is not staged.
- `BrowserUnsupported`: the file is staged with `IsBrowserUnsupported`; the viewer shows a thumbnail or a placeholder instead of the file.
- `YearConflict`, `DuplicateConflict` and `InvalidCollectionName`: only in prestructured scans (F-37 to F-40).
- `Inaccessible`: see F-30.

**F-35** A scan runs as a background job in the phases "Listing files", "Hashing", "Classifying" and "Saving".
- Staged rows are written in transactions of 500 items.
- A scan that records any warning finishes as `CompletedWithErrors`.
- Cancelling a scan discards its pending import.

### Prestructured input

**F-36** When "Input is prestructured" is ticked, a file inside `<root>/<YYYY>/<CollectionName>/**` gets the decision `Collection` for that collection and year.
- A year folder is a name of exactly four digits between 1900 and 2100.
- Deeper subfolders belong to the first-level collection folder.

**F-37** A detected collection name matches an existing collection of that year by its `NormalizedName`. Otherwise the scan creates the collection, in one transaction before the staged rows are written. Collections created this way stay when the pending import is cancelled.

**F-38** The folder year wins.
- If it differs from the year of `FileTimestampUtc`, `Year` becomes the folder year and `HasYearConflict` is set.
- A `YearConflict` warning is recorded.
- `FileTimestampUtc` is not changed.

**F-39** No collection is prefilled in these cases:
- files directly in `<root>/<YYYY>/` or outside year folders
- `KnownIrrelevant` and `AlreadyInLibrary` items
- folder names that fail validation; these get an `InvalidCollectionName` warning
- a hash found in two different detected collections; it gets a `DuplicateConflict` warning

**F-40** A hash found in one detected collection and also outside year folders is prefilled with that collection.

### Review (pending import)

**F-41** There is at most one pending import (status `Scanning` / `Ready` / `Importing`). It survives page reloads and app restarts.

**F-42** For a selection of staged items, the user can:
- assign a collection
- mark them irrelevant
- clear the decision

Staging edits are allowed only while the pending import is `Ready` and no import completion is running.

**F-43** A collection is assigned in one of two ways:
- By `collectionId`: an existing collection of the item's year.
- By `newCollectionName`: the name is validated (F-20).
  - If no collection of that year has the same `NormalizedName`, the collection is created right away.
  - If one has exactly the same name, it is reused.
  - If one differs only in case or Unicode form, the assignment is rejected with a message that names the existing collection.

**F-44** A staged decision refers to its collection by id, so it follows a collection rename or merge.

**F-45** The user can edit the `FileTimestampUtc` of a staged item, and its `Year` follows the new date.
- The request may include a collection decision for the new year.
- Without one, a collection decision that no longer fits the new year is cleared, and a notice is returned.

**F-46** Cancelling the pending import deletes all its staging rows and `staging/thumbnails/`. Cancelling while the scan is still running cancels the scan.

**F-47** "Complete import" is possible only when:
- every item that needs a decision has one
- at least one item needs a decision
- no guard blocks it (F-66)

### Import completion

**F-48** Before a completion job starts, the app checks:
- The pending import is `Ready`. If any item is undecided, or there is nothing to decide, the request is answered with `409`.
- Every `Collection` decision references an existing collection of the item's year. If not, the request is answered with `400`, the affected item ids are listed, and no job is created.

**F-49** `Irrelevant` decisions are handled in one transaction:
- An `IrrelevantItem` without a stored path is inserted, or the existing one is kept for `KnownIrrelevant` items.
- The staged item is deleted.
- No file is copied.

**F-50** For each `Collection` decision, the app:
1. Determines the target `library/<year>/<collection>/<original file name>`.
2. On a name collision with different content, checked case-insensitively against the database and the disk, appends ` (2)`, ` (3)` … before the extension. If identical content is already at the target, it reuses that file.
3. Records the temp path on the staged item (`CopyTempPath`), in its own transaction.
4. Copies the file from the first available source to a temp file in the target folder, computing SHA-256 while writing.
5. Keeps the original creation and modification times.
6. Renames the temp file into place, never overwriting an existing file.

**F-51** If the copy's hash differs from the staged hash, the source has changed since the scan:
- The temp file is deleted.
- The item fails with "source changed since scan".
- Other source paths are not tried.

**F-52** Each item that succeeds is committed in its own transaction:
- the `MediaItem` is inserted
- the staged item is deleted
- for a `KnownIrrelevant` item, its `IrrelevantItem` row is deleted too

After the commit, that item's file in `trash/` is deleted, best effort.

**F-53** The staged thumbnail is copied to `thumbnails/` when it exists.

**F-54** If a copy fails (source unavailable, path too long, IO error), the item stays staged with an `ImportError` and is listed in the job.
- If every item succeeds, the pending import is cleared.
- Otherwise it stays `Ready` with only the failed items left.

**F-55** Cancelling a completion stops after the current file. Items already imported stay in the library, and the rest stay staged.

**F-56** Source files are never modified or deleted.

### Library actions

**F-57** The user can apply these actions to a selection of library items. Each action is atomic: either all items succeed, or none do and the error lists the offending items.
- **Assign collection**, by `collectionId` or `newCollectionName`, within the item's year only. The files move inside `library/`.
- **Mark irrelevant**, in one transaction:
  - the `MediaItem` and its tags are deleted, and usage counts are recalculated
  - an `IrrelevantItem` with `StoredPath = trash/<year>/<collection>/<file>` is inserted
  - the file is moved to the trash
- **Labels / locations / people**: `add` takes names (unknown names are created), `remove` takes tag ids, and `none` sets or clears the "none" mark (F-23).

**F-58** The user can change an item's `FileTimestampUtc`.
- Within the same local year, only the date changes.
- If the new date falls in another year, the request must name a target collection of the new year, either an existing one or a new valid name. The timestamp, year and collection are saved together, the file moves, and otherwise the whole change is rejected.

**F-59** Bulk actions never put their ids into an `IN (...)` list.
- The ids are inserted into a `Selection` table, in multi-row inserts of at most 500 rows.
- The action joins against that table, and the selection is deleted in the same transaction.

### File moves in the media store

**F-60** A library action updates the database in one immediate transaction and collects its file moves (files and folders). The moves run at the end of that same transaction, just before the commit:
1. The move journal `store_moves.json` is written atomically before the first move.
2. If a move or the commit fails, the completed moves are undone in reverse order and the transaction rolls back. The request fails with `409` "File operation failed", naming the file.
3. After the commit, the journal is deleted. Deletes then run best effort (empty folders, the trash file of an item returning to the library). A failed delete is only logged.

**F-61** Moves and renames are robust:
- Each one is tried up to 3 times, with pauses of 100 ms and 500 ms. A missing file fails at once.
- A move never overwrites an existing target.
- Case-only renames are supported.
- Empty parent folders are removed after a move.
- If an undo fails, the journal stays. Every further action that moves files is refused until a restart has repaired the journal.

### Collections

**F-62** The user can manage collections:
- **Create:** validated as in F-19 and F-20.
- **Rename:** renames the folder in `library/` and in `trash/`, and updates the stored paths of the affected library and trashed items in the same action.
  - A rename to an existing, non-empty folder is rejected. An empty one is removed first.
  - Case-only renames are supported.
- **Merge:** only within the same year.
  - The source's library items move into the target folder, with suffixes on name collisions.
  - Staged decisions are re-pointed to the target.
  - The source collection is deleted and its empty library folder is removed.
- **Delete:** only if the collection has no library items and no staged decision references it. Its empty library folder is removed.

### Tags

**F-63** The user can manage labels, locations and people:
- **Create.**
- **Rename:** case-sensitive. Renaming or creating a name that already exists returns `409` with the existing tag's id, so a merge can be offered.
- **Merge:** the item assignments are combined, the counts recalculated, and the later `LastUsedUtc` kept.
- **Delete:** the tag is removed from all items, and the item counters are recalculated.

**F-64** The "recent" list returns the 10 tags most recently used. Autocomplete matches on `NameKey`: prefix matches first, then contains matches, at most 20.

### Guards

**F-65** Processes that must not overlap are blocked on the server with `409 Conflict`. The response is a ProblemDetails that states the reason.

**F-66** The guard rules:

| Process | Blocked while |
|---|---|
| Start a scan | a scan or import completion is running; a pending import exists |
| Complete import | a scan, import completion or verify-store job is running |
| Library actions (media actions, file timestamps, collection and tag create/rename/merge/delete) | an import completion is running; for moves, renames, merges and mark-irrelevant also while a verify-store job is running |
| Staging edits and cancelling the pending import | an import completion is running |
| Empty trash, rebuild thumbnails | a scan or import completion is running |
| Start a verify-store job | a verify-store job or import completion is running |
| Back up DB | never blocked |

**F-67** Jobs and library actions are coordinated:
- At most one job of each kind runs at a time.
- The guard check and the job start are atomic.
- Library actions, staging edits and maintenance actions hold a short lease, and an import completion or verify-store job starts only when no lease is held.

### Background jobs and progress

**F-68** The job history (`ImportJob`) records every scan, import completion and store verification. It stays after the staging data is cleared. Each job has:
- kind, start and end time, and the root path
- status: `Running`, `Completed`, `CompletedWithErrors`, `Cancelled`, `Failed` or `Interrupted`
- counters: scanned, new, known irrelevant, already in library, duplicates, imported, marked irrelevant, warnings, errors, checked, missing, corrupt, orphan
- a JSON error log, and for verification a JSON report

**F-69** A running job publishes its progress at most every 250 ms: phase, files processed and total, current file, and estimated time remaining. Running jobs can be cancelled.

**F-70** Progress is streamed by Server-Sent Events:
- **Global stream** (`/api/jobs/events`): on connect it sends a snapshot of the running jobs, then progress events for all job kinds.
- **Per-job stream** (`/api/imports/jobs/{id}/events`):
  - For a job that has finished, it sends the final state and closes.
  - Otherwise it sends the current progress, then all progress, then a `finished` event, and closes.
- Every event is sent to all connected clients, so several tabs work.
- A ping is sent after 20 seconds without events.

### Startup recovery

**F-71** **Move journal.** If `store_moves.json` exists, the database decides each move, newest first:
- If a `MediaItem` or `IrrelevantItem` still points to the source (for a folder, to a path inside it), the action never committed. A file or folder found at the target and not at the source is moved back.
- Committed moves stay.
- Case-only renames are skipped.
- The journal is deleted when every move has been repaired; otherwise the next start tries again.

**F-72** Jobs still marked `Running` get the status `Interrupted` and an end time.

**F-73** A pending import in `Scanning` is discarded, as if cancelled. The Import page shows that the last scan was interrupted.

**F-74** A pending import in `Importing` stays pending:
- Temp files of copies in progress are deleted, and `CopyTempPath` is cleared.
- The status returns to `Ready`, and the Import page shows "The import was interrupted; n items remain".
- A file that was already renamed into place without its database insert is reused on the next attempt (identical content).

**F-75** Leftover `Selection` rows are deleted. `staging/thumbnails/` is deleted if no pending import exists.

### Thumbnails

**F-76** Thumbnails are JPEG and never upscaled:
- **small:** longest edge 320 px, quality 80, used for grids
- **large:** longest edge 1920 px, quality 85, used by the viewer for formats the browser cannot display and as the video poster

**F-77** Thumbnails are rendered as follows:
- System.Drawing formats are rendered with System.Drawing, applying the stored orientation.
- If System.Drawing fails, ffmpeg is tried.
- `webp`, `heic`, `heif` and videos are rendered with ffmpeg, which applies the rotation metadata it understands.
- For videos, the frame at 10 % of the duration is used (read from ffmpeg's `Duration:` output), or the first frame if the duration is unknown.
- An ffmpeg run is stopped after 60 seconds.

**F-78** Thumbnails are generated lazily on first request and cached by SHA-256, so they survive moves between tables.
- Thumbnail generation runs with bounded parallelism.
- Only one generation per thumbnail runs at a time, and concurrent requests for it wait.
- Each thumbnail is written to a temp file and renamed into place.

**F-79** Staged items get thumbnails in `staging/thumbnails/`. If a library thumbnail with the same hash exists, that one is served.

**F-80** If no thumbnail can be rendered, an SVG placeholder (image, video or "source unavailable") is served.
- Placeholders are never saved, so real thumbnails appear once ffmpeg is available.
- They are sent with `Cache-Control: no-store`.
- A warning is logged once per kind.

**F-81** Real thumbnails are sent with `Cache-Control: private, max-age=31536000` and an ETag made of the SHA-256 and the size. A matching `If-None-Match` is answered with `304`.

### Maintenance and settings

**F-82** **Verify store** runs as a background job with progress and cancel.
- It re-hashes every library file and reports:
  - **missing** files
  - **corrupt** files (the hash differs, or the file cannot be read)
  - **orphan** files (files under `library/` that no item points to)
- The report is stored with the job, even when the job is cancelled or fails.

**F-83** **Back up DB** uses SQLite's online backup to write `db_backups/VisualMediaOrganizer_<yyyyMMdd_HHmmss>.db` in local time. A `_n` suffix is added if that name already exists. The response returns the relative path and the size.

**F-84** **Rebuild thumbnails** deletes the contents of `thumbnails/`. Thumbnails are then regenerated lazily.

**F-85** **Empty trash** deletes the files in `trash/` and sets `StoredPath = null` on their `IrrelevantItem` rows.
- It works in batches of 500, one transaction each.
- The items stay remembered as irrelevant.
- A file that cannot be deleted keeps its path.
- The response is `{ count, failedCount }`.

**F-86** The settings are read-only and show:
- the media store path
- the derived database path
- the configured ffmpeg path and whether ffmpeg is available
- the supported file types

**F-87** **Test ffmpeg** runs ffmpeg and reports whether it works and its version (git builds included). Below version 7, or when the version is unknown, it warns that HEIC may be rendered badly; older versions are still used.

### HTTP API

**F-88** The backend exposes a JSON API under `/api`, built as Minimal API endpoint groups, and serves the static frontend from `wwwroot`.

**F-89** Every `POST`, `PUT` and `DELETE` requires `Content-Type: application/json`; otherwise the request gets `415`. Requests without a payload send `{}`. Enums are serialized as camelCase strings.

**F-90** Errors are returned as ProblemDetails:

| Cause | Status | Extra fields |
|---|---|---|
| Validation error | 400 | `offendingIds` (if any) |
| Not found | 404 | `missingIds` (if any) |
| Guard conflict | 409 "Blocked" | |
| Failed file move | 409 "File operation failed" | |
| Tag name already taken | 409 | `existingTagId` |
| Bad request (binding) | its own status | |
| Anything else | 500 with a generic message; logged | |

**F-91** Status codes follow these conventions:
- Starting a job (scan, complete, verify) returns `202` with a `Location` header pointing to the job and `{ jobId }`.
- Create returns `201`.
- Delete and merge return `204`.
- Cancelling a job returns `202`; cancelling a job that is not running returns `409`.

**F-92** **Keyset paging** is used for `GET /api/media` and `GET /api/imports/pending/items`.
- Parameters: `cursor` (opaque base64url, holding the sort value and the id of the last item) and `pageSize` (default 100, maximum 500).
- The response holds `items`, `nextCursor` (null on the last page) and `totalCount`.
- The id is always the tiebreaker. Items that leave the filter after an action therefore never cause later items to be skipped.
- An invalid cursor returns `400`.

**F-93** **Offset paging** (`page` from 1, `pageSize` default 100, maximum 500, response with `totalCount`) is used for:
- pending warnings
- the job history
- the tag management lists

**F-94** Sorting uses `sort=timestamp|name|size` (default `timestamp`; `name` sorts by `FileNameKey`) and `dir=asc|desc` (default `asc`). Invalid values return `400`.

**F-95** List endpoints that support the full filter set also offer:
- `…/ids`: all matching ids as one integer array
- `…/ids/range?fromId=&toId=`: the matching ids between two items, inclusive, in the current sort order
- `…/lookup`: which of the given ids still match, in sort order
- `…/{id}/neighbors`: the previous and next id, computed from the item's sort key, so this works even if the item itself no longer matches

**F-96** File content is always addressed by id, never by path.
- Content endpoints support HTTP range requests.
- Files are opened with `FileShare.ReadWrite | FileShare.Delete`, so serving a file never blocks moves.

**F-97** The endpoints:

| Group | Endpoints |
|---|---|
| Library media | `GET /api/media`, `GET /api/media/ids`, `GET /api/media/ids/range`, `POST /api/media/lookup`, `GET /api/media/{id}`, `GET /api/media/{id}/thumbnail?size=small\|large`, `GET /api/media/{id}/content`, `GET /api/media/{id}/neighbors`, `PUT /api/media/{id}/file-timestamp`, `POST /api/media/selection-summary` (years, collections, tags on all/some items, "none" counts) |
| Library actions | `POST /api/media/actions/assign-collection`, `…/mark-irrelevant`, `…/labels`, `…/locations`, `…/people` |
| Tags (`labels`, `locations`, `people`) | `GET /recent`, `GET /autocomplete?q=`, `GET ?q=&page=&pageSize=`, `GET /{id}`, `POST`, `PUT /{id}`, `DELETE /{id}`, `POST /{id}/merge-into/{targetId}` |
| Collections | `GET /api/collections?year=` (item count, fully processed count, cover), `POST`, `PUT /{id}`, `DELETE /{id}`, `POST /{id}/merge-into/{targetId}` |
| Years / stats | `GET /api/years` (per year: total, fully processed, missing labels / location / people, irrelevant), `GET /api/stats` (library items, % fully processed, irrelevant items, collections, pending import, last import) |
| Import | `POST /api/imports/scan`, `GET /api/imports/pending` (state, counts, `canComplete`, `completeBlockedReason`, interrupted notice; `404` with `lastScanInterrupted` when there is none), `DELETE /api/imports/pending`, `POST /api/imports/pending/complete` |
| Pending items | `GET /api/imports/pending/items` (filters `kind`, `decision`, `year`, `collection` = `c:<id>` or `d:<detected name>`, `hasWarning`, `needsDecision`, `q`), `…/items/ids`, `…/items/ids/range`, `POST …/items/lookup`, `GET …/items/{id}` (with source availability and warnings), `…/items/{id}/neighbors`, `…/items/{id}/thumbnail`, `…/items/{id}/content` (from the first available source), `PUT …/items/{id}/file-timestamp`, `GET …/collections` (review tree), `GET …/warnings`, `POST …/actions/assign-collection`, `…/actions/mark-irrelevant`, `…/actions/clear-decision` |
| Import jobs | `GET /api/imports/jobs`, `GET /api/imports/jobs/{id}`, `GET /api/imports/jobs/{id}/events` (SSE), `POST /api/imports/jobs/{id}/cancel` |
| Background jobs | `GET /api/jobs`, `GET /api/jobs/events` (SSE) |
| Settings | `GET /api/settings`, `POST /api/settings/test-ffmpeg` |
| Maintenance | `POST /api/maintenance/verify-store`, `…/backup-db`, `…/rebuild-thumbnails`, `…/empty-trash` |

### Frontend: shared

**F-98** Every page has a sticky header with:
- the navigation Dashboard, Library, Import, Collections, Tags, Settings
- the background-jobs indicator
- the theme toggle

**F-99** The background-jobs indicator is fed by the global SSE stream. For each running job it shows the kind, phase, `n/m` and a progress bar; the current file and the ETA are in the tooltip. It is hidden when no job runs.

**F-100** A toast appears after every change and when a job finishes.
- There are four kinds; each closes on its own and can be dismissed.
- Toasts are announced through an `aria-live` region.

**F-101** Controls that a guard blocks are disabled. The reason is shown in a tooltip and as visible text.

**F-102** Confirmations and inputs use native dialogs. Server validation errors are shown inside the dialog.

**F-103** The app has a dark theme (the default) and a light theme.
- The choice is stored in the browser and applied before the first paint.
- The primary color is `#1e30f7`, with hover, active and tint colors derived from it for each theme, and white text on primary.
- The viewer is always dark.

**F-104** The layout is desktop first and works down to tablet width. Below 1100 px the side panels of the Library become drawers.

**F-105** Accessibility:
- Controls have visible focus styles and work with Tab, Enter and Space.
- Icon buttons have `aria` labels.
- Tabs can be operated with the arrow keys.
- Exception: the tile grids are operated with the mouse.

**F-106** There are no custom keyboard shortcuts, apart from Escape closing the viewer.

### Frontend: Dashboard (`index.html`)

**F-107** The Dashboard shows:
- global numbers: library items, % fully processed, remembered irrelevant items, collections
- a banner "Continue reviewing the pending import (n items)", or "A scan is running."
- one card per year:
  - a stacked progress bar, the % fully processed and the irrelevant count
  - quick links with counts into the Library: "Missing labels", "Missing location", "Missing people", "Not fully processed"
- the last import, with "Open in library" and a "New import" button

**F-108** The Dashboard reloads when a job finishes.

### Frontend: Library (`library.html`)

**F-109** The left sidebar is a tree:
- "All years" with its count at the top
- the years with their counts; years are collapsible, and the selected year is expanded
- under each year, its collections with their counts

Clicking a year filters by year; clicking a collection filters by year and collection.

**F-110** The filter bar has:
- tri-state chips (Any / Yes / No) for Labeled, Located, People tagged and Fully processed
- media type
- one label, one location and one person filter, each with autocomplete
- a file name search
- a removable "Import #n" chip when filtered by import job

All filters and the sort order are kept in the URL, so views can be bookmarked and the back button works.

**F-111** The grid:
- is virtualized: only the rows near the viewport exist in the DOM
- loads pages of 200 by keyset paging as the user scrolls
- uses lazily loaded small thumbnails
- has adjustable tile sizes from 120 to 320 px; the size is stored in the browser
- has a toolbar for sort field and direction, refresh and the item count
- shows month headers (by local file timestamp) when sorted by timestamp
- shows a video badge and the state badges L, O and P

**F-112** Selection:
- click to select, Ctrl+click to toggle, Shift+click for a range; the server supplies ranges that span pages not yet loaded
- a rubber-band rectangle with the mouse
- "Select all visible", "Select all matching" (ids from the server) and "Clear selection"
- a selection counter that is always visible

Changing the filter clears the selection. After an action, tiles that no longer match are removed and the selection is cleared.

**F-113** Double-clicking a tile opens the viewer.

**F-114** The right-hand action panel works on the selection and shows how many items are selected:
- **Collection:** a picker with the year's collections and "Create new…", plus a "Move to collection" button. It is disabled, with an explanation, when the selection spans several years.
- **Irrelevant…:** asks for confirmation, explaining that the files move to the trash.
- **Labels, Locations and People** sections, each with:
  - the tags already on the selection as chips, filled for "on all" and dashed with "n of m" for "on some", each removable
  - an input with autocomplete and a "Create" option
  - the 10 most recent tags as one-click chips
  - a "No label" / "No location" / "No person" button; when set, the mark shows as a removable chip with the same all/some display

### Frontend: Viewer

**F-115** The viewer is an overlay in the Library and in the import review.
- It can be deep-linked with `#item=<id>`.
- Escape closes it, and focus returns to where it was.

**F-116** The viewer shows images and videos:
- **Images:** shown to fit, with a "100 %" toggle, mouse-wheel zoom up to 8× and drag-to-pan. If the original fails to load, the thumbnail is shown.
- **Videos:** an HTML5 player with the large thumbnail as poster. If the browser cannot play the video, the large thumbnail is shown with "This video cannot be played in the browser".
- **Unsupported formats:** the large thumbnail (or a placeholder) with a note.
- **Staged items:** "Source unavailable" when no source path can be reached.

**F-117** Previous and next buttons move within the current filter, using the server's neighbors. The next image is preloaded.

**F-118** The viewer has the same action panel as the Library, applied to the current item. An "Advance after action" toggle, stored in the browser, moves to the next item after an action. Marking an item irrelevant always moves on.

**F-119** The metadata panel shows:
- file name and size
- dimensions, read in the browser
- file created and modified times
- the file timestamp, editable: a collection picker appears when the year changes; it is required in the library and optional in staging
- year
- SHA-256 with a copy button
- for library items: collection and store path
- for staged items: kind, decision, detected collection, import error, source paths with availability, and warnings

### Frontend: Import (`import.html`)

**F-120** The Import page is a wizard with the steps Source, Scan, Review, Complete and Summary.
- It opens at the step that matches the current state, and follows jobs started in other tabs.
- It shows a notice after an interrupted scan or import.
- The import history sits below the wizard.

**F-121** **Source** step:
- a text field for the absolute path; server validation errors are shown inline
- the checkbox "Input is prestructured"
- the last path used is remembered in the browser

**F-122** **Scan** and **Complete** steps show live progress (phase, bar, counts, ETA, current file) and a cancel button.

**F-123** The **Review** step uses the full width of the page:
- **Header:** the root path, scan date and counters, plus "Complete import" and "Cancel import". Complete is disabled with the reason when items are undecided, when nothing needs a decision, or when a guard blocks it.
- **Warnings:** a collapsible list, paginated.
- **Grid:** the same virtualized grid as the Library.
  - Filters: year, kind (default "Needing a decision"), decision, has warning, file name.
  - Each tile has a decision strip.
  - Known-irrelevant items have a red outline.
  - Badges mark warnings, year conflicts, unsupported formats and import errors.
- **Already in library:** a collapsed list of these items.
- **Viewer:** with a decision panel (assign, mark irrelevant, clear decision).

**F-124** The review sidebar sits on the right and has three parts:
- "Mark irrelevant" and "Clear decision" for the selection.
- "Add collection" (name, year, Add), which creates the collection right away.
- A tree of the years in the import:
  - The years are headings and cannot be clicked.
  - Under each year: its collections and the detected names, each with an item count.
  - Clicking an entry assigns the selected items to it; clicking a detected name that is not a collection yet creates the collection.
  - Entries of years other than the selection's are disabled.

**F-125** The **Summary** step shows the imported, marked-irrelevant and failed items, and the link "Open the n imported items in the library" (`library.html?importJobId=…`). It then offers "Back to the review" if items remain, or "New import".

**F-126** The import history lists all jobs (scan, import, verify) with status, times, source and result.
- It is paginated and updates live.
- Each job has a details view with its errors or verify report.

### Frontend: Collections (`collections.html`)

**F-127** The Collections page has a create form (year and name, with server validation).

For each year, newest first, it lists the collections. Each row shows:
- a cover thumbnail
- the name, linking to the filtered Library
- the item count, the % fully processed and a progress bar
- Rename (renames the folder), Merge… (same year only) and Delete (disabled while the collection has items)

### Frontend: Tags (`tags.html`)

**F-128** The Tags page has the tabs Labels, Locations and People, with the active tab kept in the URL. Each tab offers:
- search, a create form and a table of 50 per page with name, usage count and last used
- inline rename; renaming to an existing name offers a merge
- Merge… with an autocomplete target
- Delete, with a warning that names the usage count
- clicking a tag opens the Library filtered by that tag

### Frontend: Settings (`settings.html`)

**F-129** The Settings page shows:
- the media store path and the database path, read-only, from `config.json`
- the configured ffmpeg path and its status, read-only, with instructions to change it in `config.json`; a "Test" button shows the version and a warning below version 7
- maintenance actions:
  - verify store, with progress, cancel and the report of missing, corrupt and orphan files
  - back up DB
  - rebuild thumbnails, after confirmation
  - empty trash, after confirmation
- the supported file types from the registry

---

## Non-functional requirements

### Platform and technology

**N-1** The app runs on Windows only. The web app and the tests target `net10.0-windows`; the Apollo libraries target `net10.0`.

**N-2** The backend is ASP.NET Core with Minimal APIs in C#. It uses no Razor, Blazor or MVC controllers.

**N-3** The frontend is static HTML, vanilla JavaScript ES modules and a single CSS file with custom properties. There is no framework, no bundler and no npm build step.

**N-4** SQLite is accessed through the in-repository libraries `Apollo.Core` and `Apollo.Sqlite`, without Entity Framework. Apollo stays generic (no app-specific code) and logs through `Microsoft.Extensions.Logging`.

**N-5** Logging uses NLog, configured in code, with two targets:
- the console
- a rolling file in `%APPDATA%\VisualMediaOrganizer\logs\`: daily archive, 14 files kept

Framework messages below Warn are suppressed, except the hosting lifetime messages.

**N-6** The app is hardened for local use:
- `AllowedHosts` is `localhost`.
- There is no CORS.
- The app makes no external network calls.

### Database

**N-7** Schema changes are `IDatabasePatch` classes, numbered from 0 without gaps, and applied at startup by Apollo's `DatabaseInitializer`. The app's `IPatchInfoRepository` creates its own patch table.

**N-8** Each connection is opened with foreign keys on and a 30-second busy timeout. WAL mode is set once, outside a transaction, by a one-time setup hook that runs before the patches.

**N-9** Transactions:
- Read-only work uses deferred transactions, so it never takes the write lock.
- Writes use immediate transactions.
- Write transactions are short: hashing and copying never happen inside one.
- The one exception is the file renames at the end of a library action (F-60).

**N-10** A database accessor holds one connection and is not thread-safe. One accessor is created per request or background operation, and never shared between threads.

**N-11** Every timestamp `X` is stored twice:
- `XTicks`: the UTC ticks, used for all reads, filters, sorts and indexes
- `XIso`: ISO 8601, written for debugging only and never read

Local-time calculations (year, month headers) are done in C# or in the browser, never in SQL.

**N-12** The processing flags and `IsFullyProcessed` are indexed generated columns, computed from the tag counters and the "none" marks.

**N-13** Indexes cover:
- **Item tables:** hashes (unique), stored path keys (unique), years, collections, import jobs, the flag columns, and the keyset sort keys `(FileTimestampUtcTicks, Id)`, `(FileNameKey, Id)`, `(FileSize, Id)`
- **Collections:** `(Year, NormalizedName)` (unique)
- **Tags:** `NameKey` and the join-table foreign keys
- **Staging tables:** `PendingImportId`, `Sha256`, `Decision`, `FileNameKey`, `StagedWarning.StagedItemId`

### Performance and scale

**N-14** The app handles 100,000+ items:
- The grids use keyset paging and virtualized rendering.
- Items are never all loaded into memory.
- Thumbnails are generated lazily and cached.

**N-15** Hashing and thumbnail generation run with bounded parallelism: half the processor count, at least 1.

### Reliability

**N-16** The database is the source of truth. Library actions change the database and the files together, or not at all (F-60).

**N-17** Interrupted work (scans, import completions, file moves of library actions) is repaired at the next start (F-71 to F-75).

**N-18** Sources on removable drives may be missing:
- Staging shows a "source unavailable" placeholder.
- Completion fails only the affected items.

**N-19** All paths are handled with `Path` APIs.

### Code quality and testability

**N-20** The code is layered into `Domain`, `Application`, `Infrastructure`, `Api` and `Startup`, plus the `wwwroot` frontend. Each file and class serves one clear purpose.

**N-21** All file-system access goes through `IFileSystem`, and all current-time and time-zone access through `TimeProvider`. Tests therefore run without touching the disk or the clock.

**N-22** An MSTest project covers, using an in-memory file system and an in-memory SQLite database:
- the domain rules
- the scan and staging logic
- import completion
- library actions and file moves
- collections and tags
- the guards
- the startup recovery
- the read queries
- maintenance
- thumbnails and ffmpeg parsing
- the configuration file
- the API filters and error mapping

---

## Future ideas (not implemented)

- Undo of the last action(s)
- Keyboard shortcuts for the Library and the Viewer
