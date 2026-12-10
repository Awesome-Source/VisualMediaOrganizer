# VisualMediaOrganizer – Architecture

This document is a technical overview of the code. For what the app does, see [specification.md](specification.md).

## 1. Overview

VisualMediaOrganizer is a single ASP.NET Core process (.NET 10, Windows) that does two jobs:
- It serves a static frontend from `wwwroot`.
- It exposes a JSON API under `/api`.

Metadata lives in a SQLite database inside the media store. Media files live in folders next to it. ffmpeg is an optional external program used to make thumbnails.

```
Browser (wwwroot: HTML + vanilla ES modules + app.css)
   │  fetch JSON / Server-Sent Events / <img>, <video> by id
   ▼
Api  (Minimal API endpoint groups under /api, JsonContentTypeFilter, ApiExceptionHandler)
   │
   ▼
Application  (use cases: scan, review, import completion, library actions, collections, tags,
   │          maintenance, recovery, guards)
   ├──────────────► Domain  (entities, enums, pure rules – no IO)
   ▼
Infrastructure  (Apollo repositories and queries, DB patches, IFileSystem, hashing, thumbnails,
   │             jobs and progress, media store moves and move journal)
   ▼
SQLite (<MediaStorePath>\VisualMediaOrganizer.db)   Media store folders   ffmpeg (optional)
```

Startup and composition (`Program.cs`, `Startup/`) wire everything together. Every service is a singleton; database
accessors are created per operation.

## 2. Solution and projects

The solution is [VisualMediaOrganizer.slnx](VisualMediaOrganizer.slnx).

| Project | Target | Packages | References | Purpose |
|---|---|---|---|---|
| [Apollo/Apollo.Core.csproj](Apollo/Apollo.Core.csproj) | net10.0 | Microsoft.Extensions.Logging.Abstractions | – | Generic DB abstractions: accessor, transactions, row parser, patches, `DatabaseInitializer` |
| [Apollo.Sqlite/Apollo.Sqlite.csproj](Apollo.Sqlite/Apollo.Sqlite.csproj) | net10.0 | Microsoft.Data.Sqlite | Apollo.Core | SQLite implementation: `SqliteDataBaseAccessor`, `SqliteWithinTransactionExecutor`, `SqliteRowParser` |
| [VisualMediaOrganizer/VisualMediaOrganizer.csproj](VisualMediaOrganizer/VisualMediaOrganizer.csproj) | net10.0-windows | NLog.Web.AspNetCore, System.Drawing.Common | Apollo.Core, Apollo.Sqlite | The web app: backend and `wwwroot` |
| [VisualMediaOrganizer.Tests/VisualMediaOrganizer.Tests.csproj](VisualMediaOrganizer.Tests/VisualMediaOrganizer.Tests.csproj) | net10.0-windows | MSTest, Microsoft.NET.Test.Sdk | VisualMediaOrganizer | Unit tests |

### Apollo extensions used by the app

Apollo stays free of app-specific code. On top of the basic accessor, the app relies on these extensions:
- `ExecuteInTransaction` (immediate) and `ExecuteInReadTransaction` (deferred) on `IDatabaseAccessor`
- `ExecuteOutsideTransaction(sql)`, used for `PRAGMA journal_mode=WAL`
- `DatabaseInitializer.Run(patches, oneTimeSetup)`: the setup callback runs before the patches
- `SqliteDataBaseAccessor.BackupTo(IDatabaseConnectionConfiguration target)`, built on `SqliteConnection.BackupDatabase`
- nullable getters for `DateTime`, `long`, `double` and `bool`, plus a `double` getter, on `IRowParser`
- `null` parameter values converted to `DBNull.Value`
- `ILogger` logging, passed in by the caller and routed to NLog

## 3. Layers (in `VisualMediaOrganizer/`)

