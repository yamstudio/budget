using System.Text.Json.Serialization;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>What kind of seller a vendor is. Stored as an int: append new values, never renumber.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum VendorKind
{
    Unclassified = 0,
    /// <summary>A shop, restaurant or venue at a physical place.</summary>
    Physical = 1,
    /// <summary>No meaningful place of purchase (online stores, services).</summary>
    Remote = 2,
    /// <summary>A person selling online or in person, rather than a business.</summary>
    Individual = 3,
}
