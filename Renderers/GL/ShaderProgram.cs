using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace DamirLut.ShaderPreview.Renderers.GL;

/// <summary>
/// Wraps a compiled+linked GLSL program with a cached fullscreen quad and
/// helpers for setting uniforms. Uses GM-style attribute locations.
/// </summary>
internal sealed class ShaderProgram : IDisposable
{
    private const uint ATTR_POSITION = 0;
    private const uint ATTR_COLOUR = 1;
    private const uint ATTR_TEXCOORD = 2;

    private readonly uint m_program;
    private uint m_vao;
    private uint m_vbo;
    private bool m_geometryReady;
    private bool m_disposed;

    private readonly Dictionary<string, int> m_uniformCache = new(StringComparer.Ordinal);
    private Dictionary<string, int> m_uniformTypes;

    public uint Program => m_program;

    private ShaderProgram(uint program)
    {
        m_program = program;
    }

    public static ShaderProgram Compile(string vertexSource, string fragmentSource, string name)
    {
        uint vs = CompileStage(OpenGL.GL_VERTEX_SHADER, vertexSource, name + " vertex");
        uint fs = CompileStage(OpenGL.GL_FRAGMENT_SHADER, fragmentSource, name + " fragment");

        uint program = OpenGL.glCreateProgram();
        OpenGL.glAttachShader(program, vs);
        OpenGL.glAttachShader(program, fs);

        OpenGL.glBindAttribLocation(program, ATTR_POSITION, "in_Position");
        OpenGL.glBindAttribLocation(program, ATTR_COLOUR, "in_Colour");
        OpenGL.glBindAttribLocation(program, ATTR_TEXCOORD, "in_TextureCoord");

        OpenGL.glLinkProgram(program);

        int[] status = new int[1];
        OpenGL.glGetProgramiv(program, OpenGL.GL_LINK_STATUS, status);
        string log = OpenGL.GetProgramInfoLog(program);
        if (status[0] == OpenGL.GL_FALSE)
        {
            OpenGL.glDeleteProgram(program);
            OpenGL.glDeleteShader(vs);
            OpenGL.glDeleteShader(fs);
            throw new InvalidOperationException("Link failed (" + name + "):\n" + log);
        }

        OpenGL.glDetachShader(program, vs);
        OpenGL.glDetachShader(program, fs);
        OpenGL.glDeleteShader(vs);
        OpenGL.glDeleteShader(fs);

        return new ShaderProgram(program);
    }

    private static uint CompileStage(int type, string source, string label)
    {
        uint shader = OpenGL.glCreateShader(type);

        IntPtr srcPtr = Marshal.StringToCoTaskMemUTF8(source);
        IntPtr srcPtrArr = Marshal.AllocCoTaskMem(IntPtr.Size);
        Marshal.WriteIntPtr(srcPtrArr, srcPtr);
        int[] lengths = { Encoding.UTF8.GetByteCount(source) };

        try
        {
            OpenGL.glShaderSource(shader, 1, srcPtrArr, lengths);
            OpenGL.glCompileShader(shader);

            int[] status = new int[1];
            OpenGL.glGetShaderiv(shader, OpenGL.GL_COMPILE_STATUS, status);
            string log = OpenGL.GetShaderInfoLog(shader);
            if (status[0] == OpenGL.GL_FALSE)
            {
                OpenGL.glDeleteShader(shader);
                throw new InvalidOperationException("Compile failed (" + label + "):\n" + log);
            }
            return shader;
        }
        finally
        {
            Marshal.FreeCoTaskMem(srcPtr);
            Marshal.FreeCoTaskMem(srcPtrArr);
        }
    }

    public void Use()
    {
        OpenGL.glUseProgram(m_program);
    }

    public int GetUniformLocation(string name)
    {
        if (m_uniformCache.TryGetValue(name, out int cached))
        {
            return cached;
        }

        int loc = OpenGL.glGetUniformLocation(m_program, name);
        if (loc < 0 && !name.EndsWith("[0]", StringComparison.Ordinal))
        {
            loc = OpenGL.glGetUniformLocation(m_program, name + "[0]");
        }

        m_uniformCache[name] = loc;
        return loc;
    }