| Layer | Folder | Responsibility |
|---|---|---|
| Startup | [Startup/](VisualMediaOrganizer/Startup/) | Reads and validates `config.json`, sets up NLog, registers the services, runs the startup pipeline |
| Api | [Api/](VisualMediaOrganizer/Api/) | Endpoint groups, request/response contracts, paging and cursors, query parsing, SSE streams, content-type filter, exception → ProblemDetails mapping |
| Application | [Application/](VisualMediaOrganizer/Application/) | Use cases; transaction and guard scopes; background job runners; startup recovery |
| Domain | [Domain/](VisualMediaOrganizer/Domain/) | Entities, enums and pure rules (validation, classification, aggregation, path and name rules); domain exceptions. No IO |
| Infrastructure | [Infrastructure/](VisualMediaOrganizer/Infrastructure/) | Database (patches, repositories, read queries), file system, thumbnails, jobs and progress, media store moves |

Dependencies point downward: Api → Application → Infrastructure/Domain. Infrastructure uses Domain types.

### Key classes

**Startup**
- `AppConfigFile` reads `%APPDATA%\VisualMediaOrganizer\config.json` and creates the placeholder file if it is missing.
- `MediaStoreConfigValidator` checks `MediaStorePath`.
- `AppDataPaths` holds the paths under `%APPDATA%`.
- `NLogConfigurator` sets up the NLog targets and rules in code.
- `ServiceRegistration` (`AddVisualMediaOrganizer`) is the composition root.
- `StartupPipeline` creates the folders, runs the DB setup (WAL and patches), then the recovery.

**Api**
- `ApiEndpoints` registers the API services and maps all groups under `/api`, applying `JsonContentTypeFilter` (415).
- `ApiExceptionHandler` maps domain exceptions to ProblemDetails.
- `CursorCodec` encodes and decodes the base64url keyset cursors.
- `Paging` handles offset paging; `QueryParsing` parses the enum, sort and dir parameters.
- `MediaFileResults` builds file and thumbnail results: range support, caching headers, placeholders.
- `JobEventStreams` writes the SSE streams (global and per job).

**Application**
- `GuardService` enforces the guard table and throws `GuardConflictException`, which becomes a 409.
- `LibraryActionScope` runs a library action:
  1. acquires a coordinator lease and checks the guard
  2. runs the work in one immediate transaction while it collects file changes (`StoreChanges`)
  3. applies the moves just before the commit, undoing them if anything fails
  4. after the commit, runs the deletes
- `StagingActionScope` follows the same pattern for staging edits (lease, guard, `Ready` check, transaction).
- **Library use cases:**
  - `AssignCollectionService`, `MarkIrrelevantService`, `MediaTaggingService` and `FileTimestampService`
  - `MediaItemRelocator` computes new store paths and moves
  - `MediaSelection` and `SelectionSummaryService`
- **Collections and tags:**
  - `CollectionResolver` resolves a `collectionId` or `newCollectionName`
  - `CollectionService` handles create, rename, merge and delete
  - `TagService` handles create, rename, merge and delete of labels, locations and people
- **Staging:**
  - `StagingDecisionService`
  - `PendingImportService` cancels the pending import
  - `PendingImportDiscarder` deletes the staging data and thumbnails
  - `PendingImportQueryService` reports state, counts and notices
- **Scanning:**
  - `ScanService` validates the root, applies the guard and starts the job
  - `ScanRootValidator`
  - `ScanJobRunner` drives the phases
  - `SourceFileScanner` reads the metadata, hash and orientation of each file
  - `StagingClassificationStep` classifies the files and creates the detected collections
  - `StagingWriter` writes the staged rows in batches
- **Importing:**
  - `ImportCompletionService` validates the decisions and starts the job
  - `ImportCompletionRunner`, with its two steps `IrrelevantDecisionStep` and `CollectionDecisionStep`
- **Maintenance:** `VerifyStoreService`/`VerifyStoreRunner`, `DatabaseBackupService`, `RebuildThumbnailsService` and `EmptyTrashService`
- **Recovery:** `StartupRecovery` (steps 0–4), using `StoreMoveRecovery` to repair the move journal
- **Other:**
  - `ThumbnailService` resolves the item, serves the cached file or generates it, and handles placeholders and ETags
  - `SettingsService` returns the read-only settings and runs the ffmpeg test
  - `JobQueryService` serves the job history, running jobs and cancel

