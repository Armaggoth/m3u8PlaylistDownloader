using M3uDownloader.Models;

namespace M3uDownloader.Persistence;

interface IProgressRepository
{
    Task<List<ProgressEntry>> LoadAsync(IReadOnlyList<PlaylistEntry> playlist);
    Task SaveAsync(IReadOnlyList<ProgressEntry> progress);
}
