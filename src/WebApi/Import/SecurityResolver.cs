using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Import;

/// <summary>What printed values mean: a security, not a security, or nothing known yet.</summary>
public readonly record struct SecurityMatch(Instrument? Instrument, bool Known)
{
    public static readonly SecurityMatch Unknown = new(null, false);
    public static readonly SecurityMatch NotASecurity = new(null, true);
}

/// <summary>
/// Matches printed values against the security master (docs/portfolio-design.md, 4.5). Exact only. A printed identifier
/// decides alone: when it is unknown the name is not tried, since a name is weaker and could say otherwise. A name counts
/// only through an alias.
/// </summary>
public sealed class SecurityResolver
{
    private readonly Dictionary<int, Instrument> instruments;
    private readonly Dictionary<string, Instrument> identifiers = new(StringComparer.Ordinal);
    private readonly Dictionary<(string?, AliasKind, string), InstrumentAlias> aliases;

    public SecurityResolver(IReadOnlyCollection<Instrument> known, IEnumerable<InstrumentAlias> versions)
    {
        instruments = known.ToDictionary(i => i.InstrumentID);
        foreach (var instrument in known)
        {
            foreach (var id in new[] { instrument.Symbol, instrument.Cusip, instrument.Isin })
            {
                if (id is not null)
                {
                    identifiers[id] = instrument;
                }
            }
        }
        aliases = versions.GroupBy(a => (a.Institution, a.Kind, a.Value))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.InstrumentAliasID).First());
    }

    public static async Task<SecurityResolver> LoadAsync(BudgetDbContext db, CancellationToken ct = default) =>
        new(await db.Instruments.AsNoTracking().ToListAsync(ct), await db.InstrumentAliases.AsNoTracking().ToListAsync(ct));

    public SecurityMatch Resolve(string institution, string? symbol, string? name)
    {
        if (symbol is not null)
        {
            return Alias(institution, AliasKind.Symbol, symbol)
                ?? (identifiers.TryGetValue(symbol, out var found) ? new SecurityMatch(found, true) : SecurityMatch.Unknown);
        }
        return name is null ? SecurityMatch.NotASecurity : Alias(institution, AliasKind.Name, name) ?? SecurityMatch.Unknown;
    }

    /// <summary>An institution's own alias before one for every institution.</summary>
    private SecurityMatch? Alias(string institution, AliasKind kind, string value)
    {
        foreach (var scope in new[] { institution, null })
        {
            if (aliases.TryGetValue((scope, kind, value), out var alias) && !alias.Removed)
            {
                return alias.InstrumentID is { } id ? new SecurityMatch(instruments[id], true) : SecurityMatch.NotASecurity;
            }
        }
        return null;
    }
}
