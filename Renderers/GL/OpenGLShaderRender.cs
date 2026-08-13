using System;
using System.Runtime.InteropServices;

namespace DamirLut.ShaderPreview.Renderers.GL;

/// <summary>
/// <see cref="IShaderRender"/> implementation backed by a self-contained,
/// offscreen OpenGL context. Compiles the shader source with a plain GLSL 330
/// program, renders it into an FBO and reads the pixels back as R,G,B,A bytes.
/// Never touches the IDE's GL context.
/// </summary>
public sealed class OpenGLShaderRender : IShaderRender
{
    private const int DefaultSize = 256;

    private readonly OffscreenGLContext m_context = new();

    private ShaderProgram m_program;
    private string m_pendingVertex;
    private string m_pendingFragment;
    private bool m_pendingCompile;
    private bool m_compileFailed;

    private int m_width = DefaultSize;
    private int m_height = DefaultSize;

    private uint m_fbo;
    private uint m_fboTexture;
    private bool m_fboReady;

    private uint m_baseTexture;
    private bool m_baseTextureReady;

    private bool m_disposed;

    public int Width => m_width;

    public int Height => m_height;

    public void SetSource(string vertexSource, string fragmentSource)
    {
        if (m_disposed)
        {
            return;
        }

        m_pendingVertex = vertexSource ?? string.Empty;
        m_pendingFragment = fragmentSource ?? string.Empty;
        m_pendingCompile = true;
        m_compileFailed = false;
        utils.Logger.Info("OpenGLShaderRender.SetSource: pending compile.");
    }

    public void Resize(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }
        if (width == m_width && height == m_height)
        {
            return;
        }

