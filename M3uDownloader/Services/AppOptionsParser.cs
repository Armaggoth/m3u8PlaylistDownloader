using M3uDownloader.Models;
using Microsoft.Extensions.Configuration;

namespace M3uDownloader.Services;

class AppOptionsParser(IConfiguration configuration)
{
    public AppOptions Parse(string[] args)
    {
        string playlistFile = configuration["Downloader:PlaylistFile"] ?? "playlist.txt";
        string cookiesFile = configuration["Downloader:CookiesFile"] ?? "cookies.json";
        string outputRoot = configuration["Downloader:OutputRoot"] ?? "output";

        string playlistPath = ResolvePath(playlistFile);
        string cookiesPath = ResolvePath(cookiesFile);

        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--playlist") playlistPath = args[i + 1];
            if (args[i] == "--cookies") cookiesPath = args[i + 1];
            if (args[i] == "--output") outputRoot = args[i + 1];
        }

        return new AppOptions(playlistPath, cookiesPath, outputRoot);
    }

    private static string ResolvePath(string filename)
    {
        string nextToExe = Path.Combine(AppContext.BaseDirectory, filename);
        return File.Exists(nextToExe) ? nextToExe : filename;
    }
}
