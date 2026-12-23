// DefaultSeeds.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Linq.Expressions;

namespace ColonyManagerRedux.Managers;

/// <summary>
/// How each field of a default settings class <typeparamref name="TSettings"/> seeds a new
/// <typeparamref name="TJob"/>. Every public instance field of <typeparamref name="TSettings"/>
/// must be listed exactly once, either as a <see cref="Seed{TValue}"/> applied by
/// <see cref="Apply"/> or as <see cref="Custom{TValue}"/> when the job applies it itself;
/// <c>DefaultSeedsTests</c> checks this.
/// </summary>
internal sealed class DefaultSeeds<TSettings, TJob>
{
    private readonly List<string> _fields = [];
    private readonly List<Action<TJob, TSettings>> _seeds = [];

    /// <summary>The names of the listed fields, in the order they were listed.</summary>
    public IReadOnlyList<string> Fields => _fields;

    /// <summary>
    /// Lists <paramref name="field"/>, which <see cref="Apply"/> passes to
    /// <paramref name="apply"/>. Seeds are applied in the order they're listed.
    /// </summary>
    public DefaultSeeds<TSettings, TJob> Seed<TValue>(
        Expression<Func<TSettings, TValue>> field,
        Action<TJob, TValue> apply
    )
    {
        _fields.Add(FieldName(field));
        var get = field.Compile();
        _seeds.Add((job, settings) => apply(job, get(settings)));
        return this;
    }

    /// <summary>
    /// Lists <paramref name="field"/> as applied by the job itself (in its <c>PostMake</c> or
    /// elsewhere) rather than by <see cref="Apply"/>.
    /// </summary>
    public DefaultSeeds<TSettings, TJob> Custom<TValue>(Expression<Func<TSettings, TValue>> field)
    {
        _fields.Add(FieldName(field));
        return this;
    }

    /// <summary>Applies every <see cref="Seed{TValue}"/> to <paramref name="job"/>.</summary>
    public void Apply(TJob job, TSettings settings)
    {
        foreach (var seed in _seeds)
        {
            seed(job, settings);
        }
    }

    private static string FieldName<TValue>(Expression<Func<TSettings, TValue>> field) =>
        field.Body is MemberExpression { Member: FieldInfo member } body
        && body.Expression == field.Parameters[0]
            ? member.Name
            : throw new ArgumentException(
                $"Expected a field of {typeof(TSettings).Name}, got {field}",
                nameof(field)
            );
}
