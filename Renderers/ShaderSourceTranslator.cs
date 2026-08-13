using System;
using System.Text;
using System.Text.RegularExpressions;

namespace DamirLut.ShaderPreview.Renderers;

/// <summary>
/// Converts raw GameMaker shader source (GLSL 120 / GM syntax) into plain
/// desktop GLSL 330 core so it can be compiled by the preview's own GL program.
/// Handles the standard GM shader vocabulary: attribute/varying, gl_FragColor,
/// texture2D, and the gm_* built-in uniforms/macros.
/// </summary>
internal static class ShaderSourceTranslator
{
    private const string VersionHeader = "#version 330 core\n";

    private static readonly Regex s_attribute = new(@"\battribute\s+(?<type>\w+)\s+(?<name>\w+)\s*;", RegexOptions.Compiled);
    private static readonly Regex s_varying = new(@"\bvarying\s+(?<type>\w+)\s+(?<name>\w+)\s*;", RegexOptions.Compiled);
    private static readonly Regex s_texture2d = new(@"\btexture2D\s*\(", RegexOptions.Compiled);
    private static readonly Regex s_versionLine = new(@"^#\s*version\s+[^\n]*", RegexOptions.Compiled | RegexOptions.Multiline);

    private const string MatrixMacros =
        "#define MATRIX_WORLD 0\n" +
        "#define MATRIX_VIEW 1\n" +
        "#define MATRIX_PROJECTION 2\n" +
        "#define MATRIX_WORLD_VIEW 3\n" +
        "#define MATRIX_WORLD_VIEW_PROJECTION 4\n";

    public static string TranslateVertex(string source)
    {
        string s = StripVersion(source);

        if (s.Contains("gm_Matrices", StringComparison.Ordinal) && !s.Contains("uniform mat4 gm_Matrices", StringComparison.Ordinal))
        {
            s = s.Replace("void main", "uniform mat4 gm_Matrices[5];\nvoid main", StringComparison.Ordinal);
        }

        s = s_attribute.Replace(s, "in ${type} ${name};");
        s = s_varying.Replace(s, "out ${type} ${name};");

        return VersionHeader + MatrixMacros + s;
    }

    public static string TranslateFragment(string source)
    {
        string s = StripVersion(source);

        if (s.Contains("gm_BaseTexture", StringComparison.Ordinal) && !s.Contains("uniform sampler2D gm_BaseTexture", StringComparison.Ordinal))
        {
            s = s.Replace("void main", "uniform sampler2D gm_BaseTexture;\nvoid main", StringComparison.Ordinal);
        }

        if (s.Contains("gl_FragColor", StringComparison.Ordinal) && !s.Contains("out vec4", StringComparison.Ordinal))
        {
            s = s.Replace("void main", "out vec4 o_FragColor;\nvoid main", StringComparison.Ordinal);
        }

        s = s_varying.Replace(s, "in ${type} ${name};");
        s = s_texture2d.Replace(s, "texture(");
        s = s.Replace("gl_FragColor", "o_FragColor", StringComparison.Ordinal);

        return VersionHeader + s;
    }

    private static string StripVersion(string source)
    {
        return s_versionLine.Replace(source, string.Empty);
    }
}
