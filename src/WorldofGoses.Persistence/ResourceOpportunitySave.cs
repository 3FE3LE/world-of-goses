#nullable enable

using WorldofGoses.Domain;
namespace WorldofGoses.Persistence;

public sealed class ResourceOpportunitySave
{
    public int Id { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public int? ReservedByExpeditionId { get; set; }

    /// <summary>
    /// Where the source is, in pixels from the gate. Zero on everything written before
    /// v43 and on the city's own starting sources, which are near country by definition.
    /// </summary>
    public double DistancePx { get; set; }
}
