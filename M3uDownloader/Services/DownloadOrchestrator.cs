using System.Diagnostics;
using M3uDownloader.Models;
using M3uDownloader.Persistence;
using M3uDownloader.Services;

namespace M3uDownloader.Services;

/// <summary>
/// Coordinates the full download pipeline for a playlist.
/// This is the only layer that writes to Console and manages status transitions.
/// </summary>
class DownloadOrchestrator
{
    private readonly IProgressRepository _repo;
    private readonly HlsPlaylistResolver _hlsResolver;
    private readonly FfmpegService _ffmpeg;
    private readonly AudioProcessor _audio;
    private readonly string _cookieHeader;

    public DownloadOrchestrator(
        IProgressRepository repo,
        HlsPlaylistResolver hlsResolver,
        FfmpegService ffmpeg,
        AudioProcessor audio,
        string cookieHeader)
    {
        _repo         = repo;
        _hlsResolver  = hlsResolver;
        _ffmpeg       = ffmpeg;
        _audio        = audio;
        _cookieHeader = cookieHeader;
    }

    public async Task RunAsync(IReadOnlyList<PlaylistEntry> playlist)
    {
        var progress = await _repo.LoadAsync(playlist);
        await _repo.SaveAsync(progress);

        int finished = progress.Count(e => e.Status == DownloadStatus.Finished);
        Console.WriteLine($"Playlist: {progress.Count} item(s) — {finished} finished, {progress.Count - finished} remaining.\n");

        foreach (var entry in progress)
        {
            if (entry.Status == DownloadStatus.Finished)
            {
                Console.Write($"  [done]    {entry.Output} already finished. Re-download? [y/N] ");
                string? answer = Console.ReadLine()?.Trim().ToLowerInvariant();
                if (answer != "y" && answer != "yes")
                {
                    Console.WriteLine($"  [skip]    {entry.Output}");
                    continue;
                }
                entry.Status = DownloadStatus.NotStarted;
                ResetOutputFiles(entry.Output);
            }

            if (entry.Status == DownloadStatus.VideoFinished)
            {
                if (File.Exists(entry.Output))
                {
                    await RunAudioStepAsync(entry, progress);
                    continue;
                }
                entry.Status = DownloadStatus.NotStarted;
            }

            // Clean up any partial state (including leftover segment folders from previous approach)
            if (entry.Status is DownloadStatus.InProgress or DownloadStatus.DownloadingSegments)
            {
                if (File.Exists(entry.Output)) File.Delete(entry.Output);
                AudioProcessor.DeleteAudioFiles(entry.Output);
                string segDir = entry.Output + ".segments";
                if (Directory.Exists(segDir)) Directory.Delete(segDir, true);
                Console.WriteLine($"  [reset]   {entry.Output} (partial download cleared)");
            }

            entry.Status = DownloadStatus.InProgress;
            await _repo.SaveAsync(progress);

            Directory.CreateDirectory(Path.GetDirectoryName(entry.Output)!);

            bool videoOk = await RunFfmpegStepAsync(entry);

            if (videoOk)
            {
                entry.Status = DownloadStatus.VideoFinished;
                await _repo.SaveAsync(progress);
                await RunAudioStepAsync(entry, progress);
            }
            else
            {
                entry.Status = DownloadStatus.NotStarted;
                if (File.Exists(entry.Output)) File.Delete(entry.Output);
                Console.Error.WriteLine($"  [failed]  {entry.Output}");
            }

            await _repo.SaveAsync(progress);
        }

        Console.WriteLine("\nAll done.");
    }

    // ---- Private steps ----

    private async Task<bool> RunFfmpegStepAsync(ProgressEntry entry)
    {
        double totalSeconds = await _hlsResolver.ResolveDurationAsync(entry.Url);

        Console.Write($"  [start]   {entry.Output}");
        Console.Out.Flush();

        var wallClock = Stopwatch.StartNew();

        int exitCode = await _ffmpeg.DownloadHlsAsync(
            entry.Url, entry.Output, _cookieHeader,
            onProgress: elapsedSec =>
            {
                if (totalSeconds > 0)
                {
                    double pct = Math.Min(100.0, elapsedSec / totalSeconds * 100.0);
                    string eta = pct > 0
                        ? FormatEta(TimeSpan.FromSeconds(wallClock.Elapsed.TotalSeconds / pct * (100.0 - pct)))
                        : "--:--";
                    Console.Write($"\r  [{pct,5:F1}%] ETA {eta}  {Path.GetFileName(entry.Output)}          ");
                }
                else
                {
                    Console.Write($"\r  [{TimeSpan.FromSeconds(elapsedSec):hh\\:mm\\:ss}]  {Path.GetFileName(entry.Output)}          ");
                }
                Console.Out.Flush();
            });

        if (exitCode == 0)
        {
            Console.WriteLine($"\r  [video]   {entry.Output}          ");
            return true;
        }

        Console.Error.WriteLine($"\r  [ffmpeg-err] exit {exitCode} for {entry.Output}");
        return false;
    }

    private async Task RunAudioStepAsync(ProgressEntry entry, List<ProgressEntry> progress)
    {
        Console.WriteLine($"  [resume]  {entry.Output} (video done, resuming audio)");
        AudioProcessor.DeleteAudioFiles(entry.Output);

        Console.Write($"  [audio]   extracting → {Path.ChangeExtension(entry.Output, ".m4a")}  ");
        Console.Out.Flush();

        var (success, audioFiles) = await _audio.ProcessAsync(entry.Output);

        if (!success)
        {
            Console.Error.WriteLine($"\r  [audio-err] failed for {entry.Output}");
            entry.Status = DownloadStatus.VideoFinished;
        }
        else
        {
            if (audioFiles.Count == 1)
            {
                long size = new FileInfo(audioFiles[0]).Length;
                Console.WriteLine($"\r  [audio]   {audioFiles[0]} ({size / 1024.0 / 1024.0:F1} MB)          ");
            }
            else
            {
                Console.WriteLine($"\r  [split]   → {audioFiles.Count} chunk(s):");
                foreach (string f in audioFiles)
                    Console.WriteLine($"              {Path.GetFileName(f)} ({new FileInfo(f).Length / 1024.0 / 1024.0:F1} MB)");
            }
            entry.Status = DownloadStatus.Finished;
        }

        await _repo.SaveAsync(progress);
    }

    private static void ResetOutputFiles(string output)
    {
        AudioProcessor.DeleteAudioFiles(output);
        if (File.Exists(output)) File.Delete(output);
        string segDir = output + ".segments";
        if (Directory.Exists(segDir)) Directory.Delete(segDir, true);
    }

    private static string FormatEta(TimeSpan eta) =>
        eta.TotalHours >= 1
            ? $"{(int)eta.TotalHours:D2}:{eta.Minutes:D2}:{eta.Seconds:D2}"
            : $"{eta.Minutes:D2}:{eta.Seconds:D2}";
}
