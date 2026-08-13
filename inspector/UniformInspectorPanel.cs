using System;
using System.Collections.Generic;
using DamirLut.ShaderPreview.Inspector.Widgets;
using DamirLut.ShaderPreview.Renderers;
using YoYoStudio.Core.Utils;
using YoYoStudio.GUI;
using YoYoStudio.GUI.Gadgets;
using YoYoStudio.Graphics;

namespace DamirLut.ShaderPreview.Inspector;

/// <summary>
/// Scrollable list of uniform editors. Each parsed <see cref="ShaderUniform"/>
/// becomes a labelled row whose editor widget is chosen by
/// <see cref="UniformWidgetFactory"/>. Value changes are re-raised as
/// <see cref="UniformChanged"/> for the hosting gadget to apply to the renderer.
/// </summary>
internal sealed class UniformInspectorPanel : GUIBase
{
    private const float RowHeight = 28f;
    private const float LabelWidth = 140f;

    private readonly ScrollPanel m_scrollPanel;
    private readonly GUIBase m_contentArea;
    private readonly Dictionary<string, IUniformWidget> m_widgets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ShaderUniform> m_uniforms = new(StringComparer.Ordinal);
    private string m_shaderName = string.Empty;
    private float m_nextY;

    public event Action<ShaderUniform, object> UniformChanged;

    /// <summary>Height (DPI pixels) the rows currently occupy, for the host to size the panel.</summary>
    public float ContentHeight => m_nextY + 6f;

    public UniformInspectorPanel()
    {
        UseRenderTarget = false;

        m_contentArea = new GUIBase { UseRenderTarget = false };

        m_scrollPanel = new ScrollPanel { ScrollPanelFlags = eScrollPanelFlags.VerticalScroll };
        WidgetLayout.Stretch(m_scrollPanel, 0f, 0f, 0f, 0f);
        m_scrollPanel.AddChildGadget(m_contentArea, -1);

        AddChildGadget(m_scrollPanel, -1);
    }

    public void Populate(string shaderName, IEnumerable<ShaderUniform> uniforms)
    {
        m_shaderName = shaderName ?? string.Empty;
        Clear();

        m_nextY = 4f;

        foreach (ShaderUniform uniform in uniforms)
        {
            IUniformWidget widget = UniformWidgetFactory.Create(uniform);
            if (widget == null)
            {
                continue;
            }

            widget.ValueChanged += OnWidgetChanged;
            m_widgets[uniform.Name] = widget;
            m_uniforms[uniform.Name] = uniform;

            if (UniformValueStore.TryGet(m_shaderName, uniform.Name, out object stored))
            {
                widget.SetValue(stored);
                UniformChanged?.Invoke(uniform, stored);
            }

            m_contentArea.AddChildGadget(BuildRow(uniform, widget), -1);
        }

        m_contentArea.Height = GUIMeasurement.DpiPixels(m_nextY + 6f);
        RequireRender = true;
    }

    public void SetValue(string name, object value)
    {
        if (m_widgets.TryGetValue(name, out IUniformWidget widget))
        {
            widget.SetValue(value);
        }
    }

    private GUIBase BuildRow(ShaderUniform uniform, IUniformWidget widget)
    {
        var row = new GUIBase { UseRenderTarget = false };
        row.Left = GUIMeasurement.DpiPixels(4f);
        row.Top = GUIMeasurement.DpiPixels(m_nextY);
        row.Right = GUIMeasurement.DpiPixels(4f);
        row.Height = GUIMeasurement.DpiPixels(RowHeight);

        m_nextY += RowHeight + 2f;

        var label = new Label(uniform.Name)
        {
            AutoSize = false,
            AutoEllipsis = true,
            HAlignment = eFontAlign.hAlignLeft,
            VAlignment = eFontAlign.vAlignCentre
        };
        WidgetLayout.Fixed(label, 0f, 2f, LabelWidth, RowHeight - 6f);

        GUIBase root = widget.RootGadget;
        root.Left = GUIMeasurement.DpiPixels(LabelWidth + 4f);
        root.Top = GUIMeasurement.DpiPixels(0f);
        root.Right = GUIMeasurement.DpiPixels(0f);
        root.Height = GUIMeasurement.DpiPixels(RowHeight);

        row.AddChildGadget(label, -1);
        row.AddChildGadget(root, -1);

        return row;
    }

    private void OnWidgetChanged(string name, object value)
    {
        UniformValueStore.Set(m_shaderName, name, value);

        if (m_uniforms.TryGetValue(name, out ShaderUniform uniform))
        {
            UniformChanged?.Invoke(uniform, value);
        }
    }

    private void Clear()
    {
        foreach (KeyValuePair<string, IUniformWidget> kv in m_widgets)
        {
            kv.Value.ValueChanged -= OnWidgetChanged;
            kv.Value.Dispose();
        }
        m_widgets.Clear();
        m_uniforms.Clear();

        foreach (GUIBase child in new List<GUIBase>(m_contentArea.ChildGadgets))
        {
            m_contentArea.RemoveGadget(child);
            child.Destroy();
        }
    }

    public override void Destroy()
    {
        Clear();
        base.Destroy();
    }
}