**Domain**
- **Media** ([Domain/Media/](VisualMediaOrganizer/Domain/Media/)):
  - `MediaItem`, `IrrelevantItem` and `MediaFileData`
  - `FileTypeRegistry` (the supported types), with `FileTypeInfo` and `ThumbnailRenderer`
  - `FileTimestampRule`
- **Staging** ([Domain/Staging/](VisualMediaOrganizer/Domain/Staging/)):
  - `PendingImport`, `StagedItem` and `ScannedFile`
  - `StagingAggregator` merges duplicates and applies the prestructured prefill and year conflicts
  - `StagedItemClassifier` classifies an item as New, KnownIrrelevant or AlreadyInLibrary
  - `PrestructuredPathParser`
- **Collections** ([Domain/Collections/](VisualMediaOrganizer/Domain/Collections/)):
  - `Collection`
  - `CollectionNameValidator`
  - `CollectionNameConflict`
- **Tags** ([Domain/Tags/](VisualMediaOrganizer/Domain/Tags/)):
  - `Tag`, `TagKind` and `TagNameRules`
  - `TagNameTakenException`
- **Paths** ([Domain/Paths/](VisualMediaOrganizer/Domain/Paths/)):
  - `StoredPaths` builds the `library/…` and `trash/…` paths and their keys
  - `CollisionNameGenerator` adds the ` (2)`, ` (3)` suffixes
  - `RelativePaths`
- **Store** ([Domain/Store/](VisualMediaOrganizer/Domain/Store/)):
  - `StoreMove` (one file or folder move)
  - `StoreRetryPolicy` (3 attempts, 100 and 500 ms)
  - `StoreMoveFailedException`
- **Jobs** ([Domain/Jobs/](VisualMediaOrganizer/Domain/Jobs/)): `ImportJob`, `JobCounters`, and the job kind and status enums
- **Common** ([Domain/Common/](VisualMediaOrganizer/Domain/Common/)):
  - `SearchKey` (NFC + upper-case invariant)
  - `LocalYear`
  - the exceptions `DomainValidationException`, `GuardConflictException` and `NotFoundException`

**Infrastructure**
- **Database** ([Infrastructure/Database/](VisualMediaOrganizer/Infrastructure/Database/)):
  - `MediaStoreDatabase` builds the connection string from the media store path and creates backup targets
  - `DatabaseAccessorFactory` creates one accessor per operation
  - `ReadOnlyDatabase` runs a deferred read transaction on a fresh accessor
  - `DatabaseSetup` sets WAL mode and runs `PatchCatalog`
  - `PatchInfoRepository`
  - `SelectionWriter` handles the Selection table
  - `DbTime` and `DbEnum` are the column conventions
  - `TagTables` maps a tag kind to its tables
- **Repositories** ([Infrastructure/Database/Repositories/](VisualMediaOrganizer/Infrastructure/Database/Repositories/)): the write side, one repository per table group (media items, irrelevant items, collections, tags, media tags, pending import, staged items, staged warnings, import jobs, known hashes).
- **Queries** ([Infrastructure/Database/Queries/](VisualMediaOrganizer/Infrastructure/Database/Queries/)): the read side.
  - `MediaQueryRepository` and `StagedQueryRepository`: filters, keyset pages, ids, ranges, neighbors, lookup
  - `KeysetQueryBuilder` and `KeysetPosition`
  - `TagQueryRepository`, `CollectionQueryRepository` and `StatsQueryRepository`
- **File system** ([Infrastructure/FileSystem/](VisualMediaOrganizer/Infrastructure/FileSystem/)):
  - `IFileSystem`, implemented by `PhysicalFileSystem`
  - `MediaStorePaths` holds the root, subfolders and DB file, and refuses paths outside the store
  - `MediaStoreLayout` creates the folders
  - `DirectoryWalker`, `FileHasher`, `FileMetadataReader` and `OrientationReader`
  - `VerifiedFileCopier` copies via a temp file, computing the hash while it copies, then renames
  - `TargetPathResolver` resolves target paths and collisions
  - `ThumbnailPaths` and `StagingThumbnailFolder`
  - `EmptyFolderCleaner`
