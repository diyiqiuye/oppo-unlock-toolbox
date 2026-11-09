using System.IO;

namespace OppoUnlockToolbox.Core.Downloads;

public static class ResourceFill
{
    public sealed record Analysis(string? BundleDir, string? Abl, string? Ocdt);

    public static Analysis Analyze(string resourceKey, string resultPath, bool unzip)
    {
        var isFile = File.Exists(resultPath);
        var files = new List<string>();
        string? producedDir = null;

        if (isFile)
        {
            files.Add(resultPath);
            if (unzip && resultPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                var extracted = Path.ChangeExtension(resultPath, null);
                if (extracted is not null && Directory.Exists(extracted))
                    producedDir = extracted;
            }
        }
        else if (Directory.Exists(resultPath))
        {
            producedDir = resultPath;
        }

        if (producedDir is not null)
        {
            try
            {
                files.AddRange(Directory.GetFiles(producedDir, "*", SearchOption.AllDirectories));
            }
            catch
            {
            }
        }

        var bundleDir = producedDir is not null ? FindBundleDir(producedDir) : null;

        var abl = files.FirstOrDefault(file =>
        {
            var name = Path.GetFileName(file).ToLowerInvariant();
            return name.StartsWith("abl", StringComparison.Ordinal) &&
                   name.EndsWith(".img", StringComparison.Ordinal);
        });

        var ocdt = files.FirstOrDefault(file =>
        {
            var name = Path.GetFileName(file).ToLowerInvariant();
            return name.IndexOf("ocdt", StringComparison.Ordinal) >= 0 &&
                   name.EndsWith(".img", StringComparison.Ordinal);
        });

        return new Analysis(bundleDir, abl, ocdt);
    }

    private static string? FindBundleDir(string producedDir)
    {
        if (LooksLikeBundle(producedDir))
            return producedDir;

        try
        {
            foreach (var dir in Directory.GetDirectories(producedDir))
            {
                if (LooksLikeBundle(dir))
                    return dir;
            }
        }
        catch
        {
        }

        return null;
    }

    private static bool LooksLikeBundle(string dir)
    {
        try
        {
            return Directory.GetFiles(dir).Any(file =>
            {
                var name = Path.GetFileName(file).ToLowerInvariant();
                return name.StartsWith("exploit_guard", StringComparison.Ordinal) ||
                       name.StartsWith("ksud", StringComparison.Ordinal) ||
                       name.StartsWith("su0", StringComparison.Ordinal);
            });
        }
        catch
        {
            return false;
        }
    }
}