        m_width = width;
        m_height = height;
        m_fboReady = false;
    }

    public bool ReadFrame(byte[] argb, double timeSeconds)
    {
        if (m_disposed || argb == null || argb.Length < m_width * m_height * 4)
        {
            return false;
        }

        bool madeCurrent = false;
        try
        {
            if (!m_context.MakeCurrent())
            {
                return false;
            }
            madeCurrent = true;

            OpenGL.LoadFunctions();
            if (!OpenGL.IsAvailable)
            {
                utils.Logger.Info("OpenGLShaderRender: functions not available.");
                return false;
            }

            if (m_pendingCompile)
            {
                m_pendingCompile = false;
                CompilePending();
                if (m_compileFailed)
                {
                    return false;
                }
            }

            if (m_program == null)
            {
                return false;
            }

            EnsureFramebuffer();
            EnsureBaseTexture();

            OpenGL.glBindFramebuffer(OpenGL.GL_FRAMEBUFFER, m_fbo);
            OpenGL.glViewport(0, 0, m_width, m_height);
            OpenGL.glDisable(OpenGL.GL_SCISSOR_TEST);
            OpenGL.glDisable(OpenGL.GL_DEPTH_TEST);
            OpenGL.glDisable(OpenGL.GL_CULL_FACE);
            OpenGL.glEnable(OpenGL.GL_BLEND);
            OpenGL.glBlendFunc(OpenGL.GL_SRC_ALPHA, OpenGL.GL_ONE_MINUS_SRC_ALPHA);
            OpenGL.glClearColor(0f, 0f, 0f, 1f);
            OpenGL.glClear(OpenGL.GL_COLOR_BUFFER_BIT);

            m_program.SetMatrices(BuildPreviewMatrices(m_width, m_height));
            m_program.SetUniform1i("gm_LightingEnabled", 0);
            m_program.SetUniform1i("gm_VS_FogEnabled", 0);
            m_program.SetUniform1i("gm_PS_FogEnabled", 0);
            m_program.SetUniform1i("gm_AlphaTestEnabled", 0);
            m_program.SetUniform4f("gm_AmbientColour", 1f, 1f, 1f, 1f);
            m_program.SetUniform4f("gm_FogColour", 0f, 0f, 0f, 0f);
            m_program.SetUniform1f("u_time", (float)timeSeconds);

            if (m_program.HasUniform("gm_BaseTexture"))
            {
                OpenGL.glActiveTexture(OpenGL.GL_TEXTURE0);
                OpenGL.glBindTexture(OpenGL.GL_TEXTURE_2D, m_baseTexture);
                m_program.SetUniform1i("gm_BaseTexture", 0);
            }

            m_program.DrawQuad(0f, 0f, m_width, m_height, 0f, 0f, 1f, 1f);

            ReadPixels(argb);

            OpenGL.glBindFramebuffer(OpenGL.GL_FRAMEBUFFER, 0);
            return true;
        }
        catch (Exception ex)
        {
            utils.Logger.Info("OpenGLShaderRender.ReadFrame error: " + ex.Message);
            return false;
        }
        finally
        {
            if (madeCurrent)
            {
                m_context.ReleaseCurrent();
            }
        }
    }

    private void CompilePending()
    {
        try
        {
            m_program?.Dispose();
            m_program = null;

            string vs = ShaderSourceTranslator.TranslateVertex(m_pendingVertex);
            string fs = ShaderSourceTranslator.TranslateFragment(m_pendingFragment);

            m_program = ShaderProgram.Compile(vs, fs, "preview");
            m_compileFailed = false;
            utils.Logger.Output("Compiled preview shader (program " + m_program.Program + ").");
        }
        catch (Exception ex)
        {
            m_compileFailed = true;
            m_program = null;
            utils.Logger.Error("Shader compile failed:\n" + ex.Message);
        }
    }

    private void EnsureFramebuffer()
    {
        if (m_fboReady && m_fbo != 0)
        {
            return;
        }

        if (m_fbo == 0)
        {
            uint[] f = new uint[1];
            OpenGL.glGenFramebuffers(1, f);
            m_fbo = f[0];
        }
        if (m_fboTexture == 0)
        {
            uint[] t = new uint[1];
            OpenGL.glGenTextures(1, t);
            m_fboTexture = t[0];
        }

        OpenGL.glBindTexture(OpenGL.GL_TEXTURE_2D, m_fboTexture);
        OpenGL.glTexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA8, m_width, m_height, 0,
            OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
        OpenGL.glTexParameteri(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_NEAREST);
        OpenGL.glTexParameteri(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_NEAREST);

        OpenGL.glBindFramebuffer(OpenGL.GL_FRAMEBUFFER, m_fbo);
        OpenGL.glFramebufferTexture2D(OpenGL.GL_FRAMEBUFFER, OpenGL.GL_COLOR_ATTACHMENT0,
            OpenGL.GL_TEXTURE_2D, m_fboTexture, 0);

        int status = OpenGL.glCheckFramebufferStatus(OpenGL.GL_FRAMEBUFFER);
        m_fboReady = status == OpenGL.GL_FRAMEBUFFER_COMPLETE;
        if (!m_fboReady)
        {
            utils.Logger.Info("OpenGLShaderRender: FBO incomplete, status=" + status);
        }

        OpenGL.glBindFramebuffer(OpenGL.GL_FRAMEBUFFER, 0);
        OpenGL.glBindTexture(OpenGL.GL_TEXTURE_2D, 0);
    }

    private void EnsureBaseTexture()
    {
        if (m_baseTextureReady && m_baseTexture != 0)
        {
            return;
        }

        if (m_baseTexture == 0)
        {
            uint[] t = new uint[1];
            OpenGL.glGenTextures(1, t);
            m_baseTexture = t[0];
        }

        const int size = 8;
        byte[] pixels = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                byte v = (byte)(((x / 4) + (y / 4)) % 2 == 0 ? 255 : 200);
                int i = (y * size + x) * 4;
                pixels[i] = v;
                pixels[i + 1] = v;
                pixels[i + 2] = v;
                pixels[i + 3] = 255;
            }
        }

        IntPtr ptr = Marshal.AllocHGlobal(pixels.Length);
        try
        {
            Marshal.Copy(pixels, 0, ptr, pixels.Length);
            OpenGL.glBindTexture(OpenGL.GL_TEXTURE_2D, m_baseTexture);
            OpenGL.glTexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA8, size, size, 0,
                OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, ptr);
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }

        OpenGL.glTexParameteri(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
        OpenGL.glTexParameteri(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
        OpenGL.glBindTexture(OpenGL.GL_TEXTURE_2D, 0);

        m_baseTextureReady = true;
    }

    private void ReadPixels(byte[] argb)
    {
        int w = m_width;
        int h = m_height;
        int stride = w * 4;

        IntPtr buffer = Marshal.AllocHGlobal(stride * h);
        try
        {
            OpenGL.glReadPixels(0, 0, w, h, OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, buffer);
            for (int y = 0; y < h; y++)
            {
                long srcOffset = (long)(h - 1 - y) * stride;
                Marshal.Copy(IntPtr.Add(buffer, (int)srcOffset), argb, y * stride, stride);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static float[] BuildPreviewMatrices(int w, int h)
    {
        float sx = 2f / w;
        float sy = -2f / h;
        float tx = -1f;
        float ty = 1f;

        float[] ortho =
        {
            sx, 0f, 0f, 0f,
            0f, sy, 0f, 0f,
            0f, 0f, -1f, 0f,
            tx, ty, 0f, 1f
        };

        float[] identity =
        {
            1f, 0f, 0f, 0f,
            0f, 1f, 0f, 0f,
            0f, 0f, 1f, 0f,
            0f, 0f, 0f, 1f
        };

        float[] result = new float[80];
        Array.Copy(identity, 0, result, 0, 16);
        Array.Copy(ortho, 0, result, 16, 16);
        Array.Copy(identity, 0, result, 32, 16);
        Array.Copy(identity, 0, result, 48, 16);
        Array.Copy(ortho, 0, result, 64, 16);
        return result;
    }

    public void Dispose()
    {
        if (m_disposed)
        {
            return;
        }
        m_disposed = true;

        if (m_context.MakeCurrent())
        {
            m_program?.Dispose();
            m_program = null;

            if (m_fbo != 0)
            {
                OpenGL.glDeleteFramebuffers(1, new uint[] { m_fbo });
                m_fbo = 0;
            }
            if (m_fboTexture != 0)
            {
                OpenGL.glDeleteTextures(1, new uint[] { m_fboTexture });
                m_fboTexture = 0;
            }
            if (m_baseTexture != 0)
            {
                OpenGL.glDeleteTextures(1, new uint[] { m_baseTexture });
                m_baseTexture = 0;
            }
            m_context.ReleaseCurrent();
        }

        m_context.Dispose();
    }
}
