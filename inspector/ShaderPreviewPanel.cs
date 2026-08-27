using System;
using System.Collections.Generic;
using DamirLut.ShaderPreview.Renderers;
using YoYoStudio;
using YoYoStudio.Core.Utils;
using YoYoStudio.GUI;
using YoYoStudio.GUI.Gadgets;
using YoYoStudio.Graphics;
using YoYoStudio.Resources;

namespace DamirLut.ShaderPreview.Inspector;

/// <summary>
/// Canvas surface hosted inside the shader inspector preview. Draws the
/// checkered/alpha frame texture (same look as the sprite preview) and, when a
/// renderer is attached, syncs its output into a GPU texture every frame:
///   renderer.ReadFrame(byte[]) → Texture.UpdateRegion → Scene.DrawTexturedQuad
/// The frame is rendered at the panel's native resolution (matching the aspect
/// of the assigned gm_BaseTexture sprite when there is one) and drawn
/// proportionally, with mouse-wheel zoom and drag-to-pan.
/// </summary>
public sealed class ShaderPreviewPanel : GUIBase
{
    private const int DefaultRenderSize = 256;
    private const int MinRenderSize = 16;
    private const int MaxRenderSize = 2048;
    private const float MinZoom = 0.25f;
    private const float MaxZoom = 32f;
    private const float WheelZoomFactor = 1.2f;

    private bool m_disposed;
    private IShaderRender m_renderer;
    private TextureRef m_texRef;
    private byte[] m_frameBytes;
    private double m_totalTime;

    private int m_renderWidth;
    private int m_renderHeight;
    private float m_lastContentW;
    private float m_lastContentH;

    private int m_baseTexW;
    private int m_baseTexH;

    private float m_zoom = 1f;
    private float m_panX;
    private float m_panY;
    private bool m_panning;
    private float m_lastMouseX;
    private float m_lastMouseY;

    private readonly Dictionary<string, TextureRef> m_samplerSources = new(StringComparer.Ordinal);
    private readonly HashSet<string> m_dirtySamplers = new(StringComparer.Ordinal);

    private GMSprite m_baseSprite;
    private int m_displayFrame;
    private float m_animHead;
    private bool m_playing;
    private bool m_frameUploadPending;
    private SpritePlaybackControls m_playbackControls;
    private SystemWeakEventRegistration<ProcessEvent> m_registration_PlaybackTick;

    public ShaderPreviewPanel()
    {
        UseRenderTarget = false;
        StyleName = "inspector_preview_gadget_checkbg";
        OnRender.DoEveryTime(new RenderCallback(Render));
        OnMouseWheel.DoEveryTime(HandleMouseWheel);
        OnMouseDown.DoEveryTime(HandleMouseDown);
        OnMouseMove.DoEveryTime(HandleMouseMove);
        OnMouseUp.DoEveryTime(HandleMouseUp);
        OnMouseLeftDoubleClick.DoEveryTime(HandleDoubleClick);
        OnMagnify.DoEveryTime(HandleMagnify);

        // Frame navigation/animation toolbar, same layout as the sprite
        // inspector preview. Anchored top-right by the layout itself.
        m_playbackControls = new SpritePlaybackControls();
        m_playbackControls.StepRequested += AdvanceFrame;
        m_playbackControls.PlayToggled += TogglePlayback;
        m_playbackControls.AttachTo(this);
        m_playbackControls.SetEnabled(false);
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

        m_renderWidth = w;
        m_renderHeight = h;
        RecreateTargetTexture();

        UpdateBaseTextureSize();
        ResetView();

        foreach (string name in m_samplerSources.Keys)
        {
            m_dirtySamplers.Add(name);
        }

        utils.Logger.Info($"ShaderPreviewPanel texture slot created {w}x{h}, texRef={(m_texRef != null ? "OK" : "null")}.");
        RequireRender = true;
    }

    public void SetSamplerTexture(string name, TextureRef texture)
    {
        if (texture == null)
        {
            return;
        }
        m_samplerSources[name] = texture;
        m_dirtySamplers.Add(name);

        if (name == "gm_BaseTexture")
        {
            UpdateBaseTextureSize();
            ResetView();
        }

        RequireRender = true;
    }

