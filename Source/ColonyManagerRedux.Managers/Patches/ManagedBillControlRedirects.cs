// ManagedBillControlRedirects.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;

namespace ColonyManagerRedux.Managers.Patches;

/// <summary>
/// Redirects calls in a vanilla bill UI method to static wrappers that hide a managed bill's
/// controls.
/// </summary>
internal static class ManagedBillControlRedirects
{
    /// <summary>
    /// Replaces every call to each redirect's original method with a <c>call</c> to its static
    /// replacement, and logs an error naming each original that had no call in
    /// <paramref name="instructions"/>.
    /// </summary>
    internal static List<CodeInstruction> Apply(
        IEnumerable<CodeInstruction> instructions,
        string patchedMethod,
        params (MethodInfo Original, MethodInfo Replacement)[] redirects
    )
    {
        var counts = new int[redirects.Length];
        List<CodeInstruction> result = [];
        foreach (var instruction in instructions)
        {
            for (var i = 0; i < redirects.Length; i++)
            {
                if (instruction.Calls(redirects[i].Original))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = redirects[i].Replacement;
                    counts[i]++;
                    break;
                }
            }
            result.Add(instruction);
        }

        var missing = redirects
            .Where((_, i) => counts[i] == 0)
            .Select(r => r.Original.FullDescription())
            .ToList();
        if (missing.Count > 0)
        {
            ColonyManagerReduxMod.Instance.LogError(
                $"Could not hide every managed-bill control in {patchedMethod}, "
                    + $"no call to {string.Join(", ", missing)} was found."
            );
        }

        return result;
    }
}