- **Thumbnails** ([Infrastructure/Thumbnails/](VisualMediaOrganizer/Infrastructure/Thumbnails/)):
  - `ThumbnailGenerator` handles per-key locking, bounded parallelism, the temp file and rename, and the choice of renderer
  - `GdiThumbnailRenderer`
  - `FfmpegLocator` resolves the configured path lazily
  - `FfmpegRunner` runs ffmpeg with a timeout
  - `FfmpegOutputParser` reads the version and duration
  - `PlaceholderImages` (SVG)
  - `ThumbnailSpec` and `ThumbnailOptions`
- **Jobs** ([Infrastructure/Jobs/](VisualMediaOrganizer/Infrastructure/Jobs/)):
  - `JobCoordinator` tracks the running jobs (one per kind), serializes guard checks with job starts, and hands out action leases
  - `RunningJob` holds a running job's cancellation and progress
  - `JobProgressTracker` tracks phase, counts and ETA, throttled
  - `JobEventBus` is an in-process publish/subscribe for job events
- **Store** ([Infrastructure/Store/](VisualMediaOrganizer/Infrastructure/Store/)):
  - `StoreChanges` collects the moves and deletes of one action
  - `StoreChangeExecutor` applies the moves (journaled), reverts them, and runs the deletes
  - `StoreFileMover` moves files and folders with retries
  - `StoreMoveJournal` writes and reads `store_moves.json` atomically

## 4. Key runtime flows

### Startup
1. `Program.Main` → `NLogConfigurator.Configure()`. Logging works before the config is read, so configuration errors reach the log.
2. `AppConfigFile.Load()` → `MediaStoreConfigValidator.Validate()` → `FfmpegOptions`. A `StartupConfigurationException` stops the process with exit code 1.
3. `AddVisualMediaOrganizer(mediaStorePath, ffmpegOptions)` and `AddVisualMediaOrganizerApi()`.
4. `StartupPipeline.Run()`:
   1. `MediaStoreLayout.Ensure()`
   2. `DatabaseSetup.Run()`: WAL, then the patches
   3. `StartupRecovery.Run()`
5. The middleware is set up: `UseExceptionHandler`, `UseDefaultFiles`, `UseStaticFiles`, `MapVisualMediaOrganizerApi`.

### Request handling
An endpoint (in `Api/<Group>/…Endpoints.cs`) binds the request and calls an Application service or a read query.
- Reads use `ReadOnlyDatabase` and a query repository, inside a deferred transaction.
- Writes use a service, which goes through `LibraryActionScope` or `StagingActionScope`.
- Exceptions bubble up to `ApiExceptionHandler`.

### Library action (example: assign collection)
1. `AssignCollectionService` → `LibraryActionScope.Run(movesFiles: true, …)`.
2. `JobCoordinator.EnterAction(guard)`: the guard is checked and the lease taken under one lock.
3. Inside the immediate transaction:
   1. The ids are written to the Selection table.
   2. `CollectionResolver` resolves or creates the collection.
   3. `MediaItemRelocator` computes the new `StoredPath`, resolves collisions, updates the rows and adds a `StoreMove` to `StoreChanges`.
4. Still inside the transaction, `StoreChangeExecutor.Apply()`:
   1. writes the journal
   2. calls `StoreFileMover.Move` for each move
   3. on failure, reverts the moves and throws `StoreMoveFailedException` (409); the transaction rolls back
5. If the commit fails, the scope reverts the performed moves. After a successful commit, `StoreChangeExecutor.Finish()` deletes the journal and runs the best-effort deletes.

### Scan job
1. `ScanService` validates the root (`ScanRootValidator`) and calls `JobCoordinator` to check the guard and register the job atomically. It then creates the `ImportJob` and the `PendingImport` (status `Scanning`) and starts `ScanJobRunner` in the background.
2. `ScanJobRunner` runs the phases:
   1. `DirectoryWalker` lists the files
   2. `SourceFileScanner` hashes them with `FileHasher` and reads metadata and orientation, using bounded parallel work
   3. `StagingAggregator` merges duplicates and adds the prestructured detection
   4. `StagingClassificationStep` looks up the known hashes and creates the detected collections
   5. `StagingWriter` writes the rows in batches of 500
   6. the pending import is set to `Ready`
