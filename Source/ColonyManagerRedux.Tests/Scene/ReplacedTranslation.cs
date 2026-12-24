// ReplacedTranslation.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Replaces the active language's text for a Keyed translation until disposed, as switching
/// language does.
/// </summary>
internal sealed class ReplacedTranslation : IDisposable
{
    private readonly LoadedLanguage.KeyedReplacement? _original;
    private readonly string _key;

    public ReplacedTranslation(string key, string value)
    {
        _key = key;
        var replacements = LanguageDatabase.activeLanguage.keyedReplacements;
        _ = replacements.TryGetValue(key, out _original);
        replacements[key] = new LoadedLanguage.KeyedReplacement { key = key, value = value };
    }

    public void Dispose()
    {
        var replacements = LanguageDatabase.activeLanguage.keyedReplacements;
        if (_original == null)
        {
            _ = replacements.Remove(_key);
        }
        else
        {
            replacements[_key] = _original;
        }
    }
}
