namespace M3uDownloader.Services;

class AudioProcessor
{
    private const long MaxChunkBytes = 99L * 1024 * 1024;

    private readonly FfmpegService _ffmpeg;

    public AudioProcessor(FfmpegService ffmpeg) => _ffmpeg = ffmpeg;

    /// <summary>
    /// Extracts audio from <paramref name="videoFile"/> to .m4a.
    /// If the result exceeds 99 MB, splits it into numbered chunks.
    /// Returns (success, audioFiles) where audioFiles lists the produced .m4a path(s).
    /// </summary>
    public async Task<(bool Success, IReadOnlyList<string> AudioFiles)> ProcessAsync(string videoFile)
    {
        string audioFile = Path.ChangeExtension(videoFile, ".m4a");

        int exitCode = await _ffmpeg.ExtractAudioAsync(videoFile, audioFile);
        if (exitCode != 0)
            return (false, []);

        long size = new FileInfo(audioFile).Length;

        if (size <= MaxChunkBytes)
            return (true, [audioFile]);

        // Split into ≤99 MB chunks
        string dir = Path.GetDirectoryName(audioFile) ?? ".";
        string base_ = Path.GetFileNameWithoutExtension(audioFile);
        string pattern = Path.Combine(dir, base_ + "_%03d.m4a");

        exitCode = await _ffmpeg.SplitAudioAsync(audioFile, pattern, MaxChunkBytes);
        if (exitCode != 0)
            return (false, []);

        File.Delete(audioFile);

        var chunks = Directory.GetFiles(dir, base_ + "_*.m4a").OrderBy(f => f).ToArray();
        return (true, chunks);
    }

    public static void DeleteAudioFiles(string videoFile)
    {
        string dir = Path.GetDirectoryName(videoFile) ?? ".";
        string base_ = Path.GetFileNameWithoutExtension(videoFile);

        string single = Path.Combine(dir, base_ + ".m4a");
        if (File.Exists(single)) File.Delete(single);

        if (Directory.Exists(dir))
            foreach (string chunk in Directory.GetFiles(dir, base_ + "_*.m4a"))
                File.Delete(chunk);
    }
}
