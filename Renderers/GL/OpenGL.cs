using System;
using System.Runtime.InteropServices;
using System.Text;
using SDL2;

namespace DamirLut.ShaderPreview.Renderers.GL;

/// <summary>
/// Minimal, self-contained OpenGL interop. Loads function pointers via
/// SDL_GL_GetProcAddress (with an opengl32.dll export fallback) and exposes
/// them as typed delegates. No dependency on the IDE's GL context.
/// </summary>
internal static class OpenGL
{
    private static IntPtr s_opengl32;

    public static bool IsContextCurrent => SDL.SDL_GL_GetCurrentContext() != IntPtr.Zero;

    public static void LoadFunctions()
    {
        if (glCreateShader != null)
        {
            return;
        }

        s_opengl32 = NativeLibrary.Load("opengl32.dll");

        LoadCore(ref glViewport, "glViewport");
        LoadCore(ref glClearColor, "glClearColor");
        LoadCore(ref glClear, "glClear");
        LoadCore(ref glEnable, "glEnable");
        LoadCore(ref glDisable, "glDisable");
        LoadCore(ref glBlendFunc, "glBlendFunc");

        LoadCore(ref glActiveTexture, "glActiveTexture");
        LoadCore(ref glBindTexture, "glBindTexture");
        LoadCore(ref glGenTextures, "glGenTextures");
        LoadCore(ref glDeleteTextures, "glDeleteTextures");
        LoadCore(ref glTexImage2D, "glTexImage2D");
        LoadCore(ref glTexParameteri, "glTexParameteri");

        LoadCore(ref glCreateShader, "glCreateShader");
        LoadCore(ref glShaderSource, "glShaderSource");
        LoadCore(ref glCompileShader, "glCompileShader");
        LoadCore(ref glGetShaderiv, "glGetShaderiv");
        LoadCore(ref glGetShaderInfoLog, "glGetShaderInfoLog");
        LoadCore(ref glDeleteShader, "glDeleteShader");

        LoadCore(ref glCreateProgram, "glCreateProgram");
        LoadCore(ref glAttachShader, "glAttachShader");
        LoadCore(ref glDetachShader, "glDetachShader");
        LoadCore(ref glLinkProgram, "glLinkProgram");
        LoadCore(ref glGetProgramiv, "glGetProgramiv");
        LoadCore(ref glGetProgramInfoLog, "glGetProgramInfoLog");
        LoadCore(ref glUseProgram, "glUseProgram");
        LoadCore(ref glDeleteProgram, "glDeleteProgram");

        LoadCore(ref glBindAttribLocation, "glBindAttribLocation");
        LoadCore(ref glGetUniformLocation, "glGetUniformLocation");

        LoadCore(ref glUniform1f, "glUniform1f");
        LoadCore(ref glUniform2f, "glUniform2f");
        LoadCore(ref glUniform3f, "glUniform3f");
        LoadCore(ref glUniform4f, "glUniform4f");
        LoadCore(ref glUniform1i, "glUniform1i");
        LoadCore(ref glUniform2i, "glUniform2i");
        LoadCore(ref glUniform3i, "glUniform3i");
        LoadCore(ref glUniform4i, "glUniform4i");
        LoadCore(ref glUniformMatrix2fv, "glUniformMatrix2fv");
        LoadCore(ref glUniformMatrix3fv, "glUniformMatrix3fv");
        LoadCore(ref glUniformMatrix4fv, "glUniformMatrix4fv");

        LoadCore(ref glGetActiveUniform, "glGetActiveUniform");
        LoadCore(ref glTexSubImage2D, "glTexSubImage2D");

        LoadCore(ref glGenVertexArrays, "glGenVertexArrays");
        LoadCore(ref glBindVertexArray, "glBindVertexArray");
        LoadCore(ref glDeleteVertexArrays, "glDeleteVertexArrays");
        LoadCore(ref glGenBuffers, "glGenBuffers");
        LoadCore(ref glBindBuffer, "glBindBuffer");
        LoadCore(ref glBufferData, "glBufferData");
        LoadCore(ref glDeleteBuffers, "glDeleteBuffers");
        LoadCore(ref glEnableVertexAttribArray, "glEnableVertexAttribArray");
        LoadCore(ref glVertexAttribPointer, "glVertexAttribPointer");

        LoadCore(ref glGenFramebuffers, "glGenFramebuffers");
        LoadCore(ref glBindFramebuffer, "glBindFramebuffer");
        LoadCore(ref glFramebufferTexture2D, "glFramebufferTexture2D");
        LoadCore(ref glCheckFramebufferStatus, "glCheckFramebufferStatus");
        LoadCore(ref glDeleteFramebuffers, "glDeleteFramebuffers");

        LoadCore(ref glReadPixels, "glReadPixels");
        LoadCore(ref glDrawArrays, "glDrawArrays");
    }

