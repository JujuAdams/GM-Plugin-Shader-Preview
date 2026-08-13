using System;
using SDL2;

namespace DamirLut.ShaderPreview.Renderers.GL;

/// <summary>
/// A self-contained, hidden OpenGL context created through SDL2 (the same native
/// SDL2.dll that FNA3D already loads). Independent of the IDE's renderer backend
/// and of the IDE's own GL context. <see cref="MakeCurrent"/> and
/// <see cref="ReleaseCurrent"/> must be balanced around render work.
/// </summary>
internal sealed class OffscreenGLContext : IDisposable
{
    private static bool s_videoInitAttempted;
    private static bool s_videoInit;

    private IntPtr m_window;
    private IntPtr m_context;
    private bool m_disposed;

    private static bool EnsureVideoInit()
    {
        if (s_videoInitAttempted)
        {
            return s_videoInit;
        }
        s_videoInitAttempted = true;

        try
        {
            s_videoInit = SDL.SDL_WasInit(SDL.SDL_INIT_VIDEO) != 0 || SDL.SDL_Init(SDL.SDL_INIT_VIDEO) == 0;
            if (!s_videoInit)
            {
                utils.Logger.Info("OffscreenGLContext: SDL_Init(VIDEO) failed: " + SDL.SDL_GetError());
            }
        }
        catch (Exception ex)
        {
            s_videoInit = false;
            utils.Logger.Info("OffscreenGLContext: SDL_Init error: " + ex);
        }

        return s_videoInit;
    }

    public bool EnsureCreated()
    {
        if (m_context != IntPtr.Zero)
        {
            return true;
        }

        if (!EnsureVideoInit())
        {
            return false;
        }

        SDL.SDL_GL_SetAttribute(SDL.SDL_GLattr.SDL_GL_CONTEXT_MAJOR_VERSION, 3);
        SDL.SDL_GL_SetAttribute(SDL.SDL_GLattr.SDL_GL_CONTEXT_MINOR_VERSION, 3);
        SDL.SDL_GL_SetAttribute(SDL.SDL_GLattr.SDL_GL_CONTEXT_PROFILE_MASK,
            SDL.SDL_GLprofile.SDL_GL_CONTEXT_PROFILE_CORE);

        m_window = SDL.SDL_CreateWindow("ShaderPreview", 0, 0, 1, 1,
            SDL.SDL_WindowFlags.SDL_WINDOW_OPENGL | SDL.SDL_WindowFlags.SDL_WINDOW_HIDDEN);
        if (m_window == IntPtr.Zero)
        {
            utils.Logger.Info("OffscreenGLContext: SDL_CreateWindow failed: " + SDL.SDL_GetError());
            return false;
        }

        m_context = SDL.SDL_GL_CreateContext(m_window);
        if (m_context == IntPtr.Zero)
        {
            utils.Logger.Info("OffscreenGLContext: SDL_GL_CreateContext failed: " + SDL.SDL_GetError());
            return false;
        }

        return true;
    }

    public bool MakeCurrent()
    {
        return EnsureCreated() && SDL.SDL_GL_MakeCurrent(m_window, m_context) == 0;
    }

    public void ReleaseCurrent()
    {
        if (m_context != IntPtr.Zero && SDL.SDL_GL_GetCurrentContext() == m_context)
        {
            SDL.SDL_GL_MakeCurrent(m_window, IntPtr.Zero);
        }
    }

    public void Dispose()
    {
        if (m_disposed)
        {
            return;
        }
        m_disposed = true;

        ReleaseCurrent();
        if (m_context != IntPtr.Zero)
        {
            SDL.SDL_GL_DeleteContext(m_context);
            m_context = IntPtr.Zero;
        }
        if (m_window != IntPtr.Zero)
        {
            SDL.SDL_DestroyWindow(m_window);
            m_window = IntPtr.Zero;
        }
    }
}
