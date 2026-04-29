<h1 align="center">🎵 DJHelper</h1>

<p align="center">
  A .NET 8 console application that keeps a local MP3 library in sync with your Spotify playlists — powered by <strong>yt-dlp</strong> for audio and <strong>ffmpeg</strong> for conversion.
</p>

---

## Table of Contents

- [How it works](#how-it-works)
- [Prerequisites](#prerequisites)
- [Setup](#setup)
  - [1. Spotify API credentials](#1-spotify-api-credentials)
  - [2. yt-dlp](#2-yt-dlp)
  - [3. ffmpeg](#3-ffmpeg)
  - [4. Node.js](#4-nodejs)
  - [5. Configuration](#5-configuration)
- [Usage](#usage)
  - [Manage Playlists](#manage-playlists)
  - [Sync Library](#sync-library)
- [YouTube Cookie Authentication](#youtube-cookie-authentication)
  - [Why cookies are needed](#why-cookies-are-needed)
  - [Exporting cookies via browser extension (recommended)](#exporting-cookies-via-browser-extension-recommended)
  - [Alternative: export via yt-dlp with Chrome closed](#alternative-export-via-yt-dlp-with-chrome-closed)
- [Troubleshooting](#troubleshooting)

---

## How it works

DJHelper has two distinct stages:

1. **Manage Playlists** — track which of your Spotify playlists you care about. Playlist names and their Spotify URLs are stored locally in `~/.djhelper/playlists.json`.
2. **Sync Library** — for each tracked playlist you select, DJHelper fetches the current track list from Spotify, downloads any missing tracks from YouTube as MP3s via yt-dlp, and removes any local MP3s that are no longer in the playlist.

Each playlist gets its own sub-folder inside the base directory you specify at sync time:

```
<base directory>/
  Trance/
    Artist - Track Title.mp3
    ...
  Schranz/
    Artist - Track Title.mp3
    ...
```

---

## Prerequisites

| Requirement | Version | Notes |
|---|---|---|
| [.NET SDK](https://dotnet.microsoft.com/download) | 8.0+ | |
| [yt-dlp](https://github.com/yt-dlp/yt-dlp/releases/latest) | Latest | Place anywhere, configure path below |
| [ffmpeg](https://ffmpeg.org/download.html) | Any recent | Required for MP3 conversion |
| [Node.js](https://nodejs.org/) | 18+ | Required for YouTube signature solving |
| Spotify Developer account | — | Free at [developer.spotify.com](https://developer.spotify.com) |

---

## Setup

### 1. Spotify API credentials

1. Go to [developer.spotify.com/dashboard](https://developer.spotify.com/dashboard) and create an app.
2. Set the **Redirect URI** to `http://127.0.0.1:5543/callback` in the app settings.
3. Copy your **Client ID** and **Client Secret**.

### 2. yt-dlp

Download the latest `yt-dlp.exe` from the [yt-dlp releases page](https://github.com/yt-dlp/yt-dlp/releases/latest) and save it somewhere (e.g. `C:/Tools/YT-DLP/yt-dlp.exe`).

### 3. ffmpeg

Download a build from [ffmpeg.org](https://ffmpeg.org/download.html) or install via [winget](https://winget.run/pkg/Gyan/FFmpeg):

```
winget install Gyan.FFmpeg
```

### 4. Node.js

Download and install from [nodejs.org](https://nodejs.org/). Node.js is required by yt-dlp to solve YouTube's signature challenges. Without it, some tracks will fail to download.

### 5. Configuration

Edit `DJHelper/appsettings.json` with your paths and credentials:

```json
{
  "Spotify": {
    "ClientId": "YOUR_SPOTIFY_CLIENT_ID",
    "ClientSecret": "YOUR_SPOTIFY_CLIENT_SECRET",
    "RedirectUri": "http://127.0.0.1:5543/callback",
    "Market": "GB"
  },
  "YtDlp": {
    "BinaryPath": "C:/Tools/YT-DLP/yt-dlp.exe",
    "FfmpegPath": "C:/path/to/ffmpeg.exe",
    "CookiesFromBrowser": "",
    "CookiesFile": "C:/Tools/YT-DLP/Cookies/youtube-cookies.txt",
    "JsRuntimes": "node"
  }
}
```

> **`Market`** — Set to your [ISO 3166-1 alpha-2](https://en.wikipedia.org/wiki/ISO_3166-1_alpha-2) country code (e.g. `GB`, `US`). Without this, Spotify may consider some tracks unavailable.

> **`JsRuntimes`** — Must be one of: `node`, `deno`, `bun`, `quickjs`. Set to `node` if you have Node.js installed.

---

## Usage

```
dotnet run --project DJHelper
```

On launch, a main menu is presented:

```
What would you like to do?
> Manage Playlists
  Sync Library
  Exit
```

### Manage Playlists

Select **Manage Playlists** to open the playlist management sub-menu:

```
Manage Playlists
> Add Playlists
  Remove Playlists
  Back
```

**Add Playlists**

Enter one or more playlist names exactly as they appear in your Spotify library, separated by commas:

```
Enter playlist names (comma-separated): Trance, Schranz, Hard
```

DJHelper searches your Spotify account for each name and saves the matching playlist URL to `~/.djhelper/playlists.json`. Any names not found in your library are reported as errors.

**Remove Playlists**

A multi-select list of all currently tracked playlists is shown. Use `Space` to toggle and `Enter` to confirm. Selected playlists are removed from `~/.djhelper/playlists.json` — local MP3 files are not deleted.

```
Select playlists to remove: (Press <space> to toggle, <enter> to confirm)
  [ ] Trance
  [x] Hard
  [ ] Schranz
```

### Sync Library

Select **Sync Library** to download and update your local MP3 files.

1. A multi-select list of all tracked playlists is shown — choose which ones to sync.
2. Enter the base directory where playlist folders should be created/updated.

```
Select playlists to sync: (Press <space> to toggle, <enter> to confirm)
  [x] Trance
  [x] Schranz
  [ ] Hard

Enter base directory for sync: C:/Music
```

For each selected playlist, DJHelper will:

- Fetch the current track list from Spotify.
- Download any tracks not already present locally as MP3s via yt-dlp, saving them to `<base directory>/<playlist name>/Artist - Title.mp3`.
- Remove any local MP3 files that are no longer in the playlist on Spotify.

Progress is reported per track as each download completes.

---

## YouTube Cookie Authentication

### Why cookies are needed

YouTube rate-limits and bot-checks unauthenticated requests. Without valid cookies, yt-dlp will encounter errors such as:

> `Sign in to confirm you're not a bot. Use --cookies-from-browser or --cookies for the authentication.`

Providing cookies from a browser session where you are logged into YouTube resolves this.

### Exporting cookies via browser extension (recommended)

This method works while Chrome is open and is the most reliable approach, since Chrome 127+ uses App-Bound Encryption that prevents yt-dlp from reading cookies directly from the browser profile.

1. Install the **[Get cookies.txt LOCALLY](https://chromewebstore.google.com/detail/get-cookiestxt-locally/cclelndahbckbenkjhflpdbgdldlbecc)** extension in Chrome.
2. Navigate to [youtube.com](https://www.youtube.com) and ensure you are signed in.
3. Click the extension icon in the toolbar.
4. Select **Current Site** and click **Export**.
5. Save the downloaded file to the path configured in `CookiesFile` (e.g. `C:/Tools/YT-DLP/Cookies/youtube-cookies.txt`).
6. Ensure `appsettings.json` has `CookiesFromBrowser` set to `""` and `CookiesFile` pointing to the exported file.

> **Note:** YouTube cookies expire periodically. If you start seeing bot-check errors again, re-export the cookies file using the same steps above.

### Alternative: export via yt-dlp with Chrome closed

If you prefer not to use a browser extension, close all Chrome windows completely and run:

```
C:/Tools/YT-DLP/yt-dlp.exe --cookies-from-browser chrome --cookies C:/Tools/YT-DLP/Cookies/youtube-cookies.txt --skip-download "https://www.youtube.com"
```

> This will fail if Chrome is running, as Chrome locks its cookie database while open.

---

## Troubleshooting

<details>
<summary><strong>Sign in to confirm you're not a bot</strong></summary>

Your cookies file is missing, expired, or incomplete. Re-export it using the browser extension method described above.

</details>

<details>
<summary><strong>Could not copy Chrome cookie database</strong></summary>

Chrome is open. Either close it and retry, or use the browser extension export method instead.

</details>

<details>
<summary><strong>Failed to decrypt with DPAPI</strong></summary>

Chrome 127+ uses App-Bound Encryption. The `CookiesFromBrowser` approach no longer works with Chrome. Use the browser extension export method instead.

</details>

<details>
<summary><strong>Ignoring unsupported JavaScript runtime(s)</strong></summary>

The value in `JsRuntimes` is incorrect. Valid values are: `node`, `deno`, `bun`, `quickjs`. Ensure Node.js is installed and set `"JsRuntimes": "node"`.

</details>

<details>
<summary><strong>yt-dlp or ffmpeg not found</strong></summary>

Verify the paths in `appsettings.json` are correct. You can leave `BinaryPath` and `FfmpegPath` empty if both executables are on your system `PATH`.

</details>

<details>
<summary><strong>Track not found</strong></summary>

Some tracks may not be available on YouTube, or the search query didn't match a suitable result. These are reported at the end of the sync run and can be downloaded manually.

</details>

<details>
<summary><strong>Playlist not found when adding</strong></summary>

The name entered must match a playlist in your Spotify library exactly (case-insensitive). Check the name in the Spotify app and retry.

</details>