    public static bool IsAvailable => glCreateShader != null && glCreateProgram != null;

    private static void LoadCore<T>(ref T function, string name) where T : Delegate
    {
        IntPtr p = SDL.SDL_GL_GetProcAddress(name);
        if (p == IntPtr.Zero && s_opengl32 != IntPtr.Zero)
        {
            try { p = NativeLibrary.GetExport(s_opengl32, name); }
            catch { p = IntPtr.Zero; }
        }
        function = p == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(p);
    }

    // ---- constants (subset) ----
    public const int GL_FALSE = 0;
    public const int GL_TRUE = 1;

    public const int GL_COLOR_BUFFER_BIT = 0x00004000;
    public const int GL_TRIANGLES = 0x0004;
    public const int GL_DYNAMIC_DRAW = 0x88E8;
    public const int GL_ARRAY_BUFFER = 0x8892;

    public const int GL_VERTEX_SHADER = 0x8B31;
    public const int GL_FRAGMENT_SHADER = 0x8B30;
    public const int GL_COMPILE_STATUS = 0x8B81;
    public const int GL_LINK_STATUS = 0x8B82;
    public const int GL_INFO_LOG_LENGTH = 0x8B84;

    public const int GL_FLOAT = 0x1406;
    public const int GL_UNSIGNED_BYTE = 0x1401;

    public const int GL_TEXTURE0 = 0x84C0;
    public const int GL_TEXTURE_2D = 0x0DE1;
    public const int GL_TEXTURE_MAG_FILTER = 0x2800;
    public const int GL_TEXTURE_MIN_FILTER = 0x2801;
    public const int GL_TEXTURE_WRAP_S = 0x2802;
    public const int GL_TEXTURE_WRAP_T = 0x2803;
    public const int GL_LINEAR = 0x2601;
    public const int GL_NEAREST = 0x2600;
    public const int GL_CLAMP_TO_EDGE = 0x812F;

    public const int GL_ACTIVE_UNIFORMS = 0x8B86;
    public const int GL_INT = 0x1404;
    public const int GL_FLOAT_VEC2 = 0x8B50;
    public const int GL_FLOAT_VEC3 = 0x8B51;
    public const int GL_FLOAT_VEC4 = 0x8B52;
    public const int GL_INT_VEC2 = 0x8B53;
    public const int GL_INT_VEC3 = 0x8B54;
    public const int GL_INT_VEC4 = 0x8B55;
    public const int GL_BOOL = 0x8B56;
    public const int GL_BOOL_VEC2 = 0x8B57;
    public const int GL_BOOL_VEC3 = 0x8B58;
    public const int GL_BOOL_VEC4 = 0x8B59;
    public const int GL_FLOAT_MAT2 = 0x8B5A;
    public const int GL_FLOAT_MAT3 = 0x8B5B;
    public const int GL_FLOAT_MAT4 = 0x8B5C;
    public const int GL_SAMPLER_2D = 0x8B5E;
    public const int GL_SAMPLER_CUBE = 0x8B60;

    public const int GL_RGBA = 0x1908;
    public const int GL_RGBA8 = 0x8058;

    public const int GL_BLEND = 0x0BE2;
    public const int GL_DEPTH_TEST = 0x0B71;
    public const int GL_SCISSOR_TEST = 0x0C11;
    public const int GL_CULL_FACE = 0x0B44;
    public const int GL_SRC_ALPHA = 0x0302;
    public const int GL_ONE_MINUS_SRC_ALPHA = 0x0303;

    public const int GL_FRAMEBUFFER = 0x8D40;
    public const int GL_FRAMEBUFFER_COMPLETE = 0x8CD5;
    public const int GL_COLOR_ATTACHMENT0 = 0x8CE0;

