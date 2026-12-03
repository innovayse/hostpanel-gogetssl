namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;

/// <summary>Where the placement of one order stands in the plugin store. Stored by name, never by number.</summary>
public enum GoGetSslPlacementState
{
    /// <summary>The order is about to be sent, or was sent and its answer was lost; the order id is not known yet.</summary>
    Placing = 1,

    /// <summary>GoGetSSL answered the order id, which the entry holds.</summary>
    Placed = 2,
}
