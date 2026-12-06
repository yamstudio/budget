using Microsoft.Extensions.Configuration;

namespace YamStudio.Belfast.Migrate;

internal static class Entry
{
    private static Task<int> Main() =>
        Migrator.RunAsync(new ConfigurationBuilder().AddEnvironmentVariables().Build(), Console.Out, Console.Error);
}