    /// <summary>
    /// Sets the sprite currently feeding gm_BaseTexture. Its frames drive the
    /// playback toolbar: stepping switches the uploaded frame, the play button
    /// animates through them at the sprite's sequence speed (same behaviour as
    /// the sprite inspector preview).
    /// </summary>
    public void SetBaseSprite(GMSprite sprite)
    {
        if (ReferenceEquals(sprite, m_baseSprite))
        {
            return;
        }

        if (m_playing)
        {
            TogglePlayback();
        }
        m_baseSprite = sprite;
        m_displayFrame = 0;
        m_animHead = 0f;
        m_playbackControls.SetEnabled(FrameCount > 1);
        m_playbackControls.SetFrame(0);
    }

    private int FrameCount
    {
        get
        {
            var frames = m_baseSprite?.frames;
            return frames != null ? frames.Count : 0;
        }
    }

    private void AdvanceFrame(int step)
    {
        int count = FrameCount;
        if (m_playing || count == 0)
        {
            return;
        }

        m_displayFrame = (m_displayFrame + step + count) % count;
        ApplyBaseFrame();
    }

    private void TogglePlayback()
    {
        if (!m_playing)
        {
            m_playing = true;
            m_playbackControls.SetPlaying(true);
            m_registration_PlaybackTick = WindowManager.OnProcess.DoEveryTime(PlaybackTick);
        }
        else
        {
            m_playing = false;
            m_playbackControls.SetPlaying(false);
            m_animHead = 0f;
            m_displayFrame = 0;
            m_registration_PlaybackTick?.Remove();
            m_registration_PlaybackTick = null;
            ApplyBaseFrame();
        }
    }

    private void PlaybackTick(TimeSpan delta)
    {
        int count = FrameCount;
        if (count <= 1)
        {
            return;
        }

        float speed = m_baseSprite.sequence?.actualSpeed ?? 0f;
        if (speed <= 0f)
        {
            speed = 15f;
        }

        m_animHead += (float)delta.TotalSeconds * speed;
        if (m_animHead >= count)
        {
            m_animHead -= count * (float)Math.Floor(m_animHead / count);
        }

        int frame = (int)m_animHead % count;
        if (frame != m_displayFrame)
        {
            m_displayFrame = frame;
            ApplyBaseFrame();
        }
    }

    /// <summary>Uploads the selected frame of the base sprite as gm_BaseTexture.
    /// Frame textures load asynchronously, so while the frame is not ready the
    /// request stays pending and is retried on every render tick.</summary>
    private void ApplyBaseFrame()
    {
        m_playbackControls.SetFrame(m_displayFrame);

        GMSpriteFrame frame = null;
        try
        {
            var frames = m_baseSprite?.frames;
            if (frames != null && m_displayFrame >= 0 && m_displayFrame < frames.Count)
            {
                frame = frames[m_displayFrame];
            }
        }
        catch
        {
            frame = null;
        }

        if (frame == null)
        {
            m_frameUploadPending = false;
            return;
        }

        TextureRef texture = null;
        try
        {
            frame.EnsureLoaded();
            texture = frame.GetCompositeImage()?.GetTexture() as TextureRef;
        }
        catch
        {
            texture = null;
        }

        if (texture == null)
        {
            m_frameUploadPending = true;
            return;
        }

        m_frameUploadPending = false;
        utils.Logger.Info($"ShaderPreviewPanel base frame {m_displayFrame + 1}/{FrameCount} applied.");
        SetSamplerTexture("gm_BaseTexture", texture);
    }

    /// <summary>
    /// The gm_BaseTexture sprite drives the preview's aspect ratio (GameMaker
    /// runs the shader on the drawn sprite's surface), so remember its size.
    /// </summary>
    private void UpdateBaseTextureSize()
    {
        int w = 0;
        int h = 0;
        if (m_samplerSources.TryGetValue("gm_BaseTexture", out TextureRef texRef) && texRef != null)
        {
            Texture tex = texRef.GetActualTexture();
            if (tex != null)
            {
                w = tex.width;
                h = tex.height;
            }
        }
        m_baseTexW = w;
        m_baseTexH = h;
    }

    private void ResetView()
    {
        m_zoom = 1f;
        m_panX = 0f;
        m_panY = 0f;
        RequireRender = true;
    }

