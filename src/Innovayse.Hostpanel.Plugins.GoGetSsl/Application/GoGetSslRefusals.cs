using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Application;

/// <summary>Turns a refusal of GoGetSSL into the host's refusal reason. A missing order is answered as an outcome by each operation, not here.</summary>
internal static class GoGetSslRefusals
{
    /// <summary>Maps a refusal.</summary>
    /// <param name="failure">The refusal GoGetSSL answered.</param>
    /// <returns>The host's reason.</returns>
    public static PanelRefusalReason ToReason(GoGetSslFailure failure)
    {
        return failure switch
        {
            GoGetSslFailure.AuthenticationRequired or GoGetSslFailure.AuthenticationFailed => PanelRefusalReason.AccessDenied,
            GoGetSslFailure.ProductUnknown => PanelRefusalReason.ProductUnknown,
            GoGetSslFailure.CsrInvalid => PanelRefusalReason.CsrInvalid,
            GoGetSslFailure.NotFound or GoGetSslFailure.NotReissuable or GoGetSslFailure.Other => PanelRefusalReason.Other,
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, "Unknown GoGetSSL failure."),
        };
    }
}
