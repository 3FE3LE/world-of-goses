#nullable enable
namespace WorldofGoses.Prototypes;

/// <summary>
/// One cross-section of a volume piece, parallel to its facade.
/// <paramref name="DepthPx"/> is how far behind the facade it sits, in
/// world pixels; <paramref name="Image"/> is what that cross-section shows
/// to a camera in front of the piece.
/// </summary>
internal readonly record struct VolumeSlice(int DepthPx, PixelGrid Image);
