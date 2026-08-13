using System;
using DamirLut.ShaderPreview.Renderers;
using YoYoStudio.Core.Utils;
using YoYoStudio.GUI;
using YoYoStudio.GUI.Gadgets;

namespace DamirLut.ShaderPreview.Inspector.Widgets;

/// <summary>
/// Component-wise vector editor (vec2/3/4 and ivec/bvec variants) built as a
/// row of numeric text boxes inside a grid. Emits float[] or int[].
/// </summary>
internal sealed class VectorWidget : UniformWidgetBase
{
    private readonly bool m_isInt;
    private readonly int m_count;
    private readonly NumericTextBox[] m_boxes;
    private bool m_syncing;

    public VectorWidget(ShaderUniform uniform) : base(uniform)
    {
        m_count = Math.Max(1, uniform.ComponentCount);
        m_isInt = IsIntKind(uniform.Kind);

        float def = uniform.DefaultValue ?? 0f;
        m_boxes = new NumericTextBox[m_count];

        var container = new GUIBase { UseRenderTarget = false };
        container.Height = GUIMeasurement.DpiPixels(26f);

        var grid = new Grid(m_count, 1);
        grid.GridRowLayout = new[] { GridLayout.RemainderProportion(1f) };
        grid.GridColumnLayout = BuildColumns(m_count);
        grid.ColumnSpacing = GUIMeasurement.DpiPixels(4f);
        WidgetLayout.Stretch(grid, 0f, 2f, 0f, 2f);
        container.AddChildGadget(grid, -1);

        for (int i = 0; i < m_count; i++)
        {
            int index = i;
            var box = new NumericTextBox
            {
                InputType = m_isInt ? eNumericInputType.Integer : eNumericInputType.Real,
                AllowFloatingPoint = !m_isInt,
                Value = def,
                TextBoxHasButtons = false
            };
            box.OnValueChanged.DoEveryTime((string _) => OnComponentChanged(index));
            m_boxes[i] = box;
            grid.AddChildGadget(box, 0, i);
        }

        RootGadget = container;
    }

    private static bool IsIntKind(ShaderUniformKind kind)
    {
        switch (kind)
        {
            case ShaderUniformKind.Int:
            case ShaderUniformKind.IVec2:
            case ShaderUniformKind.IVec3:
            case ShaderUniformKind.IVec4:
            case ShaderUniformKind.BVec2:
            case ShaderUniformKind.BVec3:
            case ShaderUniformKind.BVec4:
                return true;
            default:
                return false;
        }
    }

    private static GridLayout[] BuildColumns(int count)
    {
        var layouts = new GridLayout[count];
        for (int i = 0; i < count; i++)
        {
            layouts[i] = GridLayout.RemainderProportion(1f);
        }
        return layouts;
    }

    private void OnComponentChanged(int index)
    {
        if (m_syncing)
        {
            return;
        }
        NotifyChanged(CurrentArray());
    }

    private object CurrentArray()
    {
        if (m_isInt)
        {
            var values = new int[m_count];
            for (int i = 0; i < m_count; i++)
            {
                values[i] = (int)Math.Round(m_boxes[i].Value);
            }
            return values;
        }

        var floats = new float[m_count];
        for (int i = 0; i < m_count; i++)
        {
            floats[i] = m_boxes[i].Value;
        }
        return floats;
    }

    public override object GetValue()
    {
        return CurrentArray();
    }

    public override void SetValue(object value)
    {
        m_syncing = true;
        if (value is float[] fa)
        {
            for (int i = 0; i < m_count; i++)
            {
                m_boxes[i].Value = i < fa.Length ? fa[i] : 0f;
            }
        }
        else if (value is int[] ia)
        {
            for (int i = 0; i < m_count; i++)
            {
                m_boxes[i].Value = i < ia.Length ? ia[i] : 0f;
            }
        }
        else if (value is float f)
        {
            for (int i = 0; i < m_count; i++)
            {
                m_boxes[i].Value = f;
            }
        }
        m_syncing = false;
    }
}
