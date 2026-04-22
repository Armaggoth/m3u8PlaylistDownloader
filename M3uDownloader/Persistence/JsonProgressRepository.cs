using System.Text.Json;
using System.Text.Json.Serialization;
using M3uDownloader.Models;

namespace M3uDownloader.Persistence;

class JsonProgressRepository : IProgressRepository
{
    private readonly string _path;
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    public JsonProgressRepository(string path) => _path = path;

    public async Task<List<ProgressEntry>> LoadAsync(IReadOnlyList<PlaylistEntry> playlist)
    {
        Dictionary<string, DownloadStatus> saved = [];

        if (File.Exists(_path))
        {
            try
            {
                var list = JsonSerializer.Deserialize<List<ProgressEntry>>(
                    await File.ReadAllTextAsync(_path));
                if (list is not null)
                    foreach (var e in list)
                        saved[e.Output] = e.Status;
            }
            catch { /* corrupt — start fresh */ }
        }

        return playlist.Select(p => new ProgressEntry
        {
            Url = p.Url,
            Output = p.Output,
            Status = saved.TryGetValue(p.Output, out var s) ? s : DownloadStatus.NotStarted,
        }).ToList();
    }

    public Task SaveAsync(IReadOnlyList<ProgressEntry> progress) =>
        File.WriteAllTextAsync(_path, JsonSerializer.Serialize(progress, WriteOptions));
}
