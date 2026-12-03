namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;

/// <summary>Why the outcome of a call to GoGetSSL is unknown. The values start at 1 and are never renumbered.</summary>
public enum GoGetSslApiFailureKind
{
    /// <summary>GoGetSSL answered HTTP 429.</summary>
    RateLimited = 1,

    /// <summary>GoGetSSL answered a server error (HTTP 5xx).</summary>
    ServerError = 2,

    /// <summary>GoGetSSL could not be reached.</summary>
    Unreachable = 3,

    /// <summary>GoGetSSL did not answer within the deadline.</summary>
    TimedOut = 4,

    /// <summary>The answer was not what the documentation describes: not JSON, too large, a redirect, another address, an unknown word.</summary>
    Unexpected = 5,

    /// <summary>
    /// An earlier attempt to place an order under the same service reference may have reached GoGetSSL, and the plugin
    /// cannot prove that it did not, so it refuses to buy again until an operator has looked.
    /// </summary>
    Unsettled = 6,
}
