using System;
using DamirLut.ShaderPreview.Renderers;
using YoYoStudio.GUI;
using YoYoStudio.GUI.Gadgets;
using YoYoStudio.GUI.Gadgets.Resources;
using YoYoStudio.Graphics;
using YoYoStudio.Resources;

namespace DamirLut.ShaderPreview.Inspector.Widgets;

/// <summary>
/// Texture sampler editor backed by a sprite resource button. On selection the
/// widget resolves the sprite's <see cref="TextureRef"/> and emits it; the
/// renderer uploads its pixels into the preview context.
/// </summary>
internal sealed class SamplerWidget : UniformWidgetBase
{
    private readonly ResourceButton m_button;
    private ResourceBase m_selected;

    public SamplerWidget(ShaderUniform uniform) : base(uniform)
    {
        m_button = new ResourceButton
        {
            ResourceTypeName = "GMSprite",
            HasDefault = true,
            AllowCreate = false,
            AllowDrag = true
        };
        m_button.SelectResourceDelegate = OnResourceSelected;

        var container = new GUIBase { UseRenderTarget = false };
        container.Height = GUIMeasurement.DpiPixels(26f);

        WidgetLayout.Stretch(m_button, 0f, 2f, 0f, 2f);
        container.AddChildGadget(m_button, -1);

        RootGadget = container;
    }

    private void OnResourceSelected(ResourceBase resource)
    {
        m_selected = resource;
        m_button.Label = resource?.name ?? string.Empty;
        NotifyChanged(resource);
    }

    internal static TextureRef TryGetTexture(ResourceBase resource)
    {
        if (!(resource is GMSprite sprite))
        {
            return null;
        }
        try
        {
            GMSpriteFrame frame = sprite.GetFrameAtHead(0f);
            GMSpriteImage image = frame?.GetCompositeImage();
            return image?.GetTexture() as TextureRef;
        }
        catch
        {
            return null;
        }
    }

    public override object GetValue()
    {
        return m_selected;
    }

    public override void SetValue(object value)
    {
        if (value is ResourceBase res)
        {
            m_selected = res;
            m_button.Label = res.name ?? string.Empty;
        }
    }
}
