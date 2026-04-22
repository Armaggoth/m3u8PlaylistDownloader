# M3uDownloader

A .NET 9 command-line tool that batch-downloads password-protected video streams (HLS / m3u8 format) and saves them as MP4 files. It also automatically extracts the audio track to an M4A file. Built for streams protected by CloudFront signed cookies.

---

## What does it do?

1. Reads a list of stream URLs from `playlist.txt`
2. Authenticates every request using cookies from `cookies.json`
3. Downloads each stream segment-by-segment (so it can resume if interrupted)
4. Stitches the segments into a single `.mp4` file using `ffmpeg`
5. Extracts the audio track to a `.m4a` file
6. Tracks progress in `progress.json` so you can stop and restart at any time

---

## Requirements

- [.NET 9 SDK](https://dotnet.microsoft.com/download)
- [ffmpeg](https://ffmpeg.org/download.html) — must be installed and on your PATH (or in `/opt/homebrew/bin`, `/usr/local/bin`, `/usr/bin`)

Install ffmpeg on macOS:
```bash
brew install ffmpeg
```

---

## Quick Start

### 1. Clone the repo
```bash
git clone https://github.com/YOUR_USERNAME/m3u-downloader.git
cd m3u-downloader
```

### 2. Add your cookies
Copy the example and fill in your real cookie values:
```bash
cp M3uDownloader/cookies.json.example M3uDownloader/cookies.json
```

Open `M3uDownloader/cookies.json` and paste your cookie values (see [Cookies](#cookies) section below).

### 3. Add your playlist
Copy the example and fill in the streams you want to download:
```bash
cp M3uDownloader/playlist.txt.example M3uDownloader/playlist.txt
```

Edit `M3uDownloader/playlist.txt` and add your entries (see [Playlist](#playlist-format) section below).

> **Note:** `playlist.txt` is in `.gitignore` — your personal download list will never be committed to git.

### 4. Run
```bash
dotnet run --project M3uDownloader
```

---

## Build

```bash
dotnet build M3uDownloader
```

---

## Run Options

```bash
dotnet run --project M3uDownloader
```

You can override any default via `appsettings.json` (see [Configuration](#configuration) below) or via CLI flags at runtime:

```bash
dotnet run --project M3uDownloader -- \
  --playlist path/to/playlist.txt \
  --cookies  path/to/cookies.json \
  --output   path/to/output/root
```

| Flag | Default (from appsettings.json) | Description |
|---|---|---|
| `--playlist` | `playlist.txt` (next to exe) | Path to your playlist file |
| `--cookies` | `cookies.json` (next to exe) | Path to your cookies file |
| `--output` | `output` | Root folder where downloads are saved |

CLI flags always take precedence over `appsettings.json`.

---

## Configuration

`appsettings.json` (committed to the repo) controls all defaults. Edit it to change paths, the ffmpeg search list, or the user-agent string without touching code:

```json
{
  "Downloader": {
    "PlaylistFile": "playlist.txt",
    "CookiesFile": "cookies.json",
    "OutputRoot": "output",
    "FfmpegSearchPaths": [
      "/opt/homebrew/bin/ffmpeg",
      "/usr/local/bin/ffmpeg",
      "/usr/bin/ffmpeg"
    ],
    "UserAgent": "Mozilla/5.0 ..."
  }
}
```

The app loads `appsettings.json` from the directory next to the executable (the build output folder) using `Microsoft.Extensions.Configuration.Json`.

---

## Playlist Format

`playlist.txt` — one download per line, three space-separated columns:

```
<stream-url>  <folder>  <output-filename>
```

Example:
```
https://stream.example.com/course/01/index.m3u8  MyCourse  lesson01.mp4
https://stream.example.com/course/02/index.m3u8  MyCourse  lesson02.mp4
```

- Lines starting with `#` are treated as comments and ignored
- Blank lines are ignored
- The `<folder>` column creates a subfolder inside the output root
- Duplicate output filenames in the same run are rejected at startup

Output files will be saved to:
```
output/
  MyCourse/
    lesson01.mp4
    lesson01.m4a
    lesson02.mp4
    lesson02.m4a
```

---

## Cookies

`cookies.json` — a flat JSON object mapping cookie names to values:

```json
{
  "CloudFront-Key-Pair-Id": "APKA...",
  "CloudFront-Policy":      "eyJ...",
  "CloudFront-Signature":   "abc...",
  "site_auth_token":        "eyJ..."
}
```

### How to get your cookies

1. Open your browser's DevTools (F12)
2. Go to the **Application** tab → **Cookies**
3. Find the site you want to download from
4. Copy the values for the cookies listed above
5. Paste them into `cookies.json`

> **Important:** `cookies.json` is in `.gitignore` — never commit real cookie values to git.

> **Note:** CloudFront signed cookies expire. If you get 403 errors on a resumed download, refresh your cookies.json with new values from the browser.

---

## Progress & Resuming

Progress is saved to `progress.json` in the same folder as `playlist.txt`. Each entry has one of these statuses:

| Status | Meaning |
|---|---|
| `NotStarted` | Not yet attempted |
| `DownloadingSegments` | Segment download in progress (or partially complete) |
| `VideoFinished` | All segments muxed into `.mp4`; audio not yet extracted |
| `Finished` | Both `.mp4` and `.m4a` are complete |

If you stop the program mid-download (Ctrl+C), just run it again — it will resume from the last completed segment.

If an entry shows `Finished` and you run the tool again, it will ask:
```
already finished. Re-download? [y/N]
```

---

## Output Structure

```
output/
  <Folder>/
    video.mp4             ← downloaded video
    video.m4a             ← extracted audio
    video_000.m4a         ← (if audio > 99 MB, split into chunks)
    video_001.m4a
```

Audio files larger than 99 MB are automatically split into numbered chunks using ffmpeg's segment muxer. Chunk sizes are approximate because splits happen on keyframe boundaries.

---

## Project Structure

```
M3uDownloader/
  Program.cs                   ← entry point — wires all services together
  appsettings.json             ← configurable defaults (file names, ffmpeg paths, user-agent)
  playlist.txt                 ← your download list (gitignored — copy from .example)
  playlist.txt.example         ← safe template to commit
  cookies.json                 ← your auth cookies (gitignored — never commit this)
  cookies.json.example         ← safe template to commit
  Models/
    AppOptions.cs              ← parsed CLI arguments
    PlaylistEntry.cs           ← one row from playlist.txt
    DownloadStatus.cs          ← download state enum
    ProgressEntry.cs           ← persisted progress record
  Persistence/
    IProgressRepository.cs     ← interface for loading/saving progress
    JsonProgressRepository.cs  ← reads/writes progress.json
  Services/
    AppOptionsParser.cs        ← parses --flags from command line
    PlaylistParser.cs          ← reads and validates playlist.txt
    CookieLoader.cs            ← reads cookies.json → Cookie header string
    FfmpegLocator.cs           ← finds the ffmpeg binary
    HlsPlaylistResolver.cs     ← fetches HLS master → variant → segment URLs
    SegmentDownloader.cs       ← downloads .ts segment files via HTTP
    FfmpegService.cs           ← runs ffmpeg processes (mux, extract, split)
    AudioProcessor.cs          ← extracts audio, splits if > 99 MB
    DownloadOrchestrator.cs    ← main pipeline coordinator
```

---

## How the Download Works (Technical)

1. **Playlist resolution** — fetches the master `.m3u8`, picks the first quality variant, and parses all `.ts` segment URLs
2. **Segment download** — each segment is saved as `<output>.segments/NNNN.ts`. Already-downloaded segments (file size > 0) are skipped on resume
3. **Mux** — runs `ffmpeg -f concat` to stitch all segments into the final `.mp4`
4. **Cleanup** — the `.segments/` folder is deleted after a successful mux
5. **Audio extraction** — runs `ffmpeg -vn -c:a copy` to produce a `.m4a`
6. **Audio splitting** — if the `.m4a` exceeds 99 MB, splits it with `ffmpeg -f segment`

---

## License

MIT
