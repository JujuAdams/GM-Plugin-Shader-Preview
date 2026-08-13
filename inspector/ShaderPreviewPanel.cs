using System;
using DamirLut.ShaderPreview.Renderers;
using YoYoStudio.Core.Utils;
using YoYoStudio.GUI;
using YoYoStudio.GUI.Gadgets;
using YoYoStudio.Graphics;

namespace DamirLut.ShaderPreview.Inspector;

/// <summary>
/// Canvas surface hosted inside the shader inspector preview. Draws the
/// checkered/alpha frame texture (same look as the sprite preview) and, when a
/// renderer is attached, syncs its output into a GPU texture every frame:
///   renderer.ReadFrame(byte[]) → Texture.UpdateRegion → Scene.DrawTexturedQuad
/// </summary>
public sealed class ShaderPreviewPanel : GUIBase
{
    private const int DefaultRenderSize = 256;

    private bool m_disposed;
    private IShaderRender m_renderer;
    private TextureRef m_texRef;
    private byte[] m_frameBytes;
    private double m_totalTime;

    public ShaderPreviewPanel()
    {
        UseRenderTarget = false;
        StyleName = "inspector_preview_gadget_checkbg";
        OnRender.DoEveryTime(new RenderCallback(Render));
    }

    public void SetRenderer(IShaderRender renderer)
    {
        if (ReferenceEquals(renderer, m_renderer))
        {
            return;
        }

        ReleaseRenderer();

        m_renderer = renderer;
        if (m_renderer == null)
        {
            return;
        }

        int w = m_renderer.Width;
        int h = m_renderer.Height;
        if (w <= 0 || h <= 0)
        {
            w = DefaultRenderSize;
            h = DefaultRenderSize;
            m_renderer.Resize(w, h);
        }

        m_texRef = TextureManager.Create(new ImageRef(w, h, false));
        m_frameBytes = new byte[w * h * 4];
        m_totalTime = 0.0;

        utils.Logger.Info($"ShaderPreviewPanel texture slot created {w}x{h}, texRef={(m_texRef != null ? "OK" : "null")}.");
        RequireRender = true;
    }

    private void Render(TimeSpan _deltaTime, rect _contentArea)
    {
        if (m_disposed)
        {
            return;
        }

        // Checkerboard / alpha background from the style frame.
        if (Frame.FrameTexture != null)
        {
            Scene.DrawTexturedQuadRegion(Frame.FrameTexture, _contentArea,
                new rect(Layout.ClipOffsetX, Layout.ClipOffsetY,
                    _contentArea.w / Layout.ClipScale,
                    _contentArea.h / Layout.ClipScale, _UseSize: true));
        }

        if (m_renderer == null || m_texRef == null || m_frameBytes == null)
        {
            return;
        }

        m_totalTime += _deltaTime.TotalSeconds;

        try
        {
            if (m_renderer.ReadFrame(m_frameBytes, m_totalTime))
            {
                Texture texture = m_texRef.ActualTexture;
                if (texture != null)
                {
                    texture.UpdateRegion(0, 0, m_renderer.Width, m_renderer.Height, m_frameBytes);
                }
            }

            Scene.DrawTexturedQuadRegion(m_texRef, _contentArea, m_texRef.WholeAreaRect);
        }
        catch (Exception ex)
        {
            utils.Logger.Info("ShaderPreviewPanel render exception: " + ex.Message);
        }
    }

    private void ReleaseRenderer()
    {
        if (m_texRef != null)
        {
            m_texRef.Dispose();
            m_texRef = null;
        }
        m_frameBytes = null;

        if (m_renderer != null)
        {
            m_renderer.Dispose();
            m_renderer = null;
        }
    }

    public override void Destroy()
    {
        m_disposed = true;
        ReleaseRenderer();
        base.Destroy();
    }
}
