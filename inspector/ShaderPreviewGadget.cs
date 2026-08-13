using DamirLut.ShaderPreview.Renderers;
using DamirLut.ShaderPreview.Renderers.GL;
using System;
using System.Collections.Generic;
using YoYoStudio.Core.Utils;
using YoYoStudio.GUI;
using YoYoStudio.Inspector;
using YoYoStudio.Resources;

namespace DamirLut.ShaderPreview.Inspector;

/// <summary>
/// Preview gadget hosted in the shader inspector (the "Preview" section that
/// appears above the property list when a shader resource is selected).
/// Reads the shader's vertex/fragment source, picks an <see cref="IShaderRender"/>
/// implementation and feeds its frames to the <see cref="ShaderPreviewPanel"/>.
/// Live gadgets recompile their shader when the project is saved.
/// </summary>
public sealed class ShaderPreviewGadget : GUIBase, IInspectorPreviewGadget
{
    private const float PreviewHeight = 150f;

    private static readonly List<ShaderPreviewGadget> s_liveGadgets = new();

    private readonly ShaderPreviewPanel m_previewPanel;
    private IShaderRender m_renderer;
    private GMShader m_shader;

    public bool ReadOnly { get; set; }

    public ShaderPreviewGadget()
    {
        UseRenderTarget = false;

        Height = GUIMeasurement.DpiPixels(PreviewHeight);

        m_previewPanel = new ShaderPreviewPanel
        {
            Left = GUIMeasurement.DpiPixels(0f),
            Top = GUIMeasurement.DpiPixels(0f),
            Right = GUIMeasurement.DpiPixels(0f),
            Height = GUIMeasurement.DpiPixels(PreviewHeight)
        };

        AddChildGadget(m_previewPanel, -1);

        s_liveGadgets.Add(this);
        utils.Logger.Info("ShaderPreviewGadget created.");
    }

    /// <summary>Recompile the shader of every open preview (called on project save).</summary>
    public static void RecompileAll()
    {
        for (int i = s_liveGadgets.Count - 1; i >= 0; i--)
        {
            if (!s_liveGadgets[i].Destroyed)
            {
                s_liveGadgets[i].RecompileShader();
            }
            else
            {
                s_liveGadgets.RemoveAt(i);
            }
        }
    }

    private void RecompileShader()
    {
        if (m_shader == null || m_renderer == null)
        {
            return;
        }

        try
        {
            var parsed = GameMakerShaderParser.Parse(m_shader);
            utils.Logger.Info($"Recompiling on save: {parsed.Uniforms.Count} uniforms, {parsed.Samples.Count} samplers.");
            m_renderer.SetSource(parsed.VertexSource, parsed.FragmentSource);
        }
        catch (Exception ex)
        {
            utils.Logger.Info("Recompile on save failed: " + ex.Message);
        }
    }

    public void SetSource(object _sourceObject)
    {
        var shader = _sourceObject as GMShader;

        // SetPreviewTarget fires on every InspectorUpdateEvent tick with the same
        // resource, so only (re)create the renderer/texture when the shader changes.
        if (ReferenceEquals(shader, m_shader))
        {
            return;
        }

        m_shader = shader;
        utils.Logger.Info("ShaderPreviewGadget source changed: " + (shader?.name ?? "null"));

        m_previewPanel.SetRenderer(CreateRenderer());
        Inspectable = _sourceObject;
    }

    private IShaderRender CreateRenderer()
    {
        var renderer = new OpenGLShaderRender();
        m_renderer = renderer;

        if (m_shader == null)
        {
            renderer.SetSource(string.Empty, string.Empty);
            return renderer;
        }

        try
        {
            var parsed = GameMakerShaderParser.Parse(m_shader);
            utils.Logger.Info($"Parsed shader: {parsed.Uniforms.Count} uniforms, {parsed.Samples.Count} samplers.");
            renderer.SetSource(parsed.VertexSource, parsed.FragmentSource);
        }
        catch (Exception ex)
        {
            utils.Logger.Info("ShaderPreviewGadget failed to parse shader source: " + ex.Message);
            renderer.SetSource(string.Empty, string.Empty);
        }

        return renderer;
    }

    public override void Destroy()
    {
        s_liveGadgets.Remove(this);
        base.Destroy();
    }
}
