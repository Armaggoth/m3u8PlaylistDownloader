using System.Text.RegularExpressions;

namespace M3uDownloader.Services;

/// <summary>
/// Resolves HLS master playlist URLs — picks the first quality variant
/// and returns total stream duration or ordered segment URLs.
/// </summary>
class HlsPlaylistResolver
{
    private readonly HttpClient _http;

    public HlsPlaylistResolver(HttpClient http) => _http = http;

    /// <summary>
    /// Returns the total duration (seconds) of the stream by summing #EXTINF values
    /// from the variant playlist. Returns 0 if it cannot be determined.
    /// </summary>
    public async Task<double> ResolveDurationAsync(string masterUrl)
    {
        try
        {
            string master = await _http.GetStringAsync(masterUrl);
            string variantUrl = masterUrl;
            if (master.Contains("#EXT-X-STREAM-INF"))
                variantUrl = PickFirstVariant(masterUrl, master) ?? masterUrl;

            string variant = await _http.GetStringAsync(variantUrl);
            return SumExtinf(variant);
        }
        catch
        {
            return 0;
        }
    }

    private static double SumExtinf(string m3u8)
    {
        double total = 0;
        foreach (Match m in Regex.Matches(m3u8, @"#EXTINF:([\d.]+)"))
            total += double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        return total;
    }

    private static string? PickFirstVariant(string baseUrl, string m3u8)
    {
        bool nextIsUrl = false;
        foreach (string line in m3u8.Split('\n'))
        {
            string t = line.Trim();
            if (nextIsUrl && t.Length > 0 && !t.StartsWith('#'))
                return t.StartsWith("http") ? t : new Uri(new Uri(baseUrl), t).ToString();
            nextIsUrl = t.StartsWith("#EXT-X-STREAM-INF");
        }
        return null;
    }
}
