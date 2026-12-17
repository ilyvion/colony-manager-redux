// HarmonyModStacktraceCaching.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if v1_5
using HarmonyModSettings = HarmonyMod.HarmonyMain;
#else
using HarmonyModSettings = HarmonyMod.Settings;
#endif

namespace ColonyManagerRedux;

/// <summary>
/// Renders exceptions with the Harmony mod's stack trace caching turned off, so the text holds
/// the full stack trace rather than a reference to one logged earlier.
/// </summary>
internal static class HarmonyModStacktraceCaching
{
    private static bool _harmonyModMissing;

    /// <summary>
    /// <paramref name="exception"/>'s <c>ToString()</c> with stack trace caching turned off,
    /// or its plain <c>ToString()</c> when the Harmony mod's assembly isn't loaded.
    /// </summary>
    public static string ToStringUncached(Exception exception)
    {
        if (!_harmonyModMissing)
        {
            try
            {
                return ToStringWithCachingDisabled(exception);
            }
            catch (FileNotFoundException)
            {
                _harmonyModMissing = true;
            }
            catch (TypeLoadException)
            {
                _harmonyModMissing = true;
            }
        }
        return exception.ToString();
    }

    // Kept out of line so a missing HarmonyMod assembly fails at this call, not in the caller.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string ToStringWithCachingDisabled(Exception exception)
    {
        var originalValue = HarmonyModSettings.noStacktraceCaching;
        HarmonyModSettings.noStacktraceCaching = true;
        try
        {
            return exception.ToString();
        }
        finally
        {
            HarmonyModSettings.noStacktraceCaching = originalValue;
        }
    }
}
