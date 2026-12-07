using System.Runtime.CompilerServices;

using YamStudio.Belfast.WebApi.Auth;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>
/// Every test host runs with the development switch on (the fixed development owner), exactly as local development does. The
/// sign-in tests turn it off with <c>UseSetting(SignIn.DevFlagKey, "0")</c> and give their own settings.
/// </summary>
internal static class DevSignIn
{
    [ModuleInitializer]
    internal static void Enable() => Environment.SetEnvironmentVariable(SignIn.DevFlagKey, "1");
}
