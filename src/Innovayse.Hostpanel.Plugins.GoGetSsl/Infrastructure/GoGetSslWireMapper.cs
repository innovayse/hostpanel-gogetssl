using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure;

/// <summary>Turns the API's Wire records into Domain and SDK types. Nothing a Wire record holds leaves Infrastructure any other way.</summary>
internal static partial class GoGetSslWireMapper
{
    /// <summary>The validation state that means validated, for the primary domain and for each additional name.</summary>
    private const int Validated = 2;

    /// <summary>The member of an HTTP validation that holds the address of the file.</summary>
    private const string LinkMember = "link";

    /// <summary>The member of an HTTP validation that holds the content of the file.</summary>
    private const string ContentMember = "content";

    /// <summary>The member of a DNS validation that holds the record text.</summary>
    private const string RecordMember = "record";

    /// <summary>
    /// Maps the product listing. A product is left out when its id, name or validation type is not one the documentation
    /// describes, or when it has no period with a price, so one odd product never hides the rest of the catalogue.
    /// </summary>
    /// <param name="wire">The listing.</param>
    /// <param name="currency">The account currency, or <see langword="null"/> when it is not three upper case letters.</param>
    /// <returns>The products, each id once.</returns>
    public static IReadOnlyList<CertificateProduct> ToProducts(GoGetSslProductsWire wire, string? currency)
    {
        var products = new List<CertificateProduct>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in wire.Products ?? [])
        {
            if (ToProduct(item, currency) is { } product && seen.Add(product.Id))
            {
                products.Add(product);
            }
        }