    private void FlushSamplers()
    {
        if (m_renderer == null || m_dirtySamplers.Count == 0)
        {
            return;
        }

        List<string> uploaded = null;
        foreach (string name in m_dirtySamplers)
        {
            if (!m_samplerSources.TryGetValue(name, out TextureRef texRef) || texRef == null)
            {
                continue;
            }

            Texture tex = texRef.GetActualTexture();
            if (tex == null || !tex.IsLoaded || tex.width <= 0 || tex.height <= 0)
            {
                // Frame textures load asynchronously; keep the flag set so the
                // next render tick retries once the texture is ready.
                continue;
            }

            try
            {
                byte[] rgba = GetTextureRgba(texRef, tex.width, tex.height);
                if (rgba == null || rgba.Length == 0)
                {
                    continue;
                }

                m_renderer.SetSamplerTexture(name, rgba, tex.width, tex.height);
                (uploaded ??= new List<string>()).Add(name);
            }
            catch (Exception ex)
            {
                utils.Logger.Info("ShaderPreviewPanel sampler upload failed: " + ex.Message);
            }
        }

        if (uploaded != null)
        {
            foreach (string name in uploaded)
            {
                m_dirtySamplers.Remove(name);
            }
        }
    }

    /// <summary>
    /// Reads a texture's pixels preserving alpha. Both the sprite's CPU-side
    /// <see cref="ImageRef"/> and the GPU readback store pixels as
    /// 0xAABBGGRR (R in the low byte), so they are converted with the same
    /// BgraToRgba. The GPU fallback draws into a transparent scratch render
    /// target so transparent pixels stay transparent.
    /// </summary>
    private static byte[] GetTextureRgba(TextureRef texRef, int w, int h)
    {
        Texture tex = texRef?.ActualTexture;
        if (tex == null || w <= 0 || h <= 0)
        {
            return null;
        }

        ImageRef img = tex.ImageRef;
        if (img != null && img.IsLoaded && img.Raw != null &&
            img.width == w && img.height == h && img.Raw.Length >= w * h &&
            !IsAllZero(img.Raw, w * h))
        {
            return BgraToRgba(img.Raw, w * h);
        }

        uint[] pixels = tex.IsRenderTarget
            ? tex.GetPixelsToArray()
            : ReadPixelsFromScratchTarget(texRef, w, h);

        if (pixels == null || pixels.Length < w * h)
        {
            return null;
        }

        return BgraToRgba(pixels, w * h);
    }

