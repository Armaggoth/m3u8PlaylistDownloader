using System.Text.Json;

namespace M3uDownloader.Services;

class CookieLoader
{
    public async Task<string> LoadCookieHeaderAsync(string cookiesPath)
    {
        if (!File.Exists(cookiesPath))
            throw new FileNotFoundException($"Cookies file not found: {cookiesPath}");

        Dictionary<string, string> cookies;
        try
        {
            string json = await File.ReadAllTextAsync(cookiesPath);
            cookies = JsonSerializer.Deserialize<Dictionary<string, string>>(json)
                      ?? throw new InvalidOperationException("Empty or invalid cookies file.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Failed to parse cookies file: {ex.Message}", ex);
        }

        if (cookies.Count == 0)
            throw new InvalidOperationException("No cookies found in cookies file.");

        return string.Join("; ", cookies.Select(kv => $"{kv.Key}={kv.Value}"));
    }
}
