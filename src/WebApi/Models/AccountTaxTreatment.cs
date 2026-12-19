using System.Text.Json.Serialization;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>How an investment account is taxed. Stored as an int: append new values, never renumber.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AccountTaxTreatment
{
    Unclassified = 0,
    Taxable = 1,
    TaxDeferred = 2,
    TaxFree = 3,
}