        return products;
    }

    /// <summary>Reads the account currency.</summary>
    /// <param name="wire">The balance answer.</param>
    /// <returns>The currency, or <see langword="null"/> when it is not three upper case letters.</returns>
    public static string? ToCurrency(GoGetSslBalanceWire wire)
    {
        return wire.Currency is { } currency && CurrencyPattern().IsMatch(currency) ? currency : null;
    }

    /// <summary>Reads the order id of a placed or reissued order.</summary>
    /// <param name="wire">The answer.</param>
    /// <param name="operation">The label of the call, for the exception.</param>
    /// <returns>The order id.</returns>
    /// <exception cref="GoGetSslApiException">The answer holds no valid order id.</exception>
    public static string ToOrderId(GoGetSslOrderPlacedWire wire, string operation)
    {
        var id = GoGetSslWireValues.Text(wire.OrderId);
        return GoGetSslOrderIds.IsValid(id) && id is not null
            ? id
            : throw new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, operation, "the answer holds no order id");
    }

    /// <summary>Maps an order status answer.</summary>
    /// <param name="wire">The answer.</param>
    /// <param name="operation">The label of the call, for the exception.</param>
    /// <returns>The order.</returns>
    /// <exception cref="GoGetSslApiException">The answer holds no valid order id.</exception>
    public static GoGetSslOrder ToOrder(GoGetSslOrderStatusWire wire, string operation)
    {
        var id = GoGetSslWireValues.Text(wire.OrderId);
        if (!GoGetSslOrderIds.IsValid(id) || id is null)
        {
            throw new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, operation, "the answer holds no order id");
        }

        var commonName = string.IsNullOrWhiteSpace(wire.Domain) ? null : wire.Domain.Trim().ToLowerInvariant();
        var steps = new List<CertificateValidationStep>();
        if (commonName is not null)
        {
            steps.Add(Step(commonName, wire.DcvMethod, GoGetSslWireValues.Count(wire.DcvStatus) == Validated, wire.ApproverMethod));
        }

        foreach (var san in wire.San ?? [])
        {
            if (!string.IsNullOrWhiteSpace(san.SanName))
            {
                steps.Add(Step(san.SanName.Trim().ToLowerInvariant(), san.ValidationMethod, GoGetSslWireValues.Count(san.Status) == Validated, san.Validation));
            }
        }

        return new GoGetSslOrder(
            id,
            wire.Status,
            commonName,
            GoGetSslCsr.Fingerprint(wire.CsrCode),
            string.IsNullOrWhiteSpace(wire.CrtCode) ? null : wire.CrtCode,
            string.IsNullOrWhiteSpace(wire.CaCode) ? null : wire.CaCode,
            steps);
    }

    /// <summary>Maps the order listing.</summary>
    /// <param name="wire">The listing.</param>
    /// <param name="pageSize">The page size the listing was asked for.</param>
    /// <returns>The page; it holds every order of the account when it is shorter than the page size.</returns>
    public static GoGetSslOrderPage ToOrderPage(GoGetSslOrderListWire wire, int pageSize)
    {
        var orders = (wire.Orders ?? [])
            .Select(item => new GoGetSslOrderSummary(GoGetSslWireValues.Text(item.OrderId) ?? string.Empty, item.Status))
            .ToList();
        return new GoGetSslOrderPage(orders, orders.Count < pageSize);
    }

    /// <summary>Maps one product.</summary>
    /// <param name="wire">The product.</param>
    /// <param name="currency">The account currency, or <see langword="null"/>.</param>
    /// <returns>The product, or <see langword="null"/> when it cannot be described to the host.</returns>
    private static CertificateProduct? ToProduct(GoGetSslProductWire wire, string? currency)
    {
        var id = GoGetSslWireValues.Text(wire.Id);
        var level = GoGetSslValidationLevels.FromWire(wire.ProductType);
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(wire.Product) || level is not { } validation)
        {
            return null;
        }

        var prices = Prices(wire.Prices);
        if (prices.Count == 0)
        {
            return null;
        }

        var sanEnabled = GoGetSslWireValues.Flag(wire.SanEnabled);
        var coverage = GoGetSslWireValues.Flag(wire.WildcardEnabled)
            ? CertificateCoverage.Wildcard
            : sanEnabled ? CertificateCoverage.MultiDomain : CertificateCoverage.Single;
        var maxSans = sanEnabled ? Math.Max(GoGetSslWireValues.Count(wire.SanMax) ?? 0, 0) : 0;
        var terms = prices.Keys.Order().ToList();
        var cost = currency is null ? (decimal?)null : prices[terms[0]];
        return new CertificateProduct(id, wire.Product.Trim(), validation, coverage, maxSans, terms)
        {
            Cost = cost,
            Currency = cost is null ? null : currency,
        };
    }

    /// <summary>
    /// Reads the base prices of a product: the members of <c>prices</c> whose name is a number of months. The nested
    /// <c>vendor</c>, <c>san</c> and <c>wildcard_san</c> objects are other prices and are skipped by their names.
    /// </summary>
    /// <param name="prices">The <c>prices</c> member.</param>
    /// <returns>The price of each period with a valid, non negative price.</returns>
    private static Dictionary<int, decimal> Prices(JsonElement prices)
    {
        var result = new Dictionary<int, decimal>();
        if (prices.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        foreach (var member in prices.EnumerateObject())
        {
            if (int.TryParse(member.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var months)
                && months > 0
                && GoGetSslWireValues.Money(member.Value) is { } price)
            {
                result[months] = price;
            }
        }

        return result;
    }

    /// <summary>Builds the validation step of one name from its validation word and the instructions keyed by it.</summary>
    /// <param name="name">The name.</param>
    /// <param name="methodWord">The validation word.</param>
    /// <param name="passed">Whether GoGetSSL reports the name as validated.</param>
    /// <param name="instructions">The object keyed by the validation word, or anything else when there is none.</param>
    /// <returns>The step.</returns>
    private static CertificateValidationStep Step(string name, string? methodWord, bool passed, JsonElement instructions)
    {
        var method = GoGetSslDcvMethods.FromWire(methodWord);
        var step = new CertificateValidationStep(
            name,
            method,
            passed ? CertificateValidationStepStatus.Passed : CertificateValidationStepStatus.Pending);
        if (methodWord is null
            || instructions.ValueKind != JsonValueKind.Object
            || !instructions.TryGetProperty(methodWord, out var detail))
        {
            return step;
        }

        return method switch
        {
            CertificateDcvMethod.Http => step with
            {
                HttpUrl = Member(detail, LinkMember),
                HttpContent = Member(detail, ContentMember),
            },
            CertificateDcvMethod.Cname when GoGetSslCnameRecord.TryParse(Member(detail, RecordMember)) is { } record => step with
            {
                CnameHost = record.Host,
                CnameTarget = record.Target,
            },
            CertificateDcvMethod.Email when detail.ValueKind == JsonValueKind.String => step with { ApproverEmail = detail.GetString() },
            _ => step,
        };
    }

    /// <summary>Reads a text member of an object.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the element is not an object or the member is not text.</returns>
    private static string? Member(JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    /// <summary>Three upper case ASCII letters.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[A-Z]{3}$", RegexOptions.CultureInvariant)]
    private static partial Regex CurrencyPattern();
}
