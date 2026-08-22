#nullable enable
using Godot;
using WorldofGoses.Domain;

namespace WorldofGoses.Ui;

/// <summary>
/// The surface a conversation is read on: a framed box that says who is talking
/// before it says what they said.
/// </summary>
/// <remarks>
/// <c>DEC-0039</c> replaced a speech balloon anchored over the speaker with this.
/// The balloon put the voice on the character, which is worth something, but it
/// paid for it by competing with a persistent HUD for space: it was a
/// <c>Control</c> the night repositioned by hand on every projection change,
/// clamped between the city panel and the expedition rail and dodging the status
/// bar and the dock — and the hand-measurement that required is what let a sizing
/// defect hide the whole opening scene behind a black column.
///
/// <para>
/// The box is placed by anchors in its own scene instead, above the action dock,
/// and never by arithmetic in code. What replaces the balloon's proximity is the
/// speaker's identity — a name and a portrait frame — and, once #98 lands, a
/// camera that steps toward whoever is talking. The band this project removed
/// long ago failed for the opposite reason: the words had no visible speaker.
/// A box without one is that band under a new name.
/// </para>
///
/// <para>
/// The portrait frame is deliberately empty today. There is no per-speaker art —
/// the fire spirit is drawn geometry, not a sprite — and the lineage splashes
/// that exist carry backgrounds and are not final. An empty frame beside a name
/// reads as a slot waiting; hiding the frame until art arrives would mean
/// building the layout twice.
/// </para>
/// </remarks>
[GlobalClass]
public partial class DialogueBox : PanelContainer
{
    /// <summary>Emitted when the player confirms the current line.</summary>
    [Signal]
    public delegate void ConfirmedEventHandler();

    private PanelContainer _portraitFrame = null!;
    private TextureRect _portrait = null!;
    private Label _portraitPending = null!;
    private Label _speakerName = null!;
    private Label _body = null!;
    private Label _hint = null!;

    public override void _Ready()
    {
        _portraitFrame = GetNode<PanelContainer>("Content/Layout/PortraitFrame");
        _portrait = GetNode<TextureRect>("Content/Layout/PortraitFrame/Portrait");
        _portraitPending = GetNode<Label>("Content/Layout/PortraitFrame/Pending");
        _portraitPending.Text = UiText.Get("dialogue.portrait.pending");
        _speakerName = GetNode<Label>("Content/Layout/Text/SpeakerName");
        _body = GetNode<Label>("Content/Layout/Text/Body");
        _hint = GetNode<Label>("Content/Layout/Text/Hint");

        // The whole box is the confirm affordance, so it stops the pointer and
        // every child ignores it. A Stop-filtered child consumes the click
        // before this Control's _GuiInput runs — silently, and invisibly to code
        // review, which is the defect class the balloon's own comment warned
        // about and the reason clicks here are verified with real clicks.
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = OverlayLayers.DialogueSurface;
        Visible = false;
    }

    /// <summary>
    /// Shows one beat. <paramref name="speakerName"/> is already localised and
    /// empty for narration, which is the one case with nobody to name: the world
    /// is talking, so the box drops the portrait frame and the name row and
    /// centres the body.
    /// </summary>
    public void Speak(string body, string confirmHint, DialogueVoice voice, string speakerName)
    {
        bool spoken = voice == DialogueVoice.Speech;
        _body.Text = body;
        _hint.Text = confirmHint;
        _hint.Visible = confirmHint.Length > 0;

        _portraitFrame.Visible = spoken;
        // The frame is a slot waiting, and it has to say so: an empty inset with
        // nothing in it reads as a surface that failed to load, which DEC-0039
        // names as the thing a missing portrait must never look like. Captured
        // before the caption existed, it read as a black rectangle.
        _portraitPending.Visible = _portrait.Texture is null;
        _speakerName.Visible = spoken && speakerName.Length > 0;
        _speakerName.Text = speakerName;

        // Narration is the world's voice, so it is centred and carries the
        // quieter tier; speech is someone talking to you, so it is ranged left.
        // Both colours live in the theme: the balloon modulated a Label by a
        // Color literal declared in C#, which is the pattern the styling rule
        // exists to prevent.
        _body.ThemeTypeVariation = spoken ? "DialogText" : "DialogNarration";
        _body.HorizontalAlignment = spoken
            ? HorizontalAlignment.Left
            : HorizontalAlignment.Center;

        Visible = true;
        UiMotion.FadeIn(this);
    }

    public void Vanish() => Visible = false;

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
        AcceptEvent();
        EmitSignal(SignalName.Confirmed);
    }
}