    private static bool IsAllZero(uint[] data, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (data[i] != 0)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Draws a (non-render-target) texture into a temporary render target so its
    /// pixels can be read back with <see cref="Texture.GetPixelsToArray"/>. The
    /// target is cleared to transparent first so the source's alpha is preserved.
    /// </summary>
    private static uint[] ReadPixelsFromScratchTarget(TextureRef source, int w, int h)
    {
        TextureRef rt = null;
        try
        {
            rt = TextureManager.CreateRenderTarget(new ImageRef(w, h));
            rt.ActualTexture?.ClearRegion(new irect(0, 0, w, h), new Colour(0f, 0f, 0f, 0f));
            Scene.PushRenderTarget(rt, false);
            Scene.DrawTexturedQuadRegion(source, new rect(0f, 0f, w, h, true), source.WholeAreaRect);
            Scene.PopRenderTarget();
            return rt.ActualTexture?.GetPixelsToArray();
        }
        catch
        {
            return null;
        }
        finally
        {
            rt?.Dispose();
        }
    }

    /// <summary>Converts 0xAABBGGRR (R in the low byte) pixels to RGBA bytes.</summary>
    private static byte[] BgraToRgba(uint[] bgra, int count)
    {
        byte[] rgba = new byte[count * 4];
        for (int i = 0; i < count; i++)
        {
            uint c = bgra[i];
            rgba[i * 4] = (byte)(c & 0xFF);
            rgba[i * 4 + 1] = (byte)((c >> 8) & 0xFF);
            rgba[i * 4 + 2] = (byte)((c >> 16) & 0xFF);
            rgba[i * 4 + 3] = (byte)((c >> 24) & 0xFF);
        }
        return rgba;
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

        m_lastContentW = _contentArea.w;
        m_lastContentH = _contentArea.h;
        ReconcileRenderSize((int)_contentArea.w, (int)_contentArea.h);

        if (m_renderer == null || m_texRef == null || m_frameBytes == null)
        {
            return;
        }

        m_totalTime += _deltaTime.TotalSeconds;

        try
        {
            if (m_frameUploadPending)
            {
                ApplyBaseFrame();
            }
            FlushSamplers();

            bool gotFrame = m_renderer.ReadFrame(m_frameBytes, m_totalTime);
            if (gotFrame)
            {
                Texture texture = m_texRef.ActualTexture;
                if (texture != null)
                {
                    texture.UpdateRegion(0, 0, m_renderer.Width, m_renderer.Height, m_frameBytes);
                }
            }

            DrawPreview(_contentArea);
        }
        catch (Exception ex)
        {
            utils.Logger.Info("ShaderPreviewPanel render exception: " + ex.Message);
        }
    }

    /// <summary>Keeps the offscreen renderer at the panel's native resolution, matching the base texture aspect when one is assigned.</summary>
    private void ReconcileRenderSize(int contentW, int contentH)
    {
        if (contentW <= 0 || contentH <= 0)
        {
            return;
        }

        ComputeRenderSize(contentW, contentH, out int w, out int h);
        if (w == m_renderWidth && h == m_renderHeight)
        {
            return;
        }

        m_renderWidth = w;
        m_renderHeight = h;
        if (m_renderer != null)
        {
            m_renderer.Resize(w, h);
        }
        RecreateTargetTexture();
    }

    private void ComputeRenderSize(int contentW, int contentH, out int w, out int h)
    {
        float scale = Layout.ClipScale > 0f ? Layout.ClipScale : 1f;
        int maxW = (int)Math.Round(contentW * scale);
        int maxH = (int)Math.Round(contentH * scale);
        maxW = Math.Min(Math.Max(maxW, MinRenderSize), MaxRenderSize);
        maxH = Math.Min(Math.Max(maxH, MinRenderSize), MaxRenderSize);

        float aspect = (m_baseTexW > 0 && m_baseTexH > 0)
            ? (float)m_baseTexW / m_baseTexH
            : (float)contentW / contentH;

        if (aspect >= (float)maxW / maxH)
        {
            w = maxW;
            h = (int)Math.Round(maxW / aspect);
        }
        else
        {
            h = maxH;
            w = (int)Math.Round(maxH * aspect);
        }

        w = Math.Max(w, MinRenderSize);
        h = Math.Max(h, MinRenderSize);
    }

    private void RecreateTargetTexture()
    {
        if (m_texRef != null)
        {
            m_texRef.Dispose();
            m_texRef = null;
        }

        if (m_renderWidth <= 0 || m_renderHeight <= 0)
        {
            return;
        }

        m_texRef = TextureManager.Create(new ImageRef(m_renderWidth, m_renderHeight, false));
        m_frameBytes = new byte[m_renderWidth * m_renderHeight * 4];
        m_totalTime = 0.0;
        RequireRender = true;
    }

    /// <summary>Draws the rendered frame proportionally, clipped to the content area and transformed by zoom/pan.</summary>
    private void DrawPreview(rect area)
    {
        if (m_texRef == null || m_renderWidth <= 0 || m_renderHeight <= 0)
        {
            return;
        }

        float cw = area.w;
        float ch = area.h;
        if (cw <= 0f || ch <= 0f)
        {
            return;
        }

        float renderAspect = (float)m_renderWidth / m_renderHeight;
        float fitW = renderAspect >= cw / ch ? cw : ch * renderAspect;
        float fitH = renderAspect >= cw / ch ? cw / renderAspect : ch;

        float fullW = fitW * m_zoom;
        float fullH = fitH * m_zoom;
        float left = cw / 2f + m_panX - fullW / 2f;
        float top = ch / 2f + m_panY - fullH / 2f;
        float right = left + fullW;
        float bottom = top + fullH;

        float x0 = Math.Max(left, 0f);
        float x1 = Math.Min(right, cw);
        float y0 = Math.Max(top, 0f);
        float y1 = Math.Min(bottom, ch);
        if (x1 <= x0 || y1 <= y0)
        {
            return;
        }

        float u0 = (x0 - left) / fullW;
        float u1 = (x1 - left) / fullW;
        float v0 = (y0 - top) / fullH;
        float v1 = (y1 - top) / fullH;

        // DrawTexturedQuadRegion expects the texture region in texture pixels,
        // not normalized coordinates, otherwise the visible sliver collapses to
        // ~1 texel and the preview looks like a solid colour.
        float regionX = u0 * m_texRef.width;
        float regionY = v0 * m_texRef.height;
        float regionW = (u1 - u0) * m_texRef.width;
        float regionH = (v1 - v0) * m_texRef.height;

        Scene.DrawTexturedQuadRegion(m_texRef,
            new rect(area.x + x0, area.y + y0, x1 - x0, y1 - y0, true),
            new rect(regionX, regionY, regionW, regionH, true));
    }

    private bool HandleMouseWheel(float _wheelDelta, float _wheelValue, float _wheelDeltaX, float _wheelValueX, eMouseButtons _buttons)
    {
        if (m_texRef == null || Math.Abs(_wheelDelta) < 0.0001f)
        {
            return false;
        }

        ZoomAt(m_lastMouseX, m_lastMouseY, _wheelDelta > 0f ? WheelZoomFactor : 1f / WheelZoomFactor);
        return true;
    }

    private bool HandleMagnify(float _mousex, float _mousey, float _magnification, eMouseButtons _buttons)
    {
        if (m_texRef == null || Math.Abs(_magnification) < 0.0001f)
        {
            return false;
        }
        ZoomAt(_mousex, _mousey, 1f + _magnification);
        return true;
    }

    private void HandleMouseDown(float _mousex, float _mousey, eMouseButtons _buttons)
    {
        if ((_buttons & eMouseButtons.Left) != 0)
        {
            m_panning = true;
            m_lastMouseX = _mousex;
            m_lastMouseY = _mousey;
        }
    }

    private void HandleMouseMove(float _mousex, float _mousey, eMouseButtons _buttons)
    {
        if (m_panning)
        {
            m_panX += _mousex - m_lastMouseX;
            m_panY += _mousey - m_lastMouseY;
            ClampPan();
            RequireRender = true;
        }

        m_lastMouseX = _mousex;
        m_lastMouseY = _mousey;
    }

    private void HandleMouseUp(float _mousex, float _mousey, eMouseButtons _buttons)
    {
        m_panning = false;
    }

    private void HandleDoubleClick(float _mousex, float _mousey, eMouseButtons _buttons)
    {
        ResetView();
    }

    private void ZoomAt(float mouseX, float mouseY, float factor)
    {
        if (m_texRef == null || m_renderWidth <= 0 || m_renderHeight <= 0)
        {
            return;
        }

        float newZoom = Math.Max(MinZoom, Math.Min(MaxZoom, m_zoom * factor));
        if (Math.Abs(newZoom - m_zoom) < 0.0001f)
        {
            return;
        }

        if (m_lastContentW > 0f && m_lastContentH > 0f)
        {
            float cw = m_lastContentW;
            float ch = m_lastContentH;
            float renderAspect = (float)m_renderWidth / m_renderHeight;
            float fitW = renderAspect >= cw / ch ? cw : ch * renderAspect;
            float fitH = renderAspect >= cw / ch ? cw / renderAspect : ch;

            float fullW0 = fitW * m_zoom;
            float fullH0 = fitH * m_zoom;
            float tu = (mouseX - (cw / 2f + m_panX)) / fullW0 + 0.5f;
            float tv = (mouseY - (ch / 2f + m_panY)) / fullH0 + 0.5f;

            m_zoom = newZoom;

            float fullW1 = fitW * m_zoom;
            float fullH1 = fitH * m_zoom;
            m_panX = mouseX - cw / 2f - (tu - 0.5f) * fullW1;
            m_panY = mouseY - ch / 2f - (tv - 0.5f) * fullH1;
        }
        else
        {
            m_zoom = newZoom;
        }

        ClampPan();
        RequireRender = true;
    }

    private void ClampPan()
    {
        if (m_lastContentW <= 0f || m_lastContentH <= 0f || m_renderWidth <= 0 || m_renderHeight <= 0)
        {
            return;
        }

        float cw = m_lastContentW;
        float ch = m_lastContentH;
        float renderAspect = (float)m_renderWidth / m_renderHeight;
        float fitW = renderAspect >= cw / ch ? cw : ch * renderAspect;
        float fitH = renderAspect >= cw / ch ? cw / renderAspect : ch;
        float fullW = fitW * m_zoom;
        float fullH = fitH * m_zoom;

        float maxX = Math.Max(0f, (fullW + cw) / 2f - 1f);
        float maxY = Math.Max(0f, (fullH + ch) / 2f - 1f);
        m_panX = Math.Max(-maxX, Math.Min(maxX, m_panX));
        m_panY = Math.Max(-maxY, Math.Min(maxY, m_panY));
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
        m_registration_PlaybackTick?.Remove();
        m_registration_PlaybackTick = null;
        ReleaseRenderer();
        base.Destroy();
    }
}
