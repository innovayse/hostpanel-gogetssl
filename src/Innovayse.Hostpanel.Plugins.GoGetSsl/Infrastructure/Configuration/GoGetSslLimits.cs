namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Configuration;

/// <summary>
/// How much of an answer the plugin reads and for how long, and how many orders one listing reads. An answer that is
/// larger than the size limit, or not complete when the deadline passes, is thrown, so a slow or endless answer cannot
/// hold a worker.
/// </summary>
/// <param name="Deadline">The longest a call may take from sending the request to reading the last byte of the answer.</param>
/// <param name="MaxBodyBytes">The most bytes of an answer the plugin reads.</param>
/// <param name="OrderPageSize">How many of the newest orders one listing asks for.</param>
internal sealed record GoGetSslLimits(TimeSpan Deadline, int MaxBodyBytes, int OrderPageSize)
{
    /// <summary>The seconds a call may take.</summary>
    private const int DeadlineSeconds = 30;

    /// <summary>The size of an answer the plugin reads at most, in bytes (4 MiB).</summary>
    private const int BodyBytes = 4 * 1024 * 1024;

    /// <summary>The orders one listing asks for: enough to reach the watermark of a recent placement on a busy account.</summary>
    private const int PageSize = 100;

    /// <summary>Gets the limits a provider uses.</summary>
    public static GoGetSslLimits Default { get; } = new(TimeSpan.FromSeconds(DeadlineSeconds), BodyBytes, PageSize);
}