3. Progress goes through `JobProgressTracker` → `JobEventBus` → SSE.

### Import completion job
1. `ImportCompletionService` checks the guard, the state and the decisions under the coordinator lock, then starts `ImportCompletionRunner`.
2. `IrrelevantDecisionStep` handles all irrelevant decisions in one transaction.
3. `CollectionDecisionStep` handles each item:
   1. `TargetPathResolver` picks the target path
   2. `CopyTempPath` is recorded
   3. `VerifiedFileCopier` copies the file and checks its hash
   4. one transaction inserts the `MediaItem` and deletes the staged row (and the `IrrelevantItem`)
   5. after the commit, the trash file is deleted and the staged thumbnail is copied
4. The runner clears the pending import, or returns it to `Ready` with the failed items.

### Jobs and SSE
- `JobCoordinator` keeps `RunningJob` entries in memory, at most one per `JobKind`.
- Runners report progress through `JobProgressTracker`, which publishes to `JobEventBus`.
- `JobEventStreams` subscribes each SSE connection to the bus with a bounded channel. It sends a snapshot first, then progress events; the per-job stream also sends `finished`.
- The frontend's `shell/job-state.js` consumes the global stream; `jobs/job-progress.js` consumes the per-job streams.

### Thumbnails
`ThumbnailService` resolves the item and its source path (store file, or the first available staging source), then calls `ThumbnailGenerator`:
1. An existing cached file is served as is.
2. Otherwise one generation per key runs, under the parallelism semaphore. It renders with `GdiThumbnailRenderer`, or with `FfmpegRunner` (frame at 10 % for videos), into a temp file, then renames it into place.
3. If neither renderer works, an SVG placeholder is served and not saved.

### Startup recovery
`StartupRecovery.Run()`:
1. `StoreMoveRecovery` repairs `store_moves.json`.
2. Running jobs are marked `Interrupted`.
3. A pending import in `Scanning` is discarded by `PendingImportDiscarder`.
4. A pending import in `Importing` has its temp files deleted and is set back to `Ready`.
5. Leftover selections are deleted, and the staging thumbnails are cleared when no pending import exists.

## 5. Database

The database is SQLite in WAL mode, with foreign keys on and a 30-second busy timeout. The patches are in
[Infrastructure/Database/Patches/](VisualMediaOrganizer/Infrastructure/Database/Patches/) and are listed in order in `PatchCatalog`:

| Patch | Tables |
|---|---|
| `Patch0000_JobsSelection` | `ImportJob` (kind, status, times, root path, counters, `ErrorLogJson`, `ReportJson`), `Selection`, `SelectionItem` |
| `Patch0001_Collection` | `Collection` (`Year`, `Name`, `NormalizedName`; unique `(Year, NormalizedName)`) |
| `Patch0002_Tags` | `Label`, `Person`, `Location` (`Name` unique, `NameKey`, `UsageCount`, `LastUsedUtc`) |
| `Patch0003_MediaItem` | `MediaItem` (file data, `CollectionId`, tag counters, "none" marks, generated `IsLabeled` / `IsLocated` / `IsPeopleTagged` / `IsFullyProcessed`, `StoredPath` / `StoredPathKey`), join tables `MediaLabel`, `MediaPerson`, `MediaLocation` |
| `Patch0004_IrrelevantItem` | `IrrelevantItem` |
| `Patch0005_Staging` | `PendingImport` (`CHECK (Id = 1)`), `StagedItem`, `StagedSourceFile`, `StagedWarning` |

Conventions:
- **Timestamps:** `SqlPatch.Timestamp("X")` creates the `XTicks` and `XIso` columns. `DbTime` writes both and reads only the ticks.
- **Enums** are stored as TEXT names (`DbEnum`).
- **Search keys and normalized names** are computed in C# (`SearchKey`) on every insert and rename.
- **Bulk actions** go through the `Selection` table (`SelectionWriter`), never through `IN (...)` lists of ids. The known-hash lookup during a scan uses bounded `IN` lists of at most 500 values.
- **Indexes:** see N-13 in the specification. The join tables and `SelectionItem` are `WITHOUT ROWID`.
- **Patch bookkeeping:** `PatchInfoRepository` creates its own `PatchInfo` table.

