using System.Collections.Generic;

namespace OppoUnlockToolbox.Core.Downloads;

public sealed class ResourceItem
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string Group { get; set; } = "";
    public string Url { get; set; } = "";
    public bool Unzip { get; set; } = true;
    public List<string> Mirrors { get; set; } = new();
}