    // ---- function pointers ----
    public static glViewport glViewport;
    public static glClearColor glClearColor;
    public static glClear glClear;
    public static glEnable glEnable;
    public static glDisable glDisable;
    public static glBlendFunc glBlendFunc;

    public static glActiveTexture glActiveTexture;
    public static glBindTexture glBindTexture;
    public static glGenTextures glGenTextures;
    public static glDeleteTextures glDeleteTextures;
    public static glTexImage2D glTexImage2D;
    public static glTexParameteri glTexParameteri;

    public static glCreateShader glCreateShader;
    public static glShaderSource glShaderSource;
    public static glCompileShader glCompileShader;
    public static glGetShaderiv glGetShaderiv;
    public static glGetShaderInfoLog glGetShaderInfoLog;
    public static glDeleteShader glDeleteShader;

    public static glCreateProgram glCreateProgram;
    public static glAttachShader glAttachShader;
    public static glDetachShader glDetachShader;
    public static glLinkProgram glLinkProgram;
    public static glGetProgramiv glGetProgramiv;
    public static glGetProgramInfoLog glGetProgramInfoLog;
    public static glUseProgram glUseProgram;
    public static glDeleteProgram glDeleteProgram;

    public static glBindAttribLocation glBindAttribLocation;
    public static glGetUniformLocation glGetUniformLocation;

    public static glUniform1f glUniform1f;
    public static glUniform2f glUniform2f;
    public static glUniform3f glUniform3f;
    public static glUniform4f glUniform4f;
    public static glUniform1i glUniform1i;
    public static glUniform2i glUniform2i;
    public static glUniform3i glUniform3i;
    public static glUniform4i glUniform4i;
    public static glUniformMatrix2fv glUniformMatrix2fv;
    public static glUniformMatrix3fv glUniformMatrix3fv;
    public static glUniformMatrix4fv glUniformMatrix4fv;
    public static glGetActiveUniform glGetActiveUniform;
    public static glTexSubImage2D glTexSubImage2D;

    public static glGenVertexArrays glGenVertexArrays;
    public static glBindVertexArray glBindVertexArray;
    public static glDeleteVertexArrays glDeleteVertexArrays;
    public static glGenBuffers glGenBuffers;
    public static glBindBuffer glBindBuffer;
    public static glBufferData glBufferData;
    public static glDeleteBuffers glDeleteBuffers;
    public static glEnableVertexAttribArray glEnableVertexAttribArray;
    public static glVertexAttribPointer glVertexAttribPointer;

    public static glGenFramebuffers glGenFramebuffers;
    public static glBindFramebuffer glBindFramebuffer;
    public static glFramebufferTexture2D glFramebufferTexture2D;
    public static glCheckFramebufferStatus glCheckFramebufferStatus;
    public static glDeleteFramebuffers glDeleteFramebuffers;
    public static glReadPixels glReadPixels;
    public static glDrawArrays glDrawArrays;

    // ---- helpers ----
    public static string GetShaderInfoLog(uint shader)
    {
        return GetInfoLog(shader, glGetShaderiv, glGetShaderInfoLog);
    }

    public static string GetProgramInfoLog(uint program)
    {
        return GetInfoLog(program, glGetProgramiv, glGetProgramInfoLog);
    }

    private static string GetInfoLog(uint handle, glGetShaderiv getLen, glGetShaderInfoLog getLog)
    {
        if (getLen == null || getLog == null) return string.Empty;
        int[] len = new int[1];
        getLen(handle, GL_INFO_LOG_LENGTH, len);
        if (len[0] <= 1) return string.Empty;

        IntPtr buf = Marshal.AllocCoTaskMem(len[0]);
        try
        {
            getLog(handle, len[0], out int written, buf);
            byte[] bytes = new byte[written];
            Marshal.Copy(buf, bytes, 0, written);
            return Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            Marshal.FreeCoTaskMem(buf);
        }
    }

    private static string GetInfoLog(uint handle, glGetProgramiv getLen, glGetProgramInfoLog getLog)
    {
        if (getLen == null || getLog == null) return string.Empty;
        int[] len = new int[1];
        getLen(handle, GL_INFO_LOG_LENGTH, len);
        if (len[0] <= 1) return string.Empty;

        IntPtr buf = Marshal.AllocCoTaskMem(len[0]);
        try
        {
            getLog(handle, len[0], out int written, buf);
            byte[] bytes = new byte[written];
            Marshal.Copy(buf, bytes, 0, written);
            return Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            Marshal.FreeCoTaskMem(buf);
        }
    }
}

