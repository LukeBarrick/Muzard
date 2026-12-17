# Muzard — AI Codebase Reference

Muzard is a rich console app that lets DJs sync their Spotify and SoundCloud playlists to local MP3 files via yt-dlp, and keep those local libraries up to date as playlists change.

---

## Architecture

4-layer Clean Architecture. Dependency direction: **Domain ← Application ← Infrastructure ← Presentation**. Enforced via project references — inner layers never reference outer layers.

| Layer | Project | Responsibility |
|---|---|---|
| Domain | `Domain` | Entities, value objects, domain errors, service interfaces |
| Application | `Application` | CQRS command handlers, application abstractions, `FileHelpers` |
| Infrastructure | `Infrastructure` | Spotify API, SoundCloud API, yt-dlp, file-based config, `IOptions` binding |
| Presentation | `Muzard` | Spectre.Console menus, `IProgressReporter` impl, `Program.cs` |

---

## NuGet Packages

| Layer | Package | Version |
|---|---|---|
| Domain | `Microsoft.Extensions.Hosting.Abstractions` | 10.0.6 |
| Application | `MediatR` | 12.4.1 |
| Application | `Microsoft.Extensions.DependencyInjection.Abstractions` | 10.0.6 |
| Infrastructure | `Microsoft.Extensions.Configuration.Abstractions` | 10.0.6 |
| Infrastructure | `Microsoft.Extensions.DependencyInjection.Abstractions` | 10.0.6 |
| Infrastructure | `Microsoft.Extensions.Hosting.Abstractions` | 10.0.6 |
| Infrastructure | `Microsoft.Extensions.Options` | 10.0.6 |
| Infrastructure | `Microsoft.Extensions.Options.ConfigurationExtensions` | 10.0.6 |
| Infrastructure | `Microsoft.Extensions.Http` | 10.0.6 |
| Infrastructure | `TagLibSharp` | 2.3.0 |
| Infrastructure | `YoutubeDLSharp` | 1.2.0 |
| Presentation | `MediatR` | 12.4.1 |
| Presentation | `Microsoft.Extensions.Hosting` | 10.0.6 |
| Presentation | `Microsoft.Extensions.Hosting.Abstractions` | 10.0.6 |
| Presentation | `Spectre.Console` | 0.55.2 |

---

## Domain Model

### Entities

| Type | Key Members | Notes |
|---|---|---|
| `Playlist` | `Id`, `Name`, `Tracks: IReadOnlyList<Track>` | Aggregate root; factory `Create()` |
| `Track` | `Id`, `Title`, `Artist`, `Duration`; derived: `SearchQuery`, `SafeFileName` | `SearchQuery` = `"{Artist} - {Title}"`; `SafeFileName` strips special chars |

### Value Objects

| Type | Validates | Notes |
|---|---|---|
| `SpotifyPlaylistUrl` | Spotify playlist URL or URI | Accepts `https://open.spotify.com/playlist/{id}[?si=...]` and `spotify:playlist:{id}`; exposes `PlaylistId` |
| `SoundCloudPlaylistUrl` | SoundCloud playlist URL or URN | Accepts `soundcloud:playlists:{id}`, `https://soundcloud.com/{user}/sets/{slug}`, `https://on.soundcloud.com/...`; exposes `PlaylistUrn`, `IsUrn` |
| `DownloadPath` | Output directory path | Creates directory if absent |

### Result / Error Pattern

- `Error(code, message)` — immutable record; static `None`, `NullValue`, `Listed`; implicit cast to `Result`
- `Result` / `Result<TValue>` — railway-oriented; `IsSuccess`, `IsFailure`, `Error`, `Errors`
- All operations return `Result` or `Result<T>` — no raw exceptions cross layer boundaries

### Domain Errors

