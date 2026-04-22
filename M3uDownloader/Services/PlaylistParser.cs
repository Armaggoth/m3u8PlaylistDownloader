using M3uDownloader.Models;

namespace M3uDownloader.Services;

class PlaylistParser
{
    public async Task<List<PlaylistEntry>> ParseAsync(string playlistPath, string outputRoot)
    {
        if (!File.Exists(playlistPath))
            throw new FileNotFoundException($"Playlist file not found: {playlistPath}");

        var entries = new List<PlaylistEntry>();
        int lineNum = 0;

        foreach (string raw in await File.ReadAllLinesAsync(playlistPath))
        {
            lineNum++;
            string line = raw.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#')) continue;

            var parts = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3)
                throw new FormatException(
                    $"playlist.txt line {lineNum}: expected \"<url> <folder> <output>\", got: {line}");

            string url = parts[0];
            string folder = parts[1];
            string file = parts[2];
            string output = Path.Combine(outputRoot, folder, file);

            entries.Add(new PlaylistEntry(url, folder, output));
        }

        var duplicates = entries
            .GroupBy(e => e.Output, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicates.Count > 0)
            throw new InvalidOperationException(
                "Duplicate output filenames in playlist:\n" +
                string.Join("\n", duplicates.Select(d => $"  {d}")));

        return entries;
    }
}
