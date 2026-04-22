using Microsoft.Extensions.Configuration;
using M3uDownloader.Persistence;
using M3uDownloader.Services;

// --- Build configuration ---
var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
    .Build();

// --- Parse options ---
var options = new AppOptionsParser(configuration).Parse(args);

// --- Load playlist ---
List<M3uDownloader.Models.PlaylistEntry> playlist;
try
{
    playlist = await new PlaylistParser().ParseAsync(options.PlaylistPath, options.OutputRoot);
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

// --- Load cookies ---
string cookieHeader;
try
{
    cookieHeader = await new CookieLoader().LoadCookieHeaderAsync(options.CookiesPath);
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

// --- Locate ffmpeg ---
string ffmpegPath;
try
{
    ffmpegPath = new FfmpegLocator(configuration).Find();
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

// --- Build HTTP client ---
string userAgent = configuration["Downloader:UserAgent"]
    ?? "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";
using var http = new HttpClient(new HttpClientHandler { UseCookies = false });
http.DefaultRequestHeaders.Add("Cookie", cookieHeader);
http.DefaultRequestHeaders.Add("User-Agent", userAgent);

// --- Wire services ---
string progressFilePath = Path.Combine(
    Path.GetDirectoryName(Path.GetFullPath(options.PlaylistPath))!, "progress.json");

var repo = new JsonProgressRepository(progressFilePath);
var hlsResolver = new HlsPlaylistResolver(http);
var ffmpeg = new FfmpegService(ffmpegPath);
var audio = new AudioProcessor(ffmpeg);
var orchestrator = new DownloadOrchestrator(repo, hlsResolver, ffmpeg, audio, cookieHeader);

// --- Run ---
await orchestrator.RunAsync(playlist);
return 0;
