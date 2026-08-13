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

    /// <summary>
    /// Sync method. Called on the IDE render thread: renders the current frame
    /// (if dirty) and copies the latest pixels into <paramref name="argb"/>.
    /// The buffer must be at least Width*Height*4 bytes, byte order R,G,B,A.
    /// Returns true when a new frame was written.
    /// </summary>
    bool ReadFrame(byte[] argb, double timeSeconds);
}
