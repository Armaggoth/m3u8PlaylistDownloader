# M3uDownloader

.NET 9 console app that batch-downloads authenticated HLS streams (m3u8) to MP4, then extracts audio to M4A. Designed for cookie-authenticated CDN streams (e.g. CloudFront).

## Build & Run

```bash
dotnet build M3uDownloader
dotnet run --project M3uDownloader
```

Optional overrides:
```bash
dotnet run --project M3uDownloader -- --playlist path/to/playlist.txt --cookies path/to/cookies.json --output path/to/output/root
```

## Configuration

`appsettings.json` (next to the exe) is loaded at startup via `Microsoft.Extensions.Configuration.Json`. It provides defaults for all paths and settings. CLI flags override config values.

```json
{
  "Downloader": {
    "PlaylistFile": "playlist.txt",
    "CookiesFile": "cookies.json",
    "OutputRoot": "output",
    "FfmpegSearchPaths": [ "/opt/homebrew/bin/ffmpeg", "..." ],
    "UserAgent": "Mozilla/5.0 ..."
  }
}
```

## Input Files

All files are resolved next to the exe first, then the current working directory. Copied to output on build via `CopyToOutputDirectory: PreserveNewest`.

**`appsettings.json`** — configurable defaults; committed to the repo.

**`playlist.txt`** — one entry per line, 3 space-separated fields:
```
<url> <folder> <outputFilename>
https://stream.example.com/.../index.m3u8 MyFolder video01.mp4
```
Lines starting with `#` or empty lines are ignored. Duplicate output paths are rejected at startup.
This file is in `.gitignore` — copy from `playlist.txt.example` and fill in locally.

**`playlist.txt.example`** — safe template committed to the repo.

**`cookies.json`** — flat key/value map of cookie names to values:
```json
{
  "CloudFront-Key-Pair-Id": "...",
  "CloudFront-Policy": "...",
  "CloudFront-Signature": "...",
  "site_auth_token": "..."
}
```
This file is in `.gitignore` — never commit real cookie values.

## Output Structure

```
output/
  <Folder>/
    video01.mp4          ← downloaded video
    video01.m4a          ← extracted audio (or split into video01_000.m4a, video01_001.m4a, ... if >99 MB)
```

## Progress Tracking

`progress.json` is written alongside `playlist.txt`. It persists download state across runs.

**Status transitions:**
```
NotStarted
  → DownloadingSegments   (segments being fetched individually)
  → VideoFinished          (all segments muxed into .mp4)
  → Finished               (audio extracted successfully)
```

On restart, `DownloadingSegments` entries resume from the last successfully downloaded segment (cached segments with `length > 0` are skipped). Re-downloading a `Finished` entry prompts the user.

## Architecture

```
Program.cs                        ← composition root only (wire + run)
Models/
  AppOptions.cs                   ← record: parsed CLI args
  PlaylistEntry.cs                ← record: Url, Folder, Output
  DownloadStatus.cs               ← enum: NotStarted | InProgress | DownloadingSegments | VideoFinished | Finished
  ProgressEntry.cs                ← persisted JSON model
Persistence/
  IProgressRepository.cs          ← interface: LoadAsync / SaveAsync
  JsonProgressRepository.cs       ← implementation: progress.json via System.Text.Json
Services/
  AppOptionsParser.cs             ← string[] args → AppOptions
  PlaylistParser.cs               ← playlist.txt → List<PlaylistEntry>; validates duplicates
  CookieLoader.cs                 ← cookies.json → "key=val; key=val" header string
  FfmpegLocator.cs                ← finds ffmpeg binary (known paths + PATH)
  HlsPlaylistResolver.cs          ← master m3u8 → variant → List<segmentUrl>
  SegmentDownloader.cs            ← downloads .ts segments via HttpClient; skips cached
  FfmpegService.cs                ← thin Process wrapper: MuxConcatAsync, ExtractAudioAsync, SplitAudioAsync
  AudioProcessor.cs               ← extract to .m4a, split into ≤99 MB chunks if needed
  DownloadOrchestrator.cs         ← status machine + pipeline coordinator; sole Console writer
```

**Design rules:**
- `DownloadOrchestrator` is the only class that writes to `Console` and mutates `DownloadStatus`
- Leaf services (`HlsPlaylistResolver`, `SegmentDownloader`, `FfmpegService`, `AudioProcessor`) throw exceptions on failure — they do not print
- Manual constructor injection; no DI framework
- `IProgressRepository` is the only interface — it exists for substitutability of storage, not for test mocking convenience

## Segment Download Flow

1. Fetch master playlist → pick first `#EXT-X-STREAM-INF` variant (fresh signed URLs each run)
2. Parse variant → list of absolute `.ts` segment URLs
3. Download each segment to `<output>.segments/NNNN.ts` via `HttpClient`
4. Skip segment if file exists and `Length > 0`
5. Write ffmpeg concat manifest (`segments.txt`)
6. `ffmpeg -f concat` → mux into final `.mp4`
7. Delete segments folder on success

## Dependencies

- **ffmpeg** must be installed. Default search paths (configurable in `appsettings.json`): `/opt/homebrew/bin/ffmpeg`, `/usr/local/bin/ffmpeg`, `/usr/bin/ffmpeg`, then `PATH`.
- **`Microsoft.Extensions.Configuration.Json`** (NuGet) — loads `appsettings.json` for default settings.

## Known Constraints

- Audio split uses ffmpeg's segment muxer (`-f segment -segment_size`), which splits on keyframes — chunk sizes are approximate, not exact 99 MB.
- CloudFront signed URLs expire; segment download must complete within the cookie validity window. Resuming a stale `DownloadingSegments` entry re-fetches fresh URLs from the master playlist but uses the same `cookies.json` — update cookies before resuming if the session has expired.
