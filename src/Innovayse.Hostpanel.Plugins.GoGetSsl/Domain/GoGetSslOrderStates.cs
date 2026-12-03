using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>Turns an order GoGetSSL answered into the host's <see cref="CertificateOrderState"/>.</summary>
public static class GoGetSslOrderStates
{
    /// <summary>Builds the state of an order.</summary>
    /// <param name="order">The order.</param>
    /// <returns>The state; its reference is the GoGetSSL order id.</returns>
    /// <exception cref="GoGetSslApiException">The status word is not one the documentation lists.</exception>
    public static CertificateOrderState ToState(GoGetSslOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        var status = GoGetSslOrderStatuses.ToStatus(order.StatusWord, order.HasCertificate);
        var notAfter = status == CertificateStatus.Issued && order.CertificatePem is { } pem
            ? GoGetSslCertificates.TryReadNotAfter(pem)
            : null;
        return new CertificateOrderState(order.OrderId, status, order.ValidationSteps) { NotAfter = notAfter };
    }
}