// ---- delegates ----
internal delegate void glViewport(int x, int y, int width, int height);
internal delegate void glClearColor(float r, float g, float b, float a);
internal delegate void glClear(int mask);
internal delegate void glEnable(int cap);
internal delegate void glDisable(int cap);
internal delegate void glBlendFunc(int sfactor, int dfactor);

internal delegate void glActiveTexture(int texture);
internal delegate void glBindTexture(int target, uint texture);
internal delegate void glGenTextures(int count, uint[] textures);
internal delegate void glDeleteTextures(int count, uint[] textures);
internal delegate void glTexImage2D(int target, int level, int internalFormat, int width, int height, int border, int format, int type, IntPtr pixels);
internal delegate void glTexParameteri(int target, int pname, int param);

internal delegate uint glCreateShader(int type);
internal delegate void glShaderSource(uint shader, int count, IntPtr strings, int[] lengths);
internal delegate void glCompileShader(uint shader);
internal delegate void glGetShaderiv(uint shader, int pname, int[] data);
internal delegate void glGetShaderInfoLog(uint shader, int bufSize, out int length, IntPtr infoLog);
internal delegate void glDeleteShader(uint shader);

internal delegate uint glCreateProgram();
internal delegate void glAttachShader(uint program, uint shader);
internal delegate void glDetachShader(uint program, uint shader);
internal delegate void glLinkProgram(uint program);
internal delegate void glGetProgramiv(uint program, int pname, int[] data);
internal delegate void glGetProgramInfoLog(uint program, int bufSize, out int length, IntPtr infoLog);
internal delegate void glUseProgram(uint program);
internal delegate void glDeleteProgram(uint program);

internal delegate void glBindAttribLocation(uint program, uint index, [MarshalAs(UnmanagedType.LPStr)] string name);
internal delegate int glGetUniformLocation(uint program, [MarshalAs(UnmanagedType.LPStr)] string name);

internal delegate void glUniform1f(int location, float v0);
internal delegate void glUniform2f(int location, float v0, float v1);
internal delegate void glUniform3f(int location, float v0, float v1, float v2);
internal delegate void glUniform4f(int location, float v0, float v1, float v2, float v3);
internal delegate void glUniform1i(int location, int v0);
internal delegate void glUniform2i(int location, int v0, int v1);
internal delegate void glUniform3i(int location, int v0, int v1, int v2);
internal delegate void glUniform4i(int location, int v0, int v1, int v2, int v3);
internal delegate void glUniformMatrix2fv(int location, int count, bool transpose, float[] value);
internal delegate void glUniformMatrix3fv(int location, int count, bool transpose, float[] value);
internal delegate void glUniformMatrix4fv(int location, int count, bool transpose, float[] value);
internal delegate void glGetActiveUniform(uint program, uint index, int bufSize, out int length, out int size, out int type, IntPtr name);
internal delegate void glTexSubImage2D(int target, int level, int xoffset, int yoffset, int width, int height, int format, int type, IntPtr pixels);

internal delegate void glGenVertexArrays(int count, uint[] arrays);
internal delegate void glBindVertexArray(uint array);
internal delegate void glDeleteVertexArrays(int count, uint[] arrays);
internal delegate void glGenBuffers(int count, uint[] buffers);
internal delegate void glBindBuffer(int target, uint buffer);
internal delegate void glBufferData(int target, IntPtr size, IntPtr data, int usage);
internal delegate void glDeleteBuffers(int count, uint[] buffers);
internal delegate void glEnableVertexAttribArray(uint index);
internal delegate void glVertexAttribPointer(uint index, int size, int type, bool normalized, int stride, IntPtr pointer);

internal delegate void glGenFramebuffers(int count, uint[] framebuffers);
internal delegate void glBindFramebuffer(int target, uint framebuffer);
internal delegate void glFramebufferTexture2D(int target, int attachment, int textarget, uint texture, int level);
internal delegate int glCheckFramebufferStatus(int target);
internal delegate void glDeleteFramebuffers(int count, uint[] framebuffers);
internal delegate void glReadPixels(int x, int y, int width, int height, int format, int type, IntPtr pixels);
internal delegate void glDrawArrays(int mode, int first, int count);