```
PlaylistErrors   — InvalidUrl | NotFound | Unauthorized | ApiError          (Spotify-specific messages)
SoundCloudErrors — InvalidUrl | NotFound | Unauthorized | ApiError          (SoundCloud-specific messages)
DownloadErrors   — InvalidPath | TrackNotFound | DownloadFailed | BinaryNotFound
ApplicationError — FileAlreadyExists | NoFilesExist | CreatePlaylistSnapshot | DeletePlaylistSnapshot
                   GetSnapshotFile | SnapshotNotFound | TrackDeletionFailed | PlaylistNotFoundByName
```

---

## Interface → Implementation Map

| Interface | Layer | Implementation | Layer |
|---|---|---|---|
| `IPlaylistFetchStrategy` | Application | `SpotifyPlaylistFetchStrategy` | Infrastructure |
| `IPlaylistFetchStrategy` | Application | `SoundCloudPlaylistFetchStrategy` | Infrastructure |
| `IArtworkProvider` | Application | `SpotifyArtworkProvider` | Infrastructure |
| `IArtworkProvider` | Application | `SoundCloudArtworkProvider` | Infrastructure |
| `IArtworkProviderResolver` | Application | `ArtworkProviderResolver` | Infrastructure |
| `ITrackArtworkTagService` | Application | `TagLibTrackArtworkTagService` | Infrastructure |
| `IPlaylistStrategyResolver` | Application | `PlaylistStrategyResolver` | Infrastructure |
| `ITrackDownloadService` | Domain | `YtDlpTrackDownloadService` | Infrastructure |
| `IPlaylistConfigRepository` | Application | `FilePlaylistConfigRepository` | Infrastructure |
| `IProgressReporter` | Application | `SpectreProgressReporter` | Presentation |

### Strategy Pattern
Handlers depend on `IPlaylistStrategyResolver` (Application layer). At runtime the resolver selects the correct `IPlaylistFetchStrategy` by calling `CanHandle(url)` for URL-based dispatch or by `PlatformName` dictionary lookup for platform-based dispatch. **No type-checking IF conditions are used anywhere.** Adding a new platform requires only: a new `IPlaylistFetchStrategy` implementation + registration in DI.

---

## CQRS Commands (MediatR)

All commands implement `IRequest<Result>`.

| Command | Inputs | Behaviour |
|---|---|---|
| `DownloadPlaylistCommand` | `PlaylistUrl`, `OutputFolder` | Resolves strategy by URL → fetches playlist → downloads each track as MP3 via yt-dlp → reports progress; accumulates per-track errors without aborting |
| `SavePlaylistsCommand` | `PlaylistNames`, `Platform` | Resolves strategy by platform name → fetches user's playlists → matches names (case-insensitive) → persists name→URL map to config |
| `RemoveTrackedPlaylistsCommand` | `PlaylistNames` | Loads config → removes named entries → saves |
| `RemoveLocalTracksCommand` | `PlaylistUrl`, `InputPath` | Resolves strategy by URL → fetches current playlist → reads `playlist-snapshot.json` → diffs → deletes MP3s for removed tracks → writes new snapshot |
| `PopulateTrackArtworkCommand` | `Platform`, `TrackId`, `FilePath` | Skips MP3s that already embed artwork → resolves `IArtworkProvider` by platform → fetches cover image for the Spotify track id / SoundCloud track URN → embeds it as the ID3 front cover |
| `SyncLibraryCommand` | `BaseDirectory`, `PlaylistNames` | Orchestrates `DownloadPlaylistCommand`, `RemoveLocalTracksCommand`, then `PopulateTrackArtworkCommand` (per track missing artwork) per playlist; creates per-playlist subdirectories |

`FileHelpers` (static) manages `playlist-snapshot.json` — a `PlaylistSnapshotEntry(Id, SafeFileName)` list used to detect removed tracks between syncs. Works for both Spotify and SoundCloud playlists.

---

## DI Registrations & Lifetimes

