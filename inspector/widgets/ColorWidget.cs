using System;
using DamirLut.ShaderPreview.Renderers;
using YoYoStudio.Core.Utils;
using YoYoStudio.GUI;
using YoYoStudio.GUI.Gadgets;

namespace DamirLut.ShaderPreview.Inspector.Widgets;

/// <summary>
/// Colour editor for vec3/vec4 uniforms whose name hints at a colour
/// (color/colour/tint/rgb/rgba). Emits float[] RGBA (alpha only for vec4).
/// </summary>
internal sealed class ColorWidget : UniformWidgetBase
{
    private readonly ColourSelectButton m_colorButton;
    private readonly bool m_hasAlpha;
    private Colour m_colour = Colour.White;

    public ColorWidget(ShaderUniform uniform) : base(uniform)
    {
        m_hasAlpha = uniform.ComponentCount == 4;

        m_colorButton = new ColourSelectButton
        {
            SpawnDialogInParent = true,
            AllowAlphaChannel = m_hasAlpha,
            UseAlphaGradient = m_hasAlpha
        };
        m_colorButton.OnValueChanged.DoEveryTime((string _) => OnColourChanged());

        var container = new GUIBase { UseRenderTarget = false };
        container.Height = GUIMeasurement.DpiPixels(26f);

        WidgetLayout.Stretch(m_colorButton, 0f, 2f, 0f, 2f);
        container.AddChildGadget(m_colorButton, -1);

        RootGadget = container;
    }

    private void OnColourChanged()
    {
        Colour colour = m_colorButton.SelectedColour;
        if (colour == null)
        {
            return;
        }
        m_colour = colour;
        NotifyChanged(ToFloats());
    }

    private float[] ToFloats()
    {
        return new float[] { m_colour.redf, m_colour.greenf, m_colour.bluef, m_hasAlpha ? m_colour.alphaf : 1f };
    }

    public override object GetValue()
    {
        return ToFloats();
    }

    public override void SetValue(object value)
    {
        if (value is Colour colour)
        {
            m_colour = colour;
            m_colorButton.SetSelectedColour(colour, false);
        }
        else if (value is float[] fa && fa.Length >= 3)
        {
            var c = new Colour(fa[0], fa[1], fa[2], fa.Length > 3 ? fa[3] : 1f);
            m_colour = c;
            m_colorButton.SetSelectedColour(c, false);
        }
    }
}
