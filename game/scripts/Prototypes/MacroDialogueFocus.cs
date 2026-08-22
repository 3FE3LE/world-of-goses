#nullable enable
using Godot;

namespace WorldofGoses.Prototypes;

/// <summary>
/// The camera leaning toward whoever is talking, and leaning back when the
/// conversation ends. A handful of discrete steps in each direction, at the
/// project's own cadence.
/// </summary>
/// <remarks>
/// Same shape as the building-entry push and for the same reason: the camera in
/// this game never glides. Zoom is quantised for the player (one whole step per
/// wheel notch) and every scripted move is a small number of jumps at
/// <see cref="PixelMotion.CadenceSeconds"/>, so a smooth interpolation here
/// would be the one continuous motion in a world built out of steps.
///
/// <para>
/// What it does *not* do is pan, and that is deliberate: zooming toward a pivot
/// keeps that point of the world where it already is on screen, so leaning in on
/// a speaker needs no camera travel and cannot fight follow mode, which owns the
/// vanishing point rather than the transform.
/// </para>
///
/// <para>
/// The zoom it returns to is the zoom the player had, not a default: a
/// conversation borrows the camera and gives back exactly what it took. Kept as
/// a plain class with no host node so the whole in-and-out can be stepped in a
/// test rather than reviewed in a screenshot.
/// </para>
/// </remarks>
internal sealed class MacroDialogueFocus
{
    private readonly int _steps;
    private readonly float _cadenceSeconds;

    private float _accumulator;
    private int _step;
    private float _fromZoom;
    private float _toZoom;

    public MacroDialogueFocus(int steps, float cadenceSeconds)
    {
        _steps = steps < 1 ? 1 : steps;
        _cadenceSeconds = cadenceSeconds <= 0f ? 1f / 12f : cadenceSeconds;
    }

    /// <summary>True while a lean in or out still has steps to take.</summary>
    public bool IsMoving { get; private set; }

    /// <summary>True once the camera has been borrowed and not yet given back.</summary>
    public bool IsHeld { get; private set; }

    /// <summary>Where the camera leans toward; also the pivot it retraces on the way out.</summary>
    public Vector2 PivotLocal { get; private set; }

    /// <summary>The zoom the conversation borrowed the camera from.</summary>
    public float ReturnZoom { get; private set; }

    /// <summary>
    /// Leans toward <paramref name="pivotLocal"/>. Does nothing when the camera
    /// is already held: a conversation of many beats borrows the camera once, and
    /// pushing again per line would pump the view in and out of every sentence.
    /// </summary>
    public void Begin(Vector2 pivotLocal, float currentZoom, float targetZoom)
    {
        if (IsHeld) return;
        IsHeld = true;
        PivotLocal = pivotLocal;
        ReturnZoom = currentZoom;
        _fromZoom = currentZoom;
        _toZoom = targetZoom;
        _step = 0;
        _accumulator = 0f;
        IsMoving = !Mathf.IsEqualApprox(currentZoom, targetZoom);
    }

    /// <summary>
    /// Leans back to the zoom the camera was borrowed from, retracing the same
    /// pivot. Does nothing when nothing was borrowed.
    /// </summary>
    public void Release()
    {
        if (!IsHeld) return;
        _fromZoom = _toZoom;
        _toZoom = ReturnZoom;
        _step = 0;
        _accumulator = 0f;
        IsHeld = false;
        IsMoving = !Mathf.IsEqualApprox(_fromZoom, _toZoom);
    }

    /// <summary>
    /// Gives the camera back at once, without stepping. Used when something else
    /// is about to take it — a building entry — so the two pushes can never own
    /// the transform in the same frame.
    /// </summary>
    public bool TryCancel(out float zoom)
    {
        zoom = ReturnZoom;
        bool borrowed = IsHeld || IsMoving;
        IsHeld = false;
        IsMoving = false;
        _step = 0;
        _accumulator = 0f;
        return borrowed;
    }

    /// <summary>
    /// Advances the lean. Returns true when a step fired this call, with the zoom
    /// that step lands on; the caller applies it toward <see cref="PivotLocal"/>.
    /// </summary>
    public bool TryStep(float delta, out float zoom)
    {
        zoom = _toZoom;
        if (!IsMoving) return false;
        _accumulator += delta;
        bool stepped = false;
        while (_accumulator >= _cadenceSeconds && IsMoving)
        {
            _accumulator -= _cadenceSeconds;
            _step++;
            zoom = Mathf.Lerp(_fromZoom, _toZoom, (float)_step / _steps);
            stepped = true;
            if (_step >= _steps)
            {
                zoom = _toZoom;
                IsMoving = false;
            }
        }
        return stepped;
    }
}
