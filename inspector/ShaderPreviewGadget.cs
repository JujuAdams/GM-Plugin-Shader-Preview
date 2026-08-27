using DamirLut.ShaderPreview.Renderers;
using DamirLut.ShaderPreview.Renderers.GL;
using System;
using System.Collections.Generic;
using System.Linq;
using YoYoStudio.Core.Utils;
using YoYoStudio.Graphics;
using YoYoStudio.GUI;
using YoYoStudio.GUI.Gadgets;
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
    private const float PreviewHeight = 240f;
    private const float MaxUniformHeight = 300f;
    private const float DefaultUniformHeight = 180f;

    private static readonly List<ShaderPreviewGadget> s_liveGadgets = new();

    private readonly StackPanel m_stack;
    private readonly ShaderPreviewPanel m_previewPanel;
    private readonly UniformInspectorPanel m_uniformPanel;
    private IShaderRender m_renderer;
    private GMShader m_shader;

    public bool ReadOnly { get; set; }

    public ShaderPreviewGadget()
    {
        UseRenderTarget = false;

        m_previewPanel = new ShaderPreviewPanel
        {
            Height = GUIMeasurement.DpiPixels(PreviewHeight)
        };

        m_uniformPanel = new UniformInspectorPanel
        {
            Height = GUIMeasurement.DpiPixels(DefaultUniformHeight)
        };
        m_uniformPanel.UniformChanged += HandleUniformChanged;

        m_stack = new StackPanel
        {
            StackOrder = eStackOrder.TopToBottom,
            ResizeMode = eStackPanelResizeMode.None,
            Left = GUIMeasurement.DpiPixels(0f),
            Top = GUIMeasurement.DpiPixels(0f),
            Right = GUIMeasurement.DpiPixels(0f),
            Bottom = GUIMeasurement.DpiPixels(0f)
        };
        m_stack.AddChildGadget(m_previewPanel, -1);
        m_stack.AddChildGadget(m_uniformPanel, -1);

        Height = GUIMeasurement.DpiPixels(PreviewHeight + DefaultUniformHeight);

        AddChildGadget(m_stack, -1);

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
            PopulateUniformPanel(parsed);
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
            PopulateUniformPanel(parsed);
        }
        catch (Exception ex)
        {
            utils.Logger.Info("ShaderPreviewGadget failed to parse shader source: " + ex.Message);
            renderer.SetSource(string.Empty, string.Empty);
        }

        return renderer;
    }

    private void PopulateUniformPanel(ShaderParseResult parsed)
    {
        m_uniformPanel.Populate(m_shader?.name ?? string.Empty, parsed.Uniforms.Concat(parsed.Samples));
        UpdateUniformHeight();
    }

    private void UpdateUniformHeight()
    {
        float content = m_uniformPanel.ContentHeight;
        float height = Math.Min(content, MaxUniformHeight);
        m_uniformPanel.Height = GUIMeasurement.DpiPixels(height);
        Height = GUIMeasurement.DpiPixels(PreviewHeight + height);
        DirtyLayout();
    }

    private void HandleUniformChanged(ShaderUniform uniform, object value)
    {
        if (m_renderer == null)
        {
            return;
        }

        try
        {
            switch (uniform.Kind)
            {
                case ShaderUniformKind.Float:
                case ShaderUniformKind.Vec2:
                case ShaderUniformKind.Vec3:
                case ShaderUniformKind.Vec4:
                    if (value is float[] floats)
                    {
                        m_renderer.SetUniformFloat(uniform.Name, floats);
                    }
                    break;

                case ShaderUniformKind.Int:
                case ShaderUniformKind.IVec2:
                case ShaderUniformKind.IVec3:
                case ShaderUniformKind.IVec4:
                case ShaderUniformKind.Bool:
                case ShaderUniformKind.BVec2:
                case ShaderUniformKind.BVec3:
                case ShaderUniformKind.BVec4:
                    if (value is int[] ints)
                    {
                        m_renderer.SetUniformInt(uniform.Name, ints);
                    }
                    else if (value is bool b)
                    {
                        m_renderer.SetUniformInt(uniform.Name, new int[] { b ? 1 : 0 });
                    }
                    break;

                case ShaderUniformKind.Sampler2D:
                case ShaderUniformKind.SamplerCube:
                    if (value is ResourceBase resource)
                    {
                        TextureRef texture = Widgets.SamplerWidget.TryGetTexture(resource);
                        if (texture != null)
                        {
                            m_previewPanel.SetSamplerTexture(uniform.Name, texture);
                        }

                        if (uniform.Name == "gm_BaseTexture")
                        {
                            m_previewPanel.SetBaseSprite(resource as GMSprite);
                        }
                    }
                    break;
            }

            m_previewPanel.RequireRender = true;
        }
        catch (Exception ex)
        {
            utils.Logger.Info("ShaderPreviewGadget uniform update failed: " + ex.Message);
        }
    }

    public override void Destroy()
    {
        m_uniformPanel.UniformChanged -= HandleUniformChanged;
        s_liveGadgets.Remove(this);
        base.Destroy();
    }
}