## 6. Frontend (`VisualMediaOrganizer/wwwroot/`)

Each page is a static HTML file that loads one entry module from `js/pages/`. The pages are `index.html` (Dashboard),
`library.html`, `import.html`, `collections.html`, `tags.html` and `settings.html`. Every page loads
`js/shell/theme-boot.js` in `<head>` (a blocking script), so the theme is applied before the first paint.

| Folder | Role | Key files |
|---|---|---|
| [js/core/](VisualMediaOrganizer/wwwroot/js/core/) | Helpers with no UI of their own | `api.js` (JSON client, `{}` bodies, ProblemDetails → `ApiError`), `dom.js` (`el`, `setBlocked`, `debounce`), `guards.js` (client-side mirror of the guards), `url-state.js` (query string and `#item=`), `sse.js`, `dialog.js`, `toast.js`, `format.js`, `thumbnail-url.js` |
| [js/shell/](VisualMediaOrganizer/wwwroot/js/shell/) | The frame of every page | `page-shell.js` (`initPage`: header, nav, indicator, theme toggle), `job-state.js` (global SSE state), `job-indicator.js`, `theme-boot.js`, `theme.js`, `theme-toggle.js` |
| [js/controls/](VisualMediaOrganizer/wwwroot/js/controls/) | Reusable widgets | `tag-input.js` (combobox + recent chips), `collection-picker.js`, `tri-state.js`, `tabs.js`, `pager.js` |
| [js/grid/](VisualMediaOrganizer/wwwroot/js/grid/) | The virtualized tile grid shared by the Library and the review | `grid-controller.js` (toolbar, selection, lookup after actions), `virtual-grid.js`, `grid-layout.js` (rows + month headers), `grid-data.js` (keyset paging), `selection.js`, `rubber-band.js`, `tiles.js`, `grid-source.js` (the `GridSource` contract), `library-source.js`, `staging-source.js` |
| [js/actions/](VisualMediaOrganizer/wwwroot/js/actions/) | Panels that change data | `library-action-panel.js`, `tag-section.js` (labels / locations / people + "none" mark), `staging-action-panel.js`, `staging-decisions.js` |
| [js/viewer/](VisualMediaOrganizer/wwwroot/js/viewer/) | The overlay viewer | `viewer.js` (open/close, neighbors, preload, advance, deep link), `media-stage.js` (image / video / fallbacks), `image-zoom.js`, `metadata-panel.js`, `timestamp-editor.js` |
| [js/jobs/](VisualMediaOrganizer/wwwroot/js/jobs/) | Job UI used by Import and Settings | `job-progress.js` (per-job SSE + cancel), `verify-report.js` |
| [js/pages/](VisualMediaOrganizer/wwwroot/js/pages/) | One entry module per page | `dashboard.js`, `collections.js`, `tags.js`, `settings.js`; `library/` (`library-page.js`, `sidebar.js`, `year-collection-tree.js`, `filter-bar.js`, `tag-filter.js`, `library-filters.js`); `import/` (`import-page.js` wizard, `scan-step.js`, `review-step.js`, `review-sidebar.js`, `assign-tree.js`, `add-collection-form.js`, `staging-filter-bar.js`, `warnings-list.js`, `known-items-list.js`, `summary-step.js`, `job-history.js`) |

The grid is independent of its data. `grid-controller.js` works against a `GridSource` (page, ids, range, lookup,
neighbors). `library-source.js` implements it for `/api/media`, `staging-source.js` for `/api/imports/pending/items`.

[css/app.css](VisualMediaOrganizer/wwwroot/css/app.css) is the only stylesheet:
- CSS custom properties for the dark theme (the default) and for `[data-theme="light"]`
- primary `#1e30f7` with its derived hover, active and tint colors
- a hard-coded dark viewer
- drawer layouts below 1100 px

The browser stores four preferences in localStorage: `vmo.theme`, `vmo.tileSize`, `vmo.advanceAfterAction` and `vmo.lastScanPath`.

## 7. Tests (`VisualMediaOrganizer.Tests/`)

The tests use MSTest and never touch the real disk or the clock.

