#nullable enable
using Godot;
using WorldofGoses.Domain;
using WorldofGoses.Ui;

namespace WorldofGoses;

/// <summary>
/// The fire spirit's voice, spoken from where the spirit is standing.
///
/// <para>
/// The night's current surface, and a temporary one: <c>DEC-0039</c> moves
/// dialogue to a framed box that shows who is talking, because a balloon
/// competes with the persistent HUD for the space it needs. What this class
/// must not lose on the way out is the lesson it was built on — the bottom
/// band it replaced (<c>FirstNightDialogueStrip</c>, removed, decided in
/// <c>DEC-0014</c> §3) failed because the words had no visible speaker, not
/// because of where it sat.
/// </para>
///
/// <para>
/// The whole balloon is the confirm affordance: clicking anywhere on it
/// advances. That removes the button the band needed and, with it, the
/// "continuar y continuar" rhythm of two competing rectangles.
/// </para>
/// </summary>
[GlobalClass]
public partial class FirstNightSpeechBubble : Control
{
    /// <summary>Width of the reading column, in logical pixels.</summary>
    private const int BubbleWidth = 380;

    /// <summary>Gap between the tail's point and the speaker's anchor.</summary>
    private const int SpeakerGap = 18;

    private const int TailWidth = 14;
    private const int TailHeight = 10;
    private const int HudPanelGap = 16;

    /// <summary>Narration reads a shade back from the surface, like a caption.</summary>
    private static readonly Color NarrationTint = new(0.86f, 0.84f, 0.80f, 1f);

    /// <summary>Emitted when the player confirms the current line.</summary>
    [Signal]
    public delegate void ConfirmedEventHandler();

    private PanelContainer _panel = null!;
    private Label _body = null!;
    private Polygon2D _tail = null!;
    private Label _hint = null!;
    private bool _hasSpeaker = true;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = OverlayLayers.WorldDialogue;
        // The balloon sizes to its content and is placed by hand, so it must
        // not be laid out by a parent container.
        SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        CustomMinimumSize = new Vector2(BubbleWidth, 0);

        // Pass, not the PanelContainer default of Stop: the whole balloon is
        // the confirm affordance, and a Stop-filtered child consumes the click
        // before this Control's _GuiInput ever runs — silently, and invisibly
        // to code review.
        _panel = new PanelContainer
        {
            ThemeTypeVariation = "OverlayPanel",
            MouseFilter = MouseFilterEnum.Pass,
        };
        _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        _panel.AddChild(column);

        _body = new Label
        {
            ThemeTypeVariation = "DialogText",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            HorizontalAlignment = HorizontalAlignment.Left,
            MouseFilter = MouseFilterEnum.Ignore,
            // The wrap width has to live on the Label, not on an ancestor.
            // FollowSpeaker sizes the balloon from GetCombinedMinimumSize, and
            // an autowrapped Label with no width of its own reports the height
            // it would need if it wrapped at zero — one line per character.
            // Measured at 1280x720: the balloon came out 380x~900, the
            // placement clamp then pinned it to y=8 where the status bar cuts
            // its first line off, and wrapping 87 characters that way cost a
            // 627 ms frame spike. One opening line, three symptoms, one cause.
            CustomMinimumSize = new Vector2(BubbleWidth, 0),
        };
        column.AddChild(_body);

        _hint = new Label
        {
            ThemeTypeVariation = "BodySmall",
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        column.AddChild(_hint);

        // The tail is authored geometry rather than an asset: none of the
        // three Kenney packs ships a tailed balloon frame, and the only
        // balloon art in them is a 16x16 cursor glyph, which cannot be
        // 9-sliced to an arbitrary reading width.
        _tail = new Polygon2D
        {
            Polygon = new[]
            {
                new Vector2(-TailWidth * 0.5f, 0f),
                new Vector2(TailWidth * 0.5f, 0f),
                new Vector2(0f, TailHeight),
            },
            Color = new Color(0.035f, 0.043f, 0.064f, 0.985f),
        };
        AddChild(_tail);

        Visible = false;
    }

    /// <summary>
    /// Shows an already-localised line. <paramref name="confirmHint"/> is the
    /// quiet affordance label ("Continue", "Give in to sleep") that tells the
    /// player the balloon itself is clickable.
    /// </summary>
    public void Speak(
        string body,
        string confirmHint,
        DialogueVoice voice,
        bool speakerOnScreen)
    {
        _body.Text = body;
        _hint.Text = confirmHint;

        // The rule lives here, so no caller can get it wrong: a tail is drawn
        // when somebody is actually speaking AND they are on screen to point at.
        // Voice comes from the node; presence is a fact about the scene. The
        // night opens on narration at a stage where SpiritIsPresent is still
        // false, and a tail there would point at empty ground.
        bool spoken = voice == DialogueVoice.Speech;
        _hasSpeaker = spoken && speakerOnScreen;
        _tail.Visible = _hasSpeaker;

        // Narration is the world's voice, so it is centred and quieter; speech
        // is someone talking to you, so it is ranged left and carries the
        // dialogue tier. Without the distinction a tail-less balloon still read
        // as a character speaking, just one whose tail had gone missing.
        _body.ThemeTypeVariation = spoken ? "DialogText" : "BodyText";
        _body.HorizontalAlignment = spoken
            ? HorizontalAlignment.Left
            : HorizontalAlignment.Center;
        _body.Modulate = spoken ? Colors.White : NarrationTint;

        Visible = true;
        UiMotion.FadeIn(this);
    }

    public void Vanish() => Visible = false;

    /// <summary>
    /// Places the balloon above the speaker, clamped so it never leaves the
    /// viewport when the spirit stands near an edge. The tail keeps pointing
    /// at the speaker even when the body has been pushed sideways.
    /// </summary>
    public void FollowSpeaker(Vector2 speakerPosition)
    {
        Vector2 size = _panel.GetCombinedMinimumSize();
        size.X = Mathf.Max(size.X, BubbleWidth);
        Size = size;

        Rect2 viewport = GetViewportRect();
        float worldLeft = CitySummaryPanel.PanelWidth + HudPanelGap;
        float worldRight = viewport.Size.X - ExpeditionRail.PanelWidth - HudPanelGap;
        float left = Mathf.Clamp(
            speakerPosition.X - size.X * 0.5f,
            worldLeft,
            Mathf.Max(worldLeft, worldRight - size.X));

        // Above the speaker by default, below when there is no room. Clamping
        // to the top edge instead would drop the balloon *onto* the speaker
        // and hide the very thing it points at — the spirit vanishing behind
        // its own dialogue.
        float above = speakerPosition.Y - SpeakerGap - TailHeight - size.Y;
        bool placeBelow = above < 8f;
        float top = placeBelow ? speakerPosition.Y + SpeakerGap + TailHeight : above;
        top = Mathf.Min(top, Mathf.Max(8f, viewport.Size.Y - size.Y - 8f));

        Position = new Vector2(Mathf.Round(left), Mathf.Round(top));

        if (!_hasSpeaker) return;
        float tailX = Mathf.Clamp(speakerPosition.X - left, TailWidth, Mathf.Max(TailWidth, size.X - TailWidth));
        _tail.Position = new Vector2(Mathf.Round(tailX), Mathf.Round(placeBelow ? 0f : size.Y));
        // Flip the tail so it always points back at the speaker.
        _tail.Scale = new Vector2(1f, placeBelow ? -1f : 1f);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
        AcceptEvent();
        EmitSignal(SignalName.Confirmed);
    }
}
