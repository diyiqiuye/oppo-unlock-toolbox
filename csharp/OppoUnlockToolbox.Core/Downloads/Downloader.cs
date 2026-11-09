using System.IO;
using System.IO.Compression;
using System.Net.Http;

namespace OppoUnlockToolbox.Core.Downloads;

public static class Downloader
{
    private static readonly HttpClient Http = new()
    {
        Timeout = System.Threading.Timeout.InfiniteTimeSpan,
    };

    static Downloader()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("OPPOUnlockToolbox/0.1.2");
    }

    public static List<string> BuildCandidates(ResourceItem item)
    {
        var candidates = new List<string>();

        void Add(string? url)
        {
            if (!string.IsNullOrWhiteSpace(url) && !candidates.Contains(url!))
                candidates.Add(url!);
        }

        Add(item.Url);
        foreach (var mirror in item.Mirrors)
        {
            if (string.IsNullOrWhiteSpace(mirror))
                continue;
            Add(mirror.Contains("{url}") ? mirror.Replace("{url}", item.Url) : mirror);
        }

        if (item.Url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var proxy in new[]
                     {
                         "https://ghfast.top/",
                         "https://gh-proxy.com/",
                         "https://github.moeyy.xyz/",
                     })
            {
                Add(proxy + item.Url);
            }
        }

        return candidates;
    }

    public static async Task<(string? Result, string Error)> DownloadWithFallbackAsync(
        ResourceItem item,
        string targetDir,
        string? fileName = null,
        IProgress<DownloadProgress>? progress = null,
        IProgress<string>? sourceNote = null,
        CancellationToken cancel = default)
    {
        var candidates = BuildCandidates(item);
        var errors = new List<string>();
        var name = fileName ?? GetUrlFileName(item.Url);

        var payload = AppPaths.FindPayload(name);
        if (payload is not null)
        {
            sourceNote?.Report("随包文件");
            var (result, error) = UsePayload(item, targetDir, payload);
            if (result is not null)
                return (result, error);
            errors.Add("随包文件（" + Path.GetFileName(payload) + "）：" + error);
        }

        for (var index = 0; index < candidates.Count; index++)
        {
            sourceNote?.Report($"源 {index + 1}/{candidates.Count}");
            var (result, error) = await DownloadAsync(new ResourceItem
            {
                Key = item.Key,
                Name = item.Name,
                Url = candidates[index],
                Unzip = false,
            }, targetDir, fileName, progress, cancel).ConfigureAwait(false);

            if (result is not null)
                return Extract(item, targetDir, result);

            if (cancel.IsCancellationRequested)
                return (null, "已取消");

            errors.Add($"源 {index + 1}（{HostOf(candidates[index])}）：{error}");
        }

        return (null, "所有源都失败了。" + string.Join("；", errors));
    }

    public static bool HasPayload(ResourceItem item)
    {
        var urlFileName = GetUrlFileName(item.Url);
        return urlFileName.Length > 0 && AppPaths.FindPayload(urlFileName) is not null;
    }

    private static (string? Result, string Error) UsePayload(ResourceItem item, string targetDir, string source)
    {
        string destPath;
        try
        {
            Directory.CreateDirectory(targetDir);
            destPath = Path.Combine(targetDir, Path.GetFileName(source));
            if (!string.Equals(Path.GetFullPath(source), Path.GetFullPath(destPath),
                    StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(source, destPath, overwrite: true);
            }
        }
        catch (Exception ex)
        {
            return (null, "使用随包文件失败：" + ex.Message);
        }

        return Extract(item, targetDir, destPath);
    }

    private static (string? Result, string Error) Extract(ResourceItem item, string targetDir, string destPath)
    {
        if (!item.Unzip || !destPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            return (destPath, "");

        var extractedDir = Path.Combine(targetDir, Path.GetFileNameWithoutExtension(destPath));
        try
        {
            if (Directory.Exists(extractedDir))
                Directory.Delete(extractedDir, recursive: true);
            Directory.CreateDirectory(extractedDir);
            ZipFile.ExtractToDirectory(destPath, extractedDir);
        }
        catch (Exception ex)
        {
            return (destPath, "解压失败（zip 已保留在 " + destPath + "）：" + ex.Message);
        }

        return (extractedDir, "");
    }

    private static string HostOf(string url)
    {
        try
        {
            return new Uri(url).Host;
        }
        catch
        {
            return url;
        }
    }

    public static async Task<(string? Result, string Error)> DownloadAsync(
        ResourceItem item,
        string targetDir,
        string? fileName = null,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken cancel = default)
    {
        if (string.IsNullOrWhiteSpace(item.Url))
            return (null, "未配置直链：请点右上角编辑 resources.json 填入 url");

        Directory.CreateDirectory(targetDir);
        var name = fileName ?? GetUrlFileName(item.Url);
        if (string.IsNullOrWhiteSpace(name))
            name = (item.Key.Length > 0 ? item.Key : "download") + ".bin";

        var destPath = Path.Combine(targetDir, name);
        var tmpPath = destPath + ".tmp";

        try
        {
            using var response = await Http.GetAsync(item.Url, HttpCompletionOption.ResponseHeadersRead,
                cancel).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return (null, $"服务器返回 {(int)response.StatusCode} {response.ReasonPhrase}");

            var total = response.Content.Headers.ContentLength.GetValueOrDefault(-1L);
            var buffer = new byte[262144];
            long received = 0;
            var lastReport = DateTime.UtcNow;
            long lastReportBytes = 0;

            using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var file = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None,
                buffer.Length, useAsync: true);
            using var stallCts = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            stallCts.CancelAfter(60000);

            while (true)
            {
                var read = await stream.ReadAsync(buffer, 0, buffer.Length, stallCts.Token)
                    .ConfigureAwait(false);
                if (read <= 0)
                    break;

                await file.WriteAsync(buffer, 0, read, cancel).ConfigureAwait(false);
                received += read;
                stallCts.CancelAfter(60000);

                var now = DateTime.UtcNow;
                if ((now - lastReport).TotalMilliseconds < 200.0)
                    continue;

                var totalSeconds = (now - lastReport).TotalSeconds;
                var speed = totalSeconds > 0.2
                    ? (long)(Math.Max(0L, received - lastReportBytes) / totalSeconds)
                    : 0;
                lastReport = now;
                lastReportBytes = received;
                progress?.Report(new DownloadProgress(total, received, speed));
            }

            progress?.Report(new DownloadProgress(total, received, 0));

            if (total > 0 && received != total)
            {
                TryDelete(tmpPath);
                return (null,
                    $"下载不完整（应为 {FileTools.FmtSize(total)}，实收 {FileTools.FmtSize(received)}）");
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            TryDelete(tmpPath);
            return (null, "已取消");
        }
        catch (OperationCanceledException)
        {
            TryDelete(tmpPath);
            return (null, "下载停滞（60 秒无数据），已中止。检查网络或换直链后重试。");
        }
        catch (Exception ex)
        {
            TryDelete(tmpPath);
            return (null, "下载失败：" + ex.Message);
        }

        if (File.Exists(destPath))
            File.Delete(destPath);
        File.Move(tmpPath, destPath);
        return Extract(item, targetDir, destPath);
    }

    public static string GetUrlFileName(string url)
    {
        try
        {
            var uri = new Uri(url);
            return Uri.UnescapeDataString(uri.Segments[uri.Segments.Length - 1].TrimEnd('/'))
                .Replace('/', '_');
        }
        catch
        {
            return "";
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch
        {
        }
    }
}
