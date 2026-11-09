using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace OppoUnlockToolbox.Core.Downloads;

public static class ResourceCatalog
{
    private static string ConfigPath() => Path.Combine(AppPaths.AppDir(), "resources.json");

    public static string EnsureTemplate()
    {
        var path = ConfigPath();
        if (!File.Exists(path))
        {
            var template = new
            {
                _说明 = "把 url 换成你的直链（浏览器打开就直接下载的那种）；unzip=true 表示下载后自动解压；" +
                        "可以增删条目。下载完成后工具箱会自动识别 abl*.img / ocdt*.img / bundle 目录并填入对应阶段。" +
                        "改完保存，重新打开「资源下载」窗口即可生效。",
                resources = DefaultResources().Select(ToJsonItem).ToArray(),
            };
            File.WriteAllText(path, JsonSerializer.Serialize(template, Options()));
        }

        return path;
    }

    public static List<ResourceItem> Load()
    {
        var path = EnsureTemplate();
        var list = new List<ResourceItem>();
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty("resources", out var resources) &&
                resources.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in resources.EnumerateArray())
                {
                    var hasUnzip = entry.TryGetProperty("unzip", out var unzipEl) ||
                                   entry.TryGetProperty("Unzip", out unzipEl);
                    var hasMirrors = entry.TryGetProperty("mirrors", out var mirrorsEl) ||
                                     entry.TryGetProperty("Mirrors", out mirrorsEl);

                    list.Add(new ResourceItem
                    {
                        Key = Prop(entry, "key"),
                        Name = Prop(entry, "name"),
                        Group = Prop(entry, "group"),
                        Url = Prop(entry, "url"),
                        Unzip = !hasUnzip || unzipEl.GetBoolean(),
                        Mirrors = hasMirrors && mirrorsEl.ValueKind == JsonValueKind.Array
                            ? mirrorsEl.EnumerateArray().Select(x => x.GetString() ?? "").ToList()
                            : new List<string>(),
                    });
                }
            }
        }
        catch
        {
        }

        return MergeWithTemplate(list, path);
    }

    private static string Prop(JsonElement entry, string name)
    {
        foreach (var prop in entry.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase) &&
                prop.Value.ValueKind == JsonValueKind.String)
            {
                return prop.Value.GetString() ?? "";
            }
        }

        return "";
    }

    private static List<ResourceItem> MergeWithTemplate(List<ResourceItem> loaded, string path)
    {
        var changed = false;
        foreach (var def in DefaultResources())
        {
            if (loaded.Any(item => item.Key == def.Key))
                continue;
            loaded.Add(def);
            changed = true;
        }

        if (changed)
        {
            try
            {
                var template = new
                {
                    _说明 = "把 url 换成你的直链（浏览器打开就直接下载的那种）；unzip=true 表示下载后自动解压；" +
                            "可以增删条目；group 是界面上的分组标题。",
                    resources = loaded.Select(ToJsonItem).ToArray(),
                };
                File.WriteAllText(path, JsonSerializer.Serialize(template, Options(camelCase: true)));
            }
            catch
            {
            }
        }

        return loaded;
    }

    private static object ToJsonItem(ResourceItem item) => new
    {
        key = item.Key,
        group = item.Group,
        name = item.Name,
        url = item.Url,
        unzip = item.Unzip,
        mirrors = item.Mirrors,
    };

    private static JsonSerializerOptions Options(bool camelCase = false) => new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = camelCase ? JsonNamingPolicy.CamelCase : null,
    };

    private static List<ResourceItem> DefaultResources() => new()
    {
        new ResourceItem
        {
            Key = "bundle",
            Name = "临时 root bundle（内核 5.10.198/168）",
            Group = "Find X5 Pro（SM8450 · 内核 5.10）",
            Url = "https://github.com/diyiqiuye/fx5p-resources/releases/download/v1/cve-2025-21479-fx5p-bundle.zip",
            Unzip = true,
            Mirrors = new List<string>
            {
                "https://gitee.com/diyiqiuye/fx5p-resources/releases/download/v1/cve-2025-21479-fx5p-bundle.zip",
                "https://ghfast.top/{url}",
                "https://gh-proxy.com/{url}",
                "https://github.moeyy.xyz/{url}",
            },
        },
        new ResourceItem
        {
            Key = "images",
            Name = "解锁镜像（abl.img / ocdt.img）",
            Group = "Find X5 Pro（SM8450 · 内核 5.10）",
            Url = "https://github.com/diyiqiuye/fx5p-resources/releases/download/v1/8gen1_unlock_images.zip",
            Unzip = true,
            Mirrors = new List<string>
            {
                "https://gitee.com/diyiqiuye/fx5p-resources/releases/download/v1/8gen1_unlock_images.zip",
                "https://ghfast.top/{url}",
                "https://gh-proxy.com/{url}",
                "https://github.moeyy.xyz/{url}",
            },
        },
        new ResourceItem
        {
            Key = "bundle-fx6p",
            Name = "临时 root bundle v0.1（内核 5.15.123 · 多版本）",
            Group = "Find X6 Pro（SM8550 · 内核 5.15）",
            Url = "https://github.com/diyiqiuye/fx5p-resources/releases/download/v1/fx6p-temp-root-bundle.zip",
            Unzip = true,
            Mirrors = new List<string>
            {
                "https://gitee.com/diyiqiuye/fx5p-resources/releases/download/v1/fx6p-temp-root-bundle.zip",
                "https://ghfast.top/{url}",
                "https://gh-proxy.com/{url}",
                "https://github.moeyy.xyz/{url}",
            },
        },
        new ResourceItem
        {
            Key = "images-fx6p",
            Name = "解锁镜像（abl.img / ocdt.img）",
            Group = "Find X6 Pro（SM8550 · 内核 5.15）",
            Url = "https://github.com/diyiqiuye/fx5p-resources/releases/download/v1/fx6p_unlock_images.zip",
            Unzip = true,
            Mirrors = new List<string>
            {
                "https://gitee.com/diyiqiuye/fx5p-resources/releases/download/v1/fx6p_unlock_images.zip",
                "https://ghfast.top/{url}",
                "https://gh-proxy.com/{url}",
                "https://github.moeyy.xyz/{url}",
            },
        },
        new ResourceItem
        {
            Key = "ksu-apk",
            Name = "KernelSU 管理器 v3.3.0（下载后自动装进手机）",
            Group = "通用（KernelSU 管理器）",
            Url = "https://github.com/tiann/KernelSU/releases/download/v3.3.0/KernelSU_v3.3.0_32601-release.apk",
            Unzip = false,
            Mirrors = new List<string>
            {
                "https://ghfast.top/{url}",
                "https://gh-proxy.com/{url}",
                "https://github.moeyy.xyz/{url}",
            },
        },
        new ResourceItem
        {
            Key = "dfroot-apk",
            Name = "DFRoot v4.1（支持最新版系统，下载后自动装进手机）",
            Group = "通用（DFRoot 临时 root）",
            Url = "https://github.com/diabl0w/DFRoot/releases/download/v4.1/DFRoot_4.1.apk",
            Unzip = false,
            Mirrors = new List<string>
            {
                "https://ghfast.top/{url}",
                "https://gh-proxy.com/{url}",
                "https://github.moeyy.xyz/{url}",
            },
        },
    };
}