| Service | Lifetime | Registered in | Reason |
|---|---|---|---|
| MediatR handlers | Transient (auto) | Application | MediatR default |
| `SpotifyAuthService` | Singleton | Infrastructure | Token cache must persist |
| `SoundCloudAuthService` | Singleton | Infrastructure | Token cache must persist |
| `IPlaylistFetchStrategy` → `SpotifyPlaylistFetchStrategy` | Singleton | Infrastructure | Stateless HTTP client |
| `IPlaylistFetchStrategy` → `SoundCloudPlaylistFetchStrategy` | Singleton | Infrastructure | Stateless HTTP client |
| `IArtworkProvider` → `SpotifyArtworkProvider` / `SoundCloudArtworkProvider` | Singleton | Infrastructure | Stateless HTTP client |
| `IArtworkProviderResolver` → `ArtworkProviderResolver` | Singleton | Infrastructure | Holds provider dictionary |
| `ITrackArtworkTagService` → `TagLibTrackArtworkTagService` | Singleton | Infrastructure | Stateless file tagging |
| `IPlaylistStrategyResolver` → `PlaylistStrategyResolver` | Singleton | Infrastructure | Holds strategy dictionary |
| `ITrackDownloadService` → `YtDlpTrackDownloadService` | Scoped | Infrastructure | Per-download-session |
| `IPlaylistConfigRepository` → `FilePlaylistConfigRepository` | Singleton | Infrastructure | File-backed, stateless reads |
| `IProgressReporter` → `SpectreProgressReporter` | Singleton | Presentation | Console output |
| `MainMenu` | Transient | Presentation | |
| `ManagePlaylistsMenu` | Transient | Presentation | |
| `SyncLibraryMenu` | Transient | Presentation | |

Startup order in `Program.cs`: `.AddDomain()` → `.AddApplication()` → `.AddInfrastructure()` → `.AddPresentation()` → `.Build()`.

---

## Configuration (IOptions)

Bound in `Infrastructure/DependencyInjection.cs`. Handlers receive typed options, never raw `IConfiguration`.

**`SpotifyOptions`** (`"Spotify"` section)

| Property | Notes |
|---|---|
| `ClientId` | Spotify app client ID |
| `ClientSecret` | Spotify app client secret |
| `RedirectUri` | Default: `http://127.0.0.1:5543/callback` |
| `Market` | ISO 3166-1 alpha-2 (e.g. `"GB"`) |

**`SoundCloudOptions`** (`"SoundCloud"` section)

| Property | Notes |
|---|---|
| `ClientId` | SoundCloud app client ID |
| `ClientSecret` | SoundCloud app client secret |
| `RedirectUri` | Default: `http://127.0.0.1:5544/callback` (separate port from Spotify) |

**`YtDlpOptions`** (`"YtDlp"` section)

| Property | Notes |
|---|---|
| `BinaryPath` | Full path to `yt-dlp.exe` |
| `FfmpegPath` | Full path to `ffmpeg.exe` |
| `CookiesFromBrowser` | `"chrome"` / `"firefox"` / `"edge"` |
| `CookiesFile` | Netscape-format cookies file path |
| `JsRuntimes` | `"nodejs"` / `"deno"` |

**Spotify auth** uses PKCE OAuth: opens browser → local HTTP listener on `127.0.0.1:5543/callback` → tokens cached to `~/.djhelper/spotify-token.json`; auto-refreshed with 60 s buffer. Playlist config persisted to `~/.djhelper/playlists.json`.

**SoundCloud auth** uses OAuth 2.1 + PKCE: opens browser → local HTTP listener on `127.0.0.1:5544/callback` → tokens cached to `~/.djhelper/soundcloud-token.json`; auto-refreshed with 60 s buffer. SoundCloud issues **single-use refresh tokens** — the new refresh token is always persisted after every refresh. Authorization header: `Authorization: OAuth {access_token}` (not `Bearer`).

---

## UI Flow

```
Program.cs
└── MainMenu.RunAsync()          ← Figlet "Muzard!" banner; loops until exit
    ├── ManagePlaylistsMenu
    │   ├── Add Playlists        → SavePlaylistsCommand
    │   └── Remove Playlists     → RemoveTrackedPlaylistsCommand
    └── SyncLibraryMenu
        └── (multi-select sync)  → SyncLibraryCommand
                                    ├── DownloadPlaylistCommand  (per playlist)
                                    └── RemoveLocalTracksCommand (per playlist)
                                    └── PopulateTrackArtworkCommand (per track)
```

