using System;
using DamirLut.ShaderPreview.Renderers;
using YoYoStudio.Core.Utils;
using YoYoStudio.GUI;
using YoYoStudio.GUI.Gadgets;

namespace DamirLut.ShaderPreview.Inspector.Widgets;

/// <summary>Boolean uniform editor backed by a checkbox. Emits bool.</summary>
internal sealed class BoolWidget : UniformWidgetBase
{
    private readonly CheckBox m_checkBox;
    private bool m_syncing;
    private bool m_value;

    public BoolWidget(ShaderUniform uniform) : base(uniform)
    {
        m_checkBox = new CheckBox();
        m_checkBox.OnValueChanged.DoEveryTime((string _) => OnCheckedChanged());

        var container = new GUIBase { UseRenderTarget = false };
        container.Height = GUIMeasurement.DpiPixels(24f);

        WidgetLayout.Stretch(m_checkBox, 0f, 2f, 0f, 2f);
        container.AddChildGadget(m_checkBox, -1);

        RootGadget = container;
    }

    private void OnCheckedChanged()
    {
        if (m_syncing)
        {
            return;
        }
        m_value = m_checkBox.Checked;
        NotifyChanged(m_value);
    }

    public override object GetValue()
    {
        return m_value;
    }

    public override void SetValue(object value)
    {
        bool v = false;
        if (value is bool b)
        {
            v = b;
        }
        else if (value is int iv)
        {
            v = iv != 0;
        }
        else if (value is int[] ia && ia.Length > 0)
        {
            v = ia[0] != 0;
        }

        m_syncing = true;
        m_value = v;
        m_checkBox.Checked = v;
        m_syncing = false;
    }
}
