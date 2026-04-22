using System.Diagnostics;

namespace M3uDownloader.Services;

/// <summary>
/// Thin wrapper around the ffmpeg process. Knows nothing about HLS or audio pipelines.
/// </summary>
class FfmpegService
{
    private readonly string _ffmpegPath;

    public FfmpegService(string ffmpegPath) => _ffmpegPath = ffmpegPath;

    /// <summary>Runs ffmpeg with the given arguments and returns the exit code.</summary>
    public async Task<int> RunAsync(string args)
    {
        var psi = new ProcessStartInfo
        {
            FileName        = _ffmpegPath,
            Arguments       = $"-loglevel error {args}",
            UseShellExecute = false,
        };
        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start ffmpeg.");
        await process.WaitForExitAsync();
        return process.ExitCode;
    }

    /// <summary>
    /// Downloads an HLS stream directly via ffmpeg.
    /// Reports elapsed playback seconds decoded so far via <paramref name="onProgress"/>.
    /// </summary>
    public async Task<int> DownloadHlsAsync(
        string url, string output, string cookieHeader,
        Action<double> onProgress)
    {
        string escaped = cookieHeader.Replace("\\", "\\\\").Replace("\"", "\\\"");
        string args = string.Join(" ",
            "-protocol_whitelist file,http,https,tcp,tls,crypto",
            $"-headers \"Cookie: {escaped}\\r\\n\"",
            $"-i \"{url}\"",
            "-c copy",
            "-progress pipe:1",
            "-nostats",
            "-loglevel error",
            $"\"{output}\""
        );

        var psi = new ProcessStartInfo
        {
            FileName               = _ffmpegPath,
            Arguments              = args,
            UseShellExecute        = false,
            RedirectStandardOutput = true,
        };

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start ffmpeg.");

        while (!process.StandardOutput.EndOfStream)
        {
            string? line = await process.StandardOutput.ReadLineAsync();
            if (line is null) break;
            if (line.StartsWith("out_time_ms=") &&
                long.TryParse(line["out_time_ms=".Length..], out long us) && us > 0)
                onProgress(us / 1_000_000.0);
        }

        await process.WaitForExitAsync();
        return process.ExitCode;
    }

    /// <summary>Concatenates .ts segment files listed in a concat manifest into <paramref name="output"/>.</summary>
    public Task<int> MuxConcatAsync(string concatListPath, string output) =>
        RunAsync($"-f concat -safe 0 -i \"{concatListPath}\" -c copy \"{output}\"");

    /// <summary>Extracts audio stream from <paramref name="videoFile"/> into <paramref name="audioFile"/>.</summary>
    public Task<int> ExtractAudioAsync(string videoFile, string audioFile) =>
        RunAsync($"-i \"{videoFile}\" -vn -c:a copy \"{audioFile}\"");

    /// <summary>Splits <paramref name="audioFile"/> into chunks of at most <paramref name="maxBytes"/> bytes.</summary>
    public Task<int> SplitAudioAsync(string audioFile, string chunkPattern, long maxBytes) =>
        RunAsync($"-i \"{audioFile}\" -c copy -f segment -segment_size {maxBytes} \"{chunkPattern}\"");
}