`SpectreProgressReporter` implements `IProgressReporter` and is called from `DownloadPlaylistCommandHandler` to emit per-track success/failure lines using Spectre.Console markup.

---

## Patterns & Conventions

- **Dependency Injection** — mandatory for all non-trivial services; static classes only for pure helpers (`FileHelpers`, `ApplicationError`)
- **Domain-Driven Design** (moderate) — aggregates (`Playlist`), value objects (`SpotifyPlaylistUrl`, `SoundCloudPlaylistUrl`, `DownloadPath`), domain errors; `IOptions<T>` is used for configuration as a pragmatic DDD exception
- **Clean Architecture** (very strict) — dependency direction enforced by project references; inner layers export interfaces, outer layers provide implementations
- **CQRS via MediatR** — all operations are `IRequest<Result>` commands with dedicated handler classes; **do not migrate to an alternative resolver unless explicitly instructed**
- **Strategy Pattern** — `IPlaylistFetchStrategy` (Application abstraction) is the per-platform fetch contract; `IPlaylistStrategyResolver` selects the correct strategy at runtime via `CanHandle(url)` for URL dispatch or `PlatformName` dictionary lookup for platform dispatch; **no type-checking IF conditions anywhere**; adding a new platform requires only a new `IPlaylistFetchStrategy` implementation + DI registration
- **Result/Error pattern** — all error propagation uses `Result`/`Result<T>` and `Error`; exceptions must not escape layer boundaries as raw exceptions
- **Try-catch** — highly localised; catch only at infrastructure boundaries (e.g. HTTP calls, file I/O, yt-dlp process); immediately convert to a typed, descriptive `Error`; never surface vague catch-all errors to callers
- **Return early on failure** — check `Result.IsFailure` immediately after each fallible call and return the error before proceeding; avoid deep nesting by not wrapping subsequent logic in `if (result.IsSuccess)` blocks
- **SOLID** — one handler per command; interfaces over concrete types; open for extension via new commands

---

## Directory Structure

```
Muzard.sln
├── Domain/                        # Layer 1 — no external dependencies
│   ├── Entities/                  # Playlist, Track
│   ├── ValueObjects/              # SpotifyPlaylistUrl, SoundCloudPlaylistUrl, DownloadPath
│   ├── Errors/                    # PlaylistErrors, SoundCloudErrors, DownloadErrors
│   ├── Services/                  # ITrackDownloadService
│   └── Common/Abstractions/       # Error, Result<T>
├── Application/                   # Layer 2 — refs Domain
│   ├── Playlists/Commands/        # CQRS command + handler pairs
│   │   ├── DownloadPlaylist/
│   │   ├── SavePlaylists/
│   │   ├── RemoveTrackedPlaylists/
│   │   ├── RemoveLocalTracks/
│   │   └── SyncLibrary/
│   └── Common/
│       ├── Abstractions/          # IPlaylistFetchStrategy, IPlaylistStrategyResolver, IPlaylistConfigRepository, IProgressReporter, ApplicationErrors
│       └── Helpers/               # FileHelpers (static)
├── Infrastructure/                # Layer 3 — refs Application
│   ├── Spotify/                   # SpotifyAuthService, SpotifyPlaylistFetchStrategy
│   ├── SoundCloud/                # SoundCloudAuthService, SoundCloudPlaylistFetchStrategy
│   ├── Common/                    # PlaylistStrategyResolver
│   ├── YtDlp/                     # YtDlpTrackDownloadService
│   ├── Config/                    # FilePlaylistConfigRepository
│   └── Options/                   # SpotifyOptions, SoundCloudOptions, YtDlpOptions, UserConfig
└── Muzard/                        # Layer 4 — refs all layers
    ├── UI/                        # MainMenu, ManagePlaylistsMenu, SyncLibraryMenu, SpectreProgressReporter
    ├── Program.cs
    └── appsettings.json
```
