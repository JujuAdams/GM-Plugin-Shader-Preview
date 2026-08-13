using System;
using DamirLut.ShaderPreview.Renderers;
using YoYoStudio.Core.Utils;
using YoYoStudio.GUI;
using YoYoStudio.GUI.Gadgets;

namespace DamirLut.ShaderPreview.Inspector.Widgets;

/// <summary>
/// Scalar float editor: a slider (min/max/step from the shader's
/// "/// @inspector slider min=... max=... step=..." annotation) plus a numeric
/// text box for exact/out-of-range values.
/// The native slider works on integer values only, so the range is scaled by
/// 10/100/1000 (derived from the step) and the float value is the slider value
/// divided back. Step snapping happens both on the slider and when applying.
/// </summary>
internal sealed class FloatWidget : UniformWidgetBase
{
    private readonly BaseSlider m_slider;
    private readonly NumericTextBox m_textBox;
    private readonly float m_scale;
    private readonly float m_step;
    private bool m_syncing;
    private float m_value;

    public FloatWidget(ShaderUniform uniform) : base(uniform)
    {
        float def = uniform.DefaultValue ?? 0f;
        float min = uniform.MinValue ?? 0f;
        float max = uniform.MaxValue ?? 1f;
        m_step = uniform.Step ?? 0.01f;
        m_scale = PickScale(m_step);
        m_value = def;

        float sMin = min * m_scale;
        float sMax = max * m_scale;
        float sDef = def * m_scale;
        float sStep = Math.Max(1f, m_step * m_scale);

        m_slider = new BaseSlider
        {
            MinValue = sMin,
            MaxValue = sMax,
            ClickIncrement = sStep,
            FlowIncrement = sStep,
            MinDragIncrement = sStep,
            SliderValue = sDef,
            SliderFloatPrecision = 0
        };

        m_textBox = new NumericTextBox
        {
            InputType = eNumericInputType.Real,
            AllowFloatingPoint = true,
            Value = def,
            TextBoxHasButtons = false
        };

        m_slider.OnValueChanged.DoEveryTime((string _) => OnSliderChanged());
        m_textBox.OnValueChanged.DoEveryTime((string _) => OnTextBoxChanged());

        var container = new GUIBase { UseRenderTarget = false };
        container.Height = GUIMeasurement.DpiPixels(26f);

        WidgetLayout.Stretch(m_slider, 0f, 2f, 84f, 2f);

        m_textBox.Width = GUIMeasurement.DpiPixels(80f);
        m_textBox.Height = GUIMeasurement.DpiPixels(22f);
        m_textBox.Top = GUIMeasurement.DpiPixels(2f);
        m_textBox.Right = GUIMeasurement.DpiPixels(0f);

        container.AddChildGadget(m_slider, -1);
        container.AddChildGadget(m_textBox, -1);

        RootGadget = container;
    }

    private static float PickScale(float step)
    {
        if (step >= 1f)
        {
            return 1f;
        }
        if (step >= 0.1f)
        {
            return 10f;
        }
        if (step >= 0.01f)
        {
            return 100f;
        }
        return 1000f;
    }

    private void OnSliderChanged()
    {
        if (m_syncing)
        {
            return;
        }
        ApplyValue(m_slider.SliderValue / m_scale);
    }

    private void OnTextBoxChanged()
    {
        if (m_syncing)
        {
            return;
        }
        ApplyValue(m_textBox.Value);
    }

    private float Snap(float v)
    {
        if (m_step <= 0f)
        {
            return v;
        }
        return (float)Math.Round(v / m_step, MidpointRounding.AwayFromZero) * m_step;
    }

    private void ApplyValue(float raw)
    {
        float snapped = Snap(raw);
        m_syncing = true;
        m_value = snapped;
        m_slider.SliderValue = (float)Math.Round(snapped * m_scale);
        m_textBox.Value = snapped;
        m_syncing = false;
        NotifyChanged(new float[] { m_value });
    }

    public override object GetValue()
    {
        return new float[] { m_value };
    }

    public override void SetValue(object value)
    {
        float v = 0f;
        if (value is float f)
        {
            v = f;
        }
        else if (value is float[] fa && fa.Length > 0)
        {
            v = fa[0];
        }
        else if (value is double d)
        {
            v = (float)d;
        }
        else if (value is int iv)
        {
            v = iv;
        }

        m_syncing = true;
        m_value = v;
        m_slider.SliderValue = (float)Math.Round(v * m_scale);
        m_textBox.Value = v;
        m_syncing = false;
    }
}
