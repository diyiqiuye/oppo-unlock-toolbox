namespace OppoUnlockToolbox.Core.Downloads;

public sealed record DownloadProgress(long TotalBytes, long ReceivedBytes, long SpeedBytesPerSecond)
{
    public int Percent => TotalBytes <= 0
        ? 0
        : (int)Math.Min(100L, ReceivedBytes * 100 / TotalBytes);
}