Helpers in [TestSupport/](VisualMediaOrganizer.Tests/TestSupport/):
- `TestMediaStore` builds the real service graph (`AddVisualMediaOrganizer`) with these replacements:
  - `InMemoryFileSystem`: an `IFileSystem` with case-insensitive, case-preserving names
  - `InMemoryMediaStoreDatabase`: shared-cache in-memory SQLite
  - `TestTimeProvider`: a fixed clock
  - retries without delays
- `TestFiles`, `LibrarySeeder`, `ImportSteps` and `AssertEx` set up typical states.

| Folder | Covers |
|---|---|
| `Api/` | exception → ProblemDetails mapping, cursor codec, JSON content-type filter |
| `Domain/` | collection name validation, file type registry, prestructured parsing, search keys and paths, classification, aggregation |
| `Scanning/`, `Staging/` | scan end to end, staging decisions |
| `Importing/` | import completion (collisions, reuse, changed or missing sources, return from the trash) |
| `Library/` | assign collection, mark irrelevant, file timestamp rule, tagging and "none" rules, collections, tags |
| `Store/` | file mover: moves, undo, retries, containment |
| `Guards/`, `Recovery/` | guard matrix, startup recovery, move-journal repair |
| `Queries/` | keyset paging, neighbors, ranges, search, selection summary, staging queries, tag queries |
| `Maintenance/` | verify store, empty trash, backup, rebuild thumbnails |
| `Thumbnails/` | thumbnail generator, ffmpeg output parsing and locator |
| `Startup/` | `config.json` handling |

There are no HTTP integration tests.

## 8. Important files and folders

```
VisualMediaOrganizer.slnx                  solution (4 projects)
README.md                                  prerequisites, configuration, how to run, future ideas
specification.md                           realized requirements
architecture.md                            this document
Apollo/                                    generic DB abstractions (Apollo.Core)
  DatabaseInitializer.cs                   applies IDatabasePatch list, one-time setup callback
  Interfaces/                              IDatabaseAccessor, IWithinTransactionExecutor, IRowParser, IDatabasePatch, IPatchInfoRepository
Apollo.Sqlite/                             SQLite implementation of Apollo
  SqliteDataBaseAccessor.cs                one connection; transactions; outside-transaction exec; BackupTo
VisualMediaOrganizer/                      the web app
  Program.cs                               entry point: logging, config, services, startup pipeline, middleware
  appsettings.json                         logging defaults and AllowedHosts=localhost only
  Properties/launchSettings.json           URL/port and browser launch (not modified by the app)
  VisualMediaOrganizer.http                sample API requests
  Startup/                                 config.json, NLog, service registration, StartupPipeline
  Api/                                     endpoint groups (Media, Imports, Collections, Tags, Stats, Jobs, Settings, Maintenance) + Common
  Application/                             use cases (Library, Staging, Scanning, Importing, Collections, Tags, Maintenance, Recovery, Guards, Jobs, Thumbnails, Settings)
  Domain/                                  entities and rules (Media, Staging, Collections, Tags, Paths, Store, Jobs, Common)
  Infrastructure/
    Database/                              connection, accessor factory, setup, conventions
      Patches/                             schema patches 0000–0005 + PatchCatalog
      Repositories/                        write-side repositories
      Queries/                             read-side queries, keyset paging, filters
    FileSystem/                            IFileSystem, store paths/layout, walker, hasher, copier, metadata/orientation
    Thumbnails/                            generator, GDI+ renderer, ffmpeg locator/runner/parser, placeholders
    Jobs/                                  JobCoordinator, JobEventBus, progress tracking
    Store/                                 StoreChangeExecutor, StoreFileMover, StoreMoveJournal
  wwwroot/                                 static frontend (6 pages, css/app.css, js/ modules)
VisualMediaOrganizer.Tests/                MSTest project
  TestSupport/                             in-memory file system and DB, fixed clock, seeders
```

Runtime locations outside the repository:
- `%APPDATA%\VisualMediaOrganizer\config.json`: media store and ffmpeg path
- `%APPDATA%\VisualMediaOrganizer\logs\`: NLog files
- `<MediaStorePath>\`: database, media folders, thumbnails, backups, move journal
