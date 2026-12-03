using System.Globalization;
using Hostpanel.Sdk.Plugins.Certificates;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure;

/// <summary>
/// The GoGetSSL reseller API for one reseller account (<see cref="IGoGetSslApi"/>). Every call after login carries the auth
/// key in the <c>auth_key</c> query argument, as the documentation requires. The key comes from the
/// <see cref="GoGetSslSessionCache"/>, or from a login when none is cached; a call refused with the documented
/// "auth key required" message forgets the key, logs in once more and is repeated once. Such a refusal means GoGetSSL did
/// nothing, so the repeat is safe even for an order.
/// </summary>
internal sealed class GoGetSslApiClient : IGoGetSslApi
{
    /// <summary>The offset of the first page of a listing.</summary>
    private const string FirstPage = "0";

    /// <summary>Sends the calls and classifies their answers.</summary>
    private readonly GoGetSslSender _sender;

    /// <summary>The credentials of the account.</summary>
    private readonly GoGetSslEndpoint _endpoint;

    /// <summary>The auth keys shared by every call of the provider.</summary>
    private readonly GoGetSslSessionCache _sessions;

    /// <summary>The page size of the order listing.</summary>
    private readonly GoGetSslLimits _limits;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the credentials.</param>
    /// <param name="sessions">The auth keys shared by every call of the provider.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    public GoGetSslApiClient(
        HttpClient http,
        GoGetSslEndpoint endpoint,
        GoGetSslSessionCache sessions,
        TimeProvider time,
        ILogger logger,
        GoGetSslLimits limits)
    {
        _sender = new GoGetSslSender(http, endpoint, logger, limits, time);
        _endpoint = endpoint;
        _sessions = sessions;
        _limits = limits;
    }

    /// <inheritdoc/>
    public async Task<GoGetSslResult<IReadOnlyList<CertificateProduct>>> ListProductsAsync(CancellationToken ct)
    {
        var balance = await SendAsync<GoGetSslBalanceWire>(key => Get(GoGetSslOperations.ReadBalance, GoGetSslPaths.Balance, key), ct);
        if (!balance.IsAccepted(out var account))
        {
            return GoGetSslResult<IReadOnlyList<CertificateProduct>>.Fail(balance.Refusal);
        }

        var listed = await SendAsync<GoGetSslProductsWire>(key => Get(GoGetSslOperations.ListProducts, GoGetSslPaths.SslProducts, key), ct);
        if (!listed.IsAccepted(out var products))
        {
            return GoGetSslResult<IReadOnlyList<CertificateProduct>>.Fail(listed.Refusal);
        }

        return GoGetSslResult<IReadOnlyList<CertificateProduct>>.Accept(
            GoGetSslWireMapper.ToProducts(products, GoGetSslWireMapper.ToCurrency(account)));
    }

    /// <inheritdoc/>
    public async Task<GoGetSslResult<string>> PlaceOrderAsync(GoGetSslOrderForm form, bool renewal, CancellationToken ct)
    {
        var operation = renewal ? GoGetSslOperations.AddRenewOrder : GoGetSslOperations.AddOrder;
        var path = renewal ? GoGetSslPaths.AddRenewOrder : GoGetSslPaths.AddOrder;
        var fields = OrderFields(form);
        var placed = await SendAsync<GoGetSslOrderPlacedWire>(key => Post(operation, path, key, fields), ct);
        return placed.IsAccepted(out var wire)
            ? GoGetSslResult<string>.Accept(GoGetSslWireMapper.ToOrderId(wire, operation))
            : GoGetSslResult<string>.Fail(placed.Refusal);
    }

    /// <inheritdoc/>
    public async Task<GoGetSslResult<GoGetSslOrder>> GetOrderAsync(string orderId, CancellationToken ct)
    {
        RequireOrderId(orderId);
        var read = await SendAsync<GoGetSslOrderStatusWire>(
            key => Get(GoGetSslOperations.GetOrder, GoGetSslPaths.Status(orderId), key),
            ct);
        return read.IsAccepted(out var wire)
            ? GoGetSslResult<GoGetSslOrder>.Accept(GoGetSslWireMapper.ToOrder(wire, GoGetSslOperations.GetOrder))
            : GoGetSslResult<GoGetSslOrder>.Fail(read.Refusal);
    }

    /// <inheritdoc/>
    public async Task<GoGetSslResult<GoGetSslOrderPage>> ListRecentOrdersAsync(CancellationToken ct)
    {
        var size = _limits.OrderPageSize.ToString(CultureInfo.InvariantCulture);
        var listed = await SendAsync<GoGetSslOrderListWire>(
            key => new GoGetSslCall(
                HttpMethod.Get,
                GoGetSslOperations.ListOrders,
                GoGetSslPaths.AllOrders,
                [Pair(GoGetSslFields.AuthKey, key), Pair(GoGetSslFields.Limit, size), Pair(GoGetSslFields.Offset, FirstPage)],
                null),
            ct);
        return listed.IsAccepted(out var wire)
            ? GoGetSslResult<GoGetSslOrderPage>.Accept(GoGetSslWireMapper.ToOrderPage(wire, _limits.OrderPageSize))
            : GoGetSslResult<GoGetSslOrderPage>.Fail(listed.Refusal);
    }

    /// <inheritdoc/>
    public async Task<GoGetSslResult<string>> ReissueAsync(GoGetSslReissueForm form, CancellationToken ct)
    {
        RequireOrderId(form.OrderId);
        var fields = new List<KeyValuePair<string, string>>
        {
            Pair(GoGetSslFields.Csr, form.CsrPem),
            Pair(GoGetSslFields.DcvMethod, form.DcvMethod),
        };
        AddValidation(fields, form.ApproverEmail, form.AdditionalNames, form.AdditionalApproverEmails);
        var reissued = await SendAsync<GoGetSslOrderPlacedWire>(
            key => Post(GoGetSslOperations.Reissue, GoGetSslPaths.Reissue(form.OrderId), key, fields),
            ct);
        return reissued.IsAccepted(out var wire)
            ? GoGetSslResult<string>.Accept(GoGetSslWireMapper.ToOrderId(wire, GoGetSslOperations.Reissue))
            : GoGetSslResult<string>.Fail(reissued.Refusal);
    }

    /// <inheritdoc/>
    public async Task<GoGetSslFailure?> RequestCancelAsync(string orderId, string reason, CancellationToken ct)
    {
        RequireOrderId(orderId);
        IReadOnlyList<KeyValuePair<string, string>> fields = [Pair(GoGetSslFields.OrderId, orderId), Pair(GoGetSslFields.Reason, reason)];
        var cancelled = await SendAsync<GoGetSslActionWire>(key => Post(GoGetSslOperations.Cancel, GoGetSslPaths.Cancel, key, fields), ct);
        if (!cancelled.IsAccepted(out var wire))
        {
            return cancelled.Refusal;
        }

        // Only an explicit "success": true is an accepted request; anything else leaves the outcome unknown.
        return GoGetSslWireValues.Flag(wire.Success)
            ? null
            : throw new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, GoGetSslOperations.Cancel, "the answer does not confirm the request");
    }

    /// <inheritdoc/>
    public async Task<GoGetSslFailure?> TestAsync(CancellationToken ct)
    {
        var balance = await SendAsync<GoGetSslBalanceWire>(key => Get(GoGetSslOperations.ReadBalance, GoGetSslPaths.Balance, key), ct);
        return balance.Failure;
    }

    /// <summary>Builds a query or form pair.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    /// <returns>The pair.</returns>
    private static KeyValuePair<string, string> Pair(string name, string value)
    {
        return new KeyValuePair<string, string>(name, value);
    }

    /// <summary>Describes a read that needs only the auth key.</summary>
    /// <param name="operation">The label.</param>
    /// <param name="path">The path below <c>/api/</c>.</param>
    /// <param name="key">The auth key.</param>
    /// <returns>The call.</returns>
    private static GoGetSslCall Get(string operation, string path, string key)
    {
        return new GoGetSslCall(HttpMethod.Get, operation, path, [Pair(GoGetSslFields.AuthKey, key)], null);
    }

    /// <summary>Describes a POST with a form and the auth key in the query.</summary>
    /// <param name="operation">The label.</param>
    /// <param name="path">The path below <c>/api/</c>.</param>
    /// <param name="key">The auth key.</param>
    /// <param name="fields">The form fields.</param>
    /// <returns>The call.</returns>
    private static GoGetSslCall Post(string operation, string path, string key, IReadOnlyList<KeyValuePair<string, string>> fields)
    {
        return new GoGetSslCall(HttpMethod.Post, operation, path, [Pair(GoGetSslFields.AuthKey, key)], fields);
    }

    /// <summary>Makes sure an order id is valid before it becomes part of an address.</summary>
    /// <param name="orderId">The order id.</param>
    /// <exception cref="ArgumentException">The order id is not valid.</exception>
    private static void RequireOrderId(string orderId)
    {
        if (!GoGetSslOrderIds.IsValid(orderId))
        {
            throw new ArgumentException("The order id is not valid.", nameof(orderId));
        }
    }

    /// <summary>Builds the form of a new order or a renewal.</summary>
    /// <param name="form">The order.</param>
    /// <returns>The fields.</returns>
    private static List<KeyValuePair<string, string>> OrderFields(GoGetSslOrderForm form)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            Pair(GoGetSslFields.ProductId, form.ProductId),
            Pair(GoGetSslFields.Period, form.PeriodMonths.ToString(CultureInfo.InvariantCulture)),
            Pair(GoGetSslFields.Csr, form.CsrPem),
            Pair(GoGetSslFields.ServerCount, GoGetSslFields.OneServer),
            Pair(GoGetSslFields.DcvMethod, form.DcvMethod),
        };
        AddValidation(fields, form.ApproverEmail, form.AdditionalNames, form.AdditionalApproverEmails);
        AddContact(fields, GoGetSslFields.AdminPrefix, form.Contact, form.Organization);
        AddContact(fields, GoGetSslFields.TechPrefix, form.Contact, form.Organization);
        if (form.Organization is { } organization)
        {
            fields.Add(Pair(GoGetSslFields.OrgName, organization.OrganizationName));
            fields.Add(Pair(GoGetSslFields.OrgAddressLine, organization.AddressLine));
            fields.Add(Pair(GoGetSslFields.OrgCity, organization.City));
            fields.Add(Pair(GoGetSslFields.OrgCountry, organization.CountryCode));
            fields.Add(Pair(GoGetSslFields.OrgPhone, organization.Phone));
            if (organization.PostalCode is { } postalCode)
            {
                fields.Add(Pair(GoGetSslFields.OrgPostalCode, postalCode));
            }

            if (!string.IsNullOrWhiteSpace(organization.OrganizationDivision))
            {
                fields.Add(Pair(GoGetSslFields.OrgDivision, organization.OrganizationDivision.Trim()));
            }

            if (organization.Region is { } region)
            {
                fields.Add(Pair(GoGetSslFields.OrgRegion, region));
            }
        }

        return fields;
    }

    /// <summary>Adds the approver addresses and the additional names.</summary>
    /// <param name="fields">The fields to add to.</param>
    /// <param name="approverEmail">The approver address of the common name, or <see langword="null"/>.</param>
    /// <param name="additionalNames">The additional names.</param>
    /// <param name="additionalApprovers">The approver address of each additional name, in their order; empty for none.</param>
    /// <exception cref="ArgumentException">The approver addresses are not one per additional name.</exception>
    private static void AddValidation(
        List<KeyValuePair<string, string>> fields,
        string? approverEmail,
        IReadOnlyList<string> additionalNames,
        IReadOnlyList<string> additionalApprovers)
    {
        // The documentation requires as many approver addresses as additional names.
        if (additionalApprovers.Count > 0 && additionalApprovers.Count != additionalNames.Count)
        {
            throw new ArgumentException("The approver addresses must be one per additional name.", nameof(additionalApprovers));
        }

        if (approverEmail is { } approver)
        {
            fields.Add(Pair(GoGetSslFields.ApproverEmail, approver));
        }

        if (additionalNames.Count > 0)
        {
            fields.Add(Pair(GoGetSslFields.DnsNames, string.Join(GoGetSslFields.NameSeparator, additionalNames)));
        }

        if (additionalApprovers.Count > 0)
        {
            fields.Add(Pair(GoGetSslFields.ApproverEmails, string.Join(GoGetSslFields.NameSeparator, additionalApprovers)));
        }
    }

    /// <summary>
    /// Adds the fields of one contact (administrative or technical). Both are the reseller's contact from the settings;
    /// an organization order also names the organization and its address on the contact, which the documentation
    /// requires for organization and extended validation, and the organization's contact person's name when
    /// <see cref="GoGetSslContactNames.TryFrom"/> can read it in parts.
    /// </summary>
    /// <param name="fields">The fields to add to.</param>
    /// <param name="prefix">The prefix, <c>admin_</c> or <c>tech_</c>.</param>
    /// <param name="contact">The reseller contact.</param>
    /// <param name="organization">The organization, or <see langword="null"/>.</param>
    private static void AddContact(
        List<KeyValuePair<string, string>> fields,
        string prefix,
        GoGetSslContact contact,
        CertificateOrganizationContact? organization)
    {
        var names = organization is null ? null : GoGetSslContactNames.TryFrom(organization);
        fields.Add(Pair(prefix + GoGetSslFields.FirstName, names?.FirstName ?? contact.FirstName));
        fields.Add(Pair(prefix + GoGetSslFields.LastName, names?.LastName ?? contact.LastName));
        fields.Add(Pair(prefix + GoGetSslFields.Phone, contact.Phone));
        fields.Add(Pair(prefix + GoGetSslFields.Title, contact.Title));
        fields.Add(Pair(prefix + GoGetSslFields.Email, contact.Email));
        fields.Add(Pair(prefix + GoGetSslFields.City, contact.City));
        fields.Add(Pair(prefix + GoGetSslFields.Country, contact.CountryCode));
        if (organization is not null)
        {
            fields.Add(Pair(prefix + GoGetSslFields.Organization, organization.OrganizationName));
            fields.Add(Pair(prefix + GoGetSslFields.AddressLine, organization.AddressLine));
        }
    }

    /// <summary>
    /// Sends a call that needs the auth key: with the cached key, or after a login; and once more after a fresh login
    /// when GoGetSSL answers that the key is required.
    /// </summary>
    /// <typeparam name="TWire">The shape of a successful answer.</typeparam>
    /// <param name="build">Builds the call for an auth key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer, or a clear refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown.</exception>
    private async Task<GoGetSslResult<TWire>> SendAsync<TWire>(Func<string, GoGetSslCall> build, CancellationToken ct)
        where TWire : class
    {
        var key = _sessions.Find(_endpoint.CredentialId);
        if (key is null)
        {
            var login = await LoginAsync(ct);
            if (!login.IsAccepted(out key))
            {
                return GoGetSslResult<TWire>.Fail(login.Refusal);
            }
        }

        var result = await _sender.SendAsync<TWire>(build(key), ct);
        if (result.Failure != GoGetSslFailure.AuthenticationRequired)
        {
            return result;
        }

        _sessions.Forget(_endpoint.CredentialId, key);
        var again = await LoginAsync(ct);
        if (!again.IsAccepted(out var fresh))
        {
            return GoGetSslResult<TWire>.Fail(again.Refusal);
        }

        return await _sender.SendAsync<TWire>(build(fresh), ct);
    }

    /// <summary>Logs in and caches the auth key.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The auth key, or a refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown, or the answer holds no usable key.</exception>
    private async Task<GoGetSslResult<string>> LoginAsync(CancellationToken ct)
    {
        var call = new GoGetSslCall(HttpMethod.Post, GoGetSslOperations.Login, GoGetSslPaths.Auth, [], _endpoint.LoginForm());
        var answer = await _sender.SendAsync<GoGetSslAuthWire>(call, ct);
        if (!answer.IsAccepted(out var wire))
        {
            // A login is never "auth key required"; anything GoGetSSL refuses here means the credentials are not accepted.
            return GoGetSslResult<string>.Fail(GoGetSslFailure.AuthenticationFailed);
        }

        if (string.IsNullOrWhiteSpace(wire.Key) || wire.Key.Any(char.IsControl))
        {
            throw new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, GoGetSslOperations.Login, "the answer holds no auth key");
        }

        _sessions.Keep(_endpoint.CredentialId, wire.Key);
        return GoGetSslResult<string>.Accept(wire.Key);
    }
}
