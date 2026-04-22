using System.Text.Json.Serialization;

namespace M3uDownloader.Models;

class ProgressEntry
{
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("output")] public string Output { get; set; } = "";

    [JsonPropertyName("status")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public DownloadStatus Status { get; set; } = DownloadStatus.NotStarted;
}
