using System;
using YoYoStudio.GUI;
using YoYoStudio.GUI.Gadgets;
using YoYoStudio.GUI.Layout;
using YoYoStudio.GUI.Utils;

namespace DamirLut.ShaderPreview.Inspector;

/// <summary>
/// Frame navigation toolbar for the shader preview, built from the IDE layout
/// "Ins_SpritePreviewPlayControl" — the exact same gadget tree the sprite
/// inspector preview uses (button_left/button_right with auto-repeat,
/// button_play and frame_label). The owner drives it through
/// <see cref="SetFrame"/>/<see cref="SetPlaying"/>/<see cref="SetEnabled"/>
/// and reacts to <see cref="StepRequested"/>/<see cref="PlayToggled"/>.
/// </summary>
internal sealed class SpritePlaybackControls
{
    private const int AutoRepeatStartMs = 350;
    private const int AutoRepeatDelayMs = 100;

    private readonly GUIBase m_root;
    private readonly Button m_playButton;
    private readonly Button m_btnLeft;
    private readonly Button m_btnRight;
    private readonly Label m_frameLabel;

    /// <summary>Requested a relative frame step (-1/+1); repeats while held.</summary>
    public event Action<int> StepRequested;

    /// <summary>The play/stop button was clicked.</summary>
    public event Action PlayToggled;

    public SpritePlaybackControls()
    {
        var layout = LayoutManager.CreateLayout("Ins_SpritePreviewPlayControl");
        m_root = (layout != null && layout.Count > 0) ? layout[0] as GUIBase : null;
        if (m_root == null)
        {
            utils.Logger.Info("SpritePlaybackControls: layout Ins_SpritePreviewPlayControl not found.");
            return;
        }

        m_btnLeft = m_root.FindGadget<Button>("button_left");
        m_btnRight = m_root.FindGadget<Button>("button_right");
        m_playButton = m_root.FindGadget<Button>("button_play");
        m_frameLabel = m_root.FindGadget<Label>("frame_label");

        if (m_btnLeft != null)
        {
            m_btnLeft.AutoRepeater = new AutoRepeater(AutoRepeatStartMs, AutoRepeatDelayMs);
            m_btnLeft.OnButtonClick.DoEveryTime(() => StepRequested?.Invoke(-1));
        }
        if (m_btnRight != null)
        {
            m_btnRight.AutoRepeater = new AutoRepeater(AutoRepeatStartMs, AutoRepeatDelayMs);
            m_btnRight.OnButtonClick.DoEveryTime(() => StepRequested?.Invoke(1));
        }
        if (m_playButton != null)
        {
            m_playButton.OnButtonClick.DoEveryTime(() => PlayToggled?.Invoke());
        }
        if (m_frameLabel != null)
        {
            m_frameLabel.Caption = "1";
        }
    }

    public GUIBase Root => m_root;

    /// <summary>Shows the 1-based frame number, like the sprite inspector.</summary>
    public void SetFrame(int frameIndex)
    {
        if (m_frameLabel != null)
        {
            m_frameLabel.Caption = (frameIndex + 1).ToString();
        }
    }

    public void SetPlaying(bool playing)
    {
        if (m_playButton != null)
        {
            m_playButton.StyleName = playing ? "ins_sprite_stop_button" : "ins_sprite_play_button";
        }
        if (m_btnLeft != null)
        {
            m_btnLeft.Deactivated = playing;
        }
        if (m_btnRight != null)
        {
            m_btnRight.Deactivated = playing;
        }
    }

    /// <summary>Disables the whole toolbar when there is nothing to animate (0/1 frames).</summary>
    public void SetEnabled(bool enabled)
    {
        if (m_root != null)
        {
            m_root.RequestDisabled = !enabled;
        }
    }

    public void AttachTo(GUIBase parent)
    {
        parent?.AddChildGadget(m_root, -1);
    }
}
