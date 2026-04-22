using Microsoft.Extensions.Configuration;

namespace M3uDownloader.Services;

class FfmpegLocator(IConfiguration configuration)
{
    private static readonly string[] DefaultKnownPaths =
    [
        "/opt/homebrew/bin/ffmpeg",
        "/usr/local/bin/ffmpeg",
        "/usr/bin/ffmpeg",
    ];

    public string Find()
    {
        var configPaths = configuration.GetSection("Downloader:FfmpegSearchPaths")
            .GetChildren()
            .Select(x => x.Value!)
            .Where(v => v is not null)
            .ToArray();

        var knownPaths = configPaths.Length > 0 ? configPaths : DefaultKnownPaths;

        foreach (string path in knownPaths)
            if (File.Exists(path)) return path;

        string exe = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            string full = Path.Combine(dir, exe);
            if (File.Exists(full)) return full;
        }

        throw new FileNotFoundException(
            "ffmpeg not found. Install ffmpeg and ensure it is on your PATH.");
    }
}
