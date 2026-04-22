namespace M3uDownloader.Services;

class SegmentDownloader
{
    private readonly HttpClient _http;

    public SegmentDownloader(HttpClient http) => _http = http;

    /// <summary>
    /// Downloads all segments into <paramref name="segDir"/>.
    /// Skips segments that already exist with length > 0.
    /// Reports progress via <paramref name="onProgress"/>.
    /// Returns false if any segment fails.
    /// </summary>
    public async Task<bool> DownloadAllAsync(
        IReadOnlyList<string> segmentUrls,
        string segDir,
        Action<int, int, bool> onProgress)   // (index+1, total, wasCached)
    {
        Directory.CreateDirectory(segDir);
        int total = segmentUrls.Count;

        for (int i = 0; i < total; i++)
        {
            string segPath = Path.Combine(segDir, $"{i:D4}.ts");

            if (File.Exists(segPath) && new FileInfo(segPath).Length > 0)
            {
                onProgress(i + 1, total, true);
                continue;
            }

            try
            {
                using var resp = await _http.GetAsync(
                    segmentUrls[i], HttpCompletionOption.ResponseHeadersRead);
                resp.EnsureSuccessStatusCode();
                await using var fs = File.Create(segPath);
                await resp.Content.CopyToAsync(fs);
            }
            catch (HttpRequestException)
            {
                // Rethrow HTTP errors unwrapped so the caller can inspect StatusCode
                // (e.g. 403/405 = bot detection / session expired)
                if (File.Exists(segPath)) File.Delete(segPath);
                throw;
            }
            catch (Exception ex)
            {
                if (File.Exists(segPath)) File.Delete(segPath);
                throw new IOException($"Failed to download segment {i}: {ex.Message}", ex);
            }

            onProgress(i + 1, total, false);
        }

        return true;
    }
}
