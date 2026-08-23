#nullable enable
using System;

namespace WorldofGoses.Domain;

/// <summary>
/// The food a party set out carrying. A party may explicitly carry none; absence
/// is domain state, not a zero-sized fake reservation or a sentinel resource.
/// </summary>
/// <remarks>
/// Provisions are what the store could give, not a toll the store had to pay: an
/// expedition is never refused for an empty larder, because whether a citizen can
/// walk out of the gate is a fact about the citizen. What an empty larder decides is
/// how long the party can stay out — which is a risk it runs on the road, and the
/// road is where it is answered.
/// </remarks>
public readonly record struct ExpeditionProvisions
{
    private ExpeditionProvisions(ResourceType? resource, int rations)
    {
        if (resource.HasValue != (rations > 0))
        {
            throw new ArgumentException(
                "Provisions must be either None or one positive amount of one resource.");
        }
        Resource = resource;
        Rations = rations;
    }

    public ResourceType? Resource { get; }

    /// <summary>Jornadas of food for one person, one ration each.</summary>
    public int Rations { get; }

    public bool IsNone => !Resource.HasValue;

    public static ExpeditionProvisions None { get; } = new(null, 0);

    public static ExpeditionProvisions Carried(ResourceType resource, int rations) =>
        new(resource, rations);
}
