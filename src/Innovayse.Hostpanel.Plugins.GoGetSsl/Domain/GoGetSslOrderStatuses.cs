using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>
/// The order status words of <c>getOrderStatus</c> and their meaning for the host. A word is read by its exact name; a
/// word the documentation does not list is thrown, so an unknown state is never guessed as issued.
/// </summary>
public static class GoGetSslOrderStatuses
{
    /// <summary>The certificate is valid; its files are in the answer.</summary>
    public const string Active = "active";

    /// <summary>Validation is running.</summary>
    public const string Processing = "processing";

    /// <summary>A reissue is running.</summary>
    public const string Reissue = "reissue";

    /// <summary>Waiting at the authority.</summary>
    public const string Waiting = "pending";

    /// <summary>Just placed.</summary>
    public const string NewOrder = "new_order";

    /// <summary>Waiting for payment.</summary>
    public const string Unpaid = "unpaid";

    /// <summary>Data is missing.</summary>
    public const string Incomplete = "incomplete";

    /// <summary>Waiting for the client.</summary>
    public const string NeedAction = "need_action";

    /// <summary>Refused by the authority.</summary>
    public const string Rejected = "rejected";

    /// <summary>Cancelled.</summary>
    public const string Cancelled = "cancelled";

    /// <summary>Past its validity.</summary>
    public const string Expired = "expired";

    /// <summary>Revoked.</summary>
    public const string Revoked = "revoked";

    /// <summary>Maps a status word to the host's status.</summary>
    /// <param name="word">The word GoGetSSL answered.</param>
    /// <param name="hasCertificate">Whether the answer carries a certificate; <c>active</c> without one is not issued.</param>
    /// <returns>The status.</returns>
    /// <exception cref="GoGetSslApiException">The word is not one the documentation lists.</exception>
    public static CertificateStatus ToStatus(string? word, bool hasCertificate)
    {
        return word switch
        {
            // The order call itself answers "active" before any validation, so only a certificate in the answer proves issuance.
            Active => hasCertificate ? CertificateStatus.Issued : CertificateStatus.Pending,
            Processing or Reissue => CertificateStatus.Validating,
            Waiting or NewOrder or Unpaid or Incomplete or NeedAction => CertificateStatus.Pending,
            Rejected => CertificateStatus.Rejected,
            Cancelled => CertificateStatus.Cancelled,
            Expired => CertificateStatus.Expired,
            Revoked => CertificateStatus.Revoked,
            _ => throw new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, "the order has a status the plugin does not know"),
        };
    }

    /// <summary>Tells whether a status word is final, so the order can no longer change at the authority.</summary>
    /// <param name="word">The word.</param>
    /// <returns><see langword="true"/> for rejected, cancelled, expired and revoked.</returns>
    public static bool IsClosed(string? word)
    {
        return word is Rejected or Cancelled or Expired or Revoked;
    }
}