    public bool HasUniform(string name) => GetUniformLocation(name) >= 0;

    public void SetUniform1f(string name, float v0)
    {
        int loc = GetUniformLocation(name);
        if (loc >= 0) OpenGL.glUniform1f(loc, v0);
    }

    public void SetUniform4f(string name, float v0, float v1, float v2, float v3)
    {
        int loc = GetUniformLocation(name);
        if (loc >= 0) OpenGL.glUniform4f(loc, v0, v1, v2, v3);
    }

    public void SetUniform1i(string name, int v0)
    {
        int loc = GetUniformLocation(name);
        if (loc >= 0) OpenGL.glUniform1i(loc, v0);
    }

    public void SetUniformFloats(string name, float[] v)
    {
        if (v == null) return;
        int loc = GetUniformLocation(name);
        if (loc < 0) return;

        switch (GetUniformType(name))
        {
            case OpenGL.GL_FLOAT_MAT4:
                if (v.Length >= 16) { OpenGL.glUniformMatrix4fv(loc, 1, false, v); return; }
                break;
            case OpenGL.GL_FLOAT_MAT3:
                if (v.Length >= 9) { OpenGL.glUniformMatrix3fv(loc, 1, false, v); return; }
                break;
            case OpenGL.GL_FLOAT_MAT2:
                if (v.Length >= 4) { OpenGL.glUniformMatrix2fv(loc, 1, false, v); return; }
                break;
            case OpenGL.GL_FLOAT_VEC4:
                if (v.Length >= 4) { OpenGL.glUniform4f(loc, v[0], v[1], v[2], v[3]); return; }
                break;
            case OpenGL.GL_FLOAT_VEC3:
                if (v.Length >= 3) { OpenGL.glUniform3f(loc, v[0], v[1], v[2]); return; }
                break;
            case OpenGL.GL_FLOAT_VEC2:
                if (v.Length >= 2) { OpenGL.glUniform2f(loc, v[0], v[1]); return; }
                break;
            default:
                if (v.Length >= 1) { OpenGL.glUniform1f(loc, v[0]); return; }
                break;
        }
    }

    public void SetUniformInts(string name, int[] v)
    {
        if (v == null) return;
        int loc = GetUniformLocation(name);
        if (loc < 0) return;

        switch (GetUniformType(name))
        {
            case OpenGL.GL_INT_VEC4:
            case OpenGL.GL_BOOL_VEC4:
                if (v.Length >= 4) { OpenGL.glUniform4i(loc, v[0], v[1], v[2], v[3]); return; }
                break;
            case OpenGL.GL_INT_VEC3:
            case OpenGL.GL_BOOL_VEC3:
                if (v.Length >= 3) { OpenGL.glUniform3i(loc, v[0], v[1], v[2]); return; }
                break;
            case OpenGL.GL_INT_VEC2:
            case OpenGL.GL_BOOL_VEC2:
                if (v.Length >= 2) { OpenGL.glUniform2i(loc, v[0], v[1]); return; }
                break;
            default:
                if (v.Length >= 1) { OpenGL.glUniform1i(loc, v[0]); return; }
                break;
        }
    }

    private int GetUniformType(string name)
    {
        if (m_uniformTypes == null)
        {
            m_uniformTypes = new Dictionary<string, int>(StringComparer.Ordinal);
            LoadUniformTypes();
        }
        return m_uniformTypes.TryGetValue(name, out int type) ? type : OpenGL.GL_FLOAT;
    }

    private void LoadUniformTypes()
    {
        if (OpenGL.glGetActiveUniform == null)
        {
            return;
        }

        int[] count = new int[1];
        OpenGL.glGetProgramiv(m_program, OpenGL.GL_ACTIVE_UNIFORMS, count);

        const int bufSize = 256;
        for (uint i = 0; i < (uint)count[0]; i++)
        {
            IntPtr buffer = Marshal.AllocCoTaskMem(bufSize);
            try
            {
                OpenGL.glGetActiveUniform(m_program, i, bufSize, out int length, out int size, out int type, buffer);
                byte[] bytes = new byte[length];
                Marshal.Copy(buffer, bytes, 0, length);
                string name = Encoding.UTF8.GetString(bytes);
                int idx = name.IndexOf('[');
                if (idx >= 0)
                {
                    name = name.Substring(0, idx);
                }
                m_uniformTypes[name] = type;
            }
            catch
            {
            }
            finally
            {
                Marshal.FreeCoTaskMem(buffer);
            }
        }
    }

