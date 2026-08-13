using System;

namespace DamirLut.ShaderPreview.Renderers;


public interface IShaderRender : IDisposable
{
    /// <summary>Feed the shader source. Implementation-specific (may compile, parse or ignore).</summary>
    void SetSource(string vertexSource, string fragmentSource);

    /// <summary>Set the output frame dimensions (width/height in pixels).</summary>
    void Resize(int width, int height);

    int Width { get; }

    int Height { get; }

    /// <summary>Queue a float/vec/matrix uniform value (components match the GLSL type).</summary>
    void SetUniformFloat(string name, float[] values);

    /// <summary>Queue an int/ivec/bool uniform value (components match the GLSL type).</summary>
    void SetUniformInt(string name, int[] values);

    /// <summary>Upload raw RGBA pixels for a sampler uniform.</summary>
    void SetSamplerTexture(string name, byte[] rgba, int width, int height);

    /// <summary>
    /// Sync method. Called on the IDE render thread: renders the current frame
    /// (if dirty) and copies the latest pixels into <paramref name="argb"/>.
    /// The buffer must be at least Width*Height*4 bytes, byte order R,G,B,A.
    /// Returns true when a new frame was written.
    /// </summary>
    bool ReadFrame(byte[] argb, double timeSeconds);
}
