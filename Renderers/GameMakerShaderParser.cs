using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using YoYoStudio.Resources;

namespace DamirLut.ShaderPreview.Renderers
{
    internal sealed class ShaderUniform
    {
        public string Name;
        public string Type;
        public int ArraySize;

        public bool IsSampler => Type.StartsWith("sampler", StringComparison.Ordinal);
    }

    internal sealed class ShaderParseResult
    {
        public string VertexSource;
        public string FragmentSource;
        public List<ShaderUniform> Uniforms = new();
        public List<ShaderUniform> Samples = new();
    }

    /// <summary>
    /// Reads a GMShader's vertex/fragment files and extracts the user-declared
    /// uniforms and texture samplers from the GLSL source (gm_* built-ins are
    /// skipped).
    /// </summary>
    internal static class GameMakerShaderParser
    {
        private static readonly Regex s_uniform = new(
            @"\buniform\s+(?<type>[\w]+)\s+(?<name>[\w]+)(?<arr>\[\s*\d*\s*\])?\s*;",
            RegexOptions.Compiled);

        public static ShaderParseResult Parse(GMShader shader)
        {
            var result = new ShaderParseResult();

            string vertexPath = shader.GetFullVertexPath();
            string fragmentPath = shader.GetFullFragmentPath();

            result.VertexSource = File.Exists(vertexPath) ? File.ReadAllText(vertexPath) : string.Empty;
            result.FragmentSource = File.Exists(fragmentPath) ? File.ReadAllText(fragmentPath) : string.Empty;

            utils.Logger.Info($"Shader: {shader.name}");
            utils.Logger.Info($"Vertex Path: {vertexPath}");
            utils.Logger.Info($"Fragment Path: {fragmentPath}");

            Collect(result, result.VertexSource);
            Collect(result, result.FragmentSource);

            return result;
        }

        private static void Collect(ShaderParseResult result, string source)
        {
            foreach (Match match in s_uniform.Matches(source))
            {
                string type = match.Groups["type"].Value;
                string name = match.Groups["name"].Value;
                string array = match.Groups["arr"].Value;

                if (name.StartsWith("gm_", StringComparison.Ordinal))
                {
                    continue;
                }

                var uniform = new ShaderUniform { Name = name, Type = type };
                if (!string.IsNullOrEmpty(array))
                {
                    string inner = array.Trim('[', ']', ' ');
                    if (int.TryParse(inner, out int size))
                    {
                        uniform.ArraySize = size;
                    }
                }

                if (uniform.IsSampler)
                {
                    result.Samples.Add(uniform);
                }
                else
                {
                    result.Uniforms.Add(uniform);
                }
            }
        }
    }
}