    public void SetUniformMatrix4fv(string name, float[] matrix)
    {
        int loc = GetUniformLocation(name);
        if (loc >= 0) OpenGL.glUniformMatrix4fv(loc, 1, false, matrix);
    }

    public void SetMatrices(float[] columnMajor)
    {
        for (int i = 0; i < 5; i++)
        {
            float[] m = new float[16];
            Array.Copy(columnMajor, i * 16, m, 0, 16);
            SetUniformMatrix4fv("gm_Matrices[" + i + "]", m);
        }
    }

    public void DrawQuad(float left, float top, float right, float bottom, float u0, float v0, float u1, float v1,
        float cr = 1f, float cg = 1f, float cb = 1f, float ca = 1f)
    {
        EnsureGeometry();

        float[] verts =
        {
            left, top, 0f, cr, cg, cb, ca, u0, v0,
            right, top, 0f, cr, cg, cb, ca, u1, v0,
            right, bottom, 0f, cr, cg, cb, ca, u1, v1,
            left, top, 0f, cr, cg, cb, ca, u0, v0,
            right, bottom, 0f, cr, cg, cb, ca, u1, v1,
            left, bottom, 0f, cr, cg, cb, ca, u0, v1,
        };

        OpenGL.glBindVertexArray(m_vao);
        OpenGL.glBindBuffer(OpenGL.GL_ARRAY_BUFFER, m_vbo);

        IntPtr dataPtr = Marshal.AllocHGlobal(verts.Length * sizeof(float));
        try
        {
            Marshal.Copy(verts, 0, dataPtr, verts.Length);
            OpenGL.glBufferData(OpenGL.GL_ARRAY_BUFFER, new IntPtr(verts.Length * sizeof(float)), dataPtr, OpenGL.GL_DYNAMIC_DRAW);
        }
        finally
        {
            Marshal.FreeHGlobal(dataPtr);
        }

        int stride = sizeof(float) * 9;
        OpenGL.glEnableVertexAttribArray(ATTR_POSITION);
        OpenGL.glVertexAttribPointer(ATTR_POSITION, 3, OpenGL.GL_FLOAT, false, stride, IntPtr.Zero);
        OpenGL.glEnableVertexAttribArray(ATTR_COLOUR);
        OpenGL.glVertexAttribPointer(ATTR_COLOUR, 4, OpenGL.GL_FLOAT, false, stride, new IntPtr(sizeof(float) * 3));
        OpenGL.glEnableVertexAttribArray(ATTR_TEXCOORD);
        OpenGL.glVertexAttribPointer(ATTR_TEXCOORD, 2, OpenGL.GL_FLOAT, false, stride, new IntPtr(sizeof(float) * 7));

        OpenGL.glUseProgram(m_program);
        OpenGL.glDrawArrays(OpenGL.GL_TRIANGLES, 0, 6);
    }

    private void EnsureGeometry()
    {
        if (m_geometryReady)
        {
            return;
        }

        uint[] vao = new uint[1];
        uint[] vbo = new uint[1];
        OpenGL.glGenVertexArrays(1, vao);
        OpenGL.glGenBuffers(1, vbo);

        m_vao = vao[0];
        m_vbo = vbo[0];
        m_geometryReady = true;
    }

    public void Dispose()
    {
        if (m_disposed)
        {
            return;
        }
        m_disposed = true;

        if (OpenGL.IsContextCurrent)
        {
            if (m_geometryReady)
            {
                OpenGL.glDeleteBuffers(1, new uint[] { m_vbo });
                OpenGL.glDeleteVertexArrays(1, new uint[] { m_vao });
            }
            OpenGL.glDeleteProgram(m_program);
        }
    }
}
