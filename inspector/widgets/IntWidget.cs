using System;
using DamirLut.ShaderPreview.Renderers;
using YoYoStudio.Core.Utils;
using YoYoStudio.GUI;
using YoYoStudio.GUI.Gadgets;

namespace DamirLut.ShaderPreview.Inspector.Widgets;

/// <summary>Scalar integer uniform editor backed by an integer numeric text box. Emits int[].</summary>
internal sealed class IntWidget : UniformWidgetBase
{
    private readonly NumericTextBox m_textBox;
    private bool m_syncing;
    private int m_value;

    public IntWidget(ShaderUniform uniform) : base(uniform)
    {
        m_value = (int)Math.Round(uniform.DefaultValue ?? 0f);

        m_textBox = new NumericTextBox
        {
            InputType = eNumericInputType.Integer,
            AllowFloatingPoint = false,
            Value = m_value,
            TextBoxHasButtons = false
        };
        m_textBox.OnValueChanged.DoEveryTime((string _) => OnChanged());

        var container = new GUIBase { UseRenderTarget = false };
        container.Height = GUIMeasurement.DpiPixels(26f);

        WidgetLayout.Stretch(m_textBox, 0f, 2f, 0f, 2f);
        container.AddChildGadget(m_textBox, -1);

        RootGadget = container;
    }

    private void OnChanged()
    {
        if (m_syncing)
        {
            return;
        }
        m_value = (int)Math.Round(m_textBox.Value);
        NotifyChanged(new int[] { m_value });
    }

    public override object GetValue()
    {
        return new int[] { m_value };
    }

    public override void SetValue(object value)
    {
        int v = 0;
        if (value is int iv)
        {
            v = iv;
        }
        else if (value is int[] ia && ia.Length > 0)
        {
            v = ia[0];
        }
        else if (value is float f)
        {
            v = (int)Math.Round(f);
        }

        m_syncing = true;
        m_value = v;
        m_textBox.Value = v;
        m_syncing = false;
    }
}
