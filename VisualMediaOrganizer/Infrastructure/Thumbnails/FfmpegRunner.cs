using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Infrastructure.Thumbnails;

public sealed record FfmpegResult(int ExitCode, string StandardOutput, string StandardError);

/// <summary>Runs the configured ffmpeg executable (no window, output captured, killed after a timeout).</summary>
public sealed class FfmpegRunner
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private readonly FfmpegLocator _locator;
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<FfmpegRunner> _logger;

    public FfmpegRunner(FfmpegLocator locator, IFileSystem fileSystem, ILogger<FfmpegRunner> logger)
    {
        _locator = locator;
        _fileSystem = fileSystem;
        _logger = logger;
    }

    /// <summary>Runs ffmpeg; null if ffmpeg is not available.</summary>
    public async Task<FfmpegResult?> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
    {
        var executable = _locator.ResolvedPath;
        if (executable == null)
        {
            return null;
        }

        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        process.Start();
        process.StandardInput.Close();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            return new FfmpegResult(process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            throw new TimeoutException($"ffmpeg did not finish within {Timeout.TotalSeconds:0} seconds.");
        }
    }

    /// <summary>The first line of <c>ffmpeg -version</c>, or null if ffmpeg is not available.</summary>
    public async Task<string?> GetVersionOutputAsync()
    {
        var result = await RunAsync(["-hide_banner", "-version"]);
        if (result == null)
        {
            return null;
        }

        return (result.StandardOutput + "\n" + result.StandardError).TrimStart();
    }

    /// <summary>The duration of a media file, or null if unknown.</summary>
    public async Task<TimeSpan?> ProbeDurationAsync(string inputPath)
    {
        // Without an output ffmpeg exits with an error, but it prints the stream information including the duration.
        var result = await RunAsync(["-hide_banner", "-i", inputPath]);
        return result == null ? null : FfmpegOutputParser.ParseDuration(result.StandardError);
    }

    /// <summary>
    /// Writes one frame (at <paramref name="seek"/>, or the first frame) as JPEG to <paramref name="outputPath"/>,
    /// scaled to fit the spec without upscaling. ffmpeg applies the rotation metadata it understands itself.
    /// </summary>
    public async Task<bool> ExtractFrameAsync(string inputPath, string outputPath, TimeSpan? seek, ThumbnailSpec spec)
    {
        var arguments = new List<string> { "-hide_banner", "-loglevel", "error", "-y" };
        if (seek is { } position && position > TimeSpan.Zero)
        {
            arguments.Add("-ss");
            arguments.Add(position.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture));
        }

        var edge = spec.MaxEdge.ToString(CultureInfo.InvariantCulture);
        arguments.AddRange(
        [
            "-i", inputPath,
            "-frames:v", "1",
            "-vf", $"scale='min({edge},iw)':'min({edge},ih)':force_original_aspect_ratio=decrease",
            "-q:v", spec.FfmpegQuality.ToString(CultureInfo.InvariantCulture),
            "-c:v", "mjpeg",
            "-f", "image2",
            "-update", "1",
            outputPath,
        ]);

        try
        {
            var result = await RunAsync(arguments);
            if (result == null)
            {
                return false;
            }

            if (result.ExitCode != 0)
            {
                _logger.LogDebug("ffmpeg failed for {Input}: {Error}", inputPath, result.StandardError);
                return false;
            }

            return _fileSystem.FileExists(outputPath) && _fileSystem.GetFileSize(outputPath) > 0;
        }
        catch (Exception exception) when (exception is TimeoutException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _logger.LogWarning("ffmpeg could not create a thumbnail for {Input}: {Error}", inputPath, exception.Message);
            return false;
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
        }
    }
}
