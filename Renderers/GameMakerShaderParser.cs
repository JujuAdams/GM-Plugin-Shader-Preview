using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using YoYoStudio.Resources;

namespace DamirLut.ShaderPreview.Renderers
{
    internal enum ShaderUniformKind
    {
        Float,
        Vec2,
        Vec3,
        Vec4,
        Int,
        IVec2,
        IVec3,
        IVec4,
        Bool,
        BVec2,
        BVec3,
        BVec4,
        Mat2,
        Mat3,
        Mat4,
        Sampler2D,
        SamplerCube,
        Unknown
    }

    internal sealed class ShaderUniform
    {
        public string Name;
        public string Type;
        public int ArraySize;

        public ShaderUniformKind Kind;
        public int ComponentCount = 1;
        public bool ColourHint;
        public float? MinValue;
        public float? MaxValue;
        public float? Step;
        public float? DefaultValue;

        public bool IsSampler =>
            Kind == ShaderUniformKind.Sampler2D ||
            Kind == ShaderUniformKind.SamplerCube ||
            Type.StartsWith("sampler", StringComparison.Ordinal);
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
    /// skipped). Recognises "/// @inspector ..." annotations on the line before a
    /// uniform declaration to configure its editor (e.g. slider min/max/step).
    /// </summary>
    internal static class GameMakerShaderParser
    {
        private static readonly Regex s_uniform = new(
            @"\buniform\s+(?<type>[\w]+)\s+(?<name>[\w]+)(?<arr>\[\s*\d*\s*\])?\s*(=\s*(?<init>[^;]*?))?\s*;",
            RegexOptions.Compiled);

        private static readonly Regex s_param = new(
            @"(?<key>\w+)\s*=\s*(?<value>[-+]?[0-9]*\.?[0-9]+(?:[eE][-+]?[0-9]+)?)",
            RegexOptions.Compiled);

        private static readonly Regex s_initNumber = new(
            @"[-+]?[0-9]*\.?[0-9]+(?:[eE][-+]?[0-9]+)?",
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

            AddBuiltInSamplers(result);
            AddBuiltInParameters(result);

            return result;
        }

        private static void Collect(ShaderParseResult result, string source)
        {
            string pendingAnnotation = null;

            foreach (string rawLine in source.Split('\n'))
            {
                string line = rawLine.Trim();

                int annIndex = line.IndexOf("@inspector", StringComparison.Ordinal);
                if (annIndex >= 0)
                {
                    pendingAnnotation = line.Substring(annIndex + "@inspector".Length).Trim();
                }

                Match match = s_uniform.Match(line);
                if (!match.Success)
                {
                    continue;
                }

                string type = match.Groups["type"].Value;
                string name = match.Groups["name"].Value;

                if (name.StartsWith("gm_", StringComparison.Ordinal))
                {
                    pendingAnnotation = null;
                    continue;
                }

                var uniform = new ShaderUniform { Name = name, Type = type };

                string array = match.Groups["arr"].Value;
                if (!string.IsNullOrEmpty(array))
                {
                    string inner = array.Trim('[', ']', ' ');
                    if (int.TryParse(inner, out int size))
                    {
                        uniform.ArraySize = size;
                    }
                }

                string init = match.Groups["init"].Value;
                Match im = s_initNumber.Match(init);
                if (im.Success && float.TryParse(im.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float dv))
                {
                    uniform.DefaultValue = dv;
                }

                uniform.Kind = KindFromType(type);
                uniform.ComponentCount = ComponentCountFromKind(uniform.Kind);
                uniform.ColourHint = IsColourName(name);

                if (!string.IsNullOrEmpty(pendingAnnotation))
                {
                    ApplyAnnotation(uniform, pendingAnnotation);
                    pendingAnnotation = null;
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

        /// <summary>
        /// Exposes GameMaker's built-in sampler uniforms (declared or referenced
        /// in the source but skipped by <see cref="Collect"/>) so the user can
        /// assign a texture to them. gm_* built-ins never appear as plain
        /// uniforms, so only samplers need handling here.
        /// </summary>
        private static void AddBuiltInSamplers(ShaderParseResult result)
        {
            string source = result.VertexSource + "\n" + result.FragmentSource;

            if (source.Contains("gm_BaseTexture", StringComparison.Ordinal) &&
                !result.Samples.Exists(s => s.Name == "gm_BaseTexture"))
            {
                result.Samples.Add(new ShaderUniform
                {
                    Name = "gm_BaseTexture",
                    Type = "sampler2D",
                    Kind = ShaderUniformKind.Sampler2D
                });
            }
        }

        /// <summary>
        /// Exposes built-in per-vertex parameters such as v_vColour so they can be
        /// edited from the inspector. These are not uniforms, so the renderer maps
        /// them onto the preview quad's vertex attributes.
        /// </summary>
        private static void AddBuiltInParameters(ShaderParseResult result)
        {
            string source = result.VertexSource + "\n" + result.FragmentSource;

            if (source.Contains("v_vColour", StringComparison.Ordinal) &&
                !result.Uniforms.Exists(u => u.Name == "v_vColour"))
            {
                result.Uniforms.Add(new ShaderUniform
                {
                    Name = "v_vColour",
                    Type = "vec4",
                    Kind = ShaderUniformKind.Vec4,
                    ColourHint = true,
                    DefaultValue = 1f
                });
            }
        }

        private static void ApplyAnnotation(ShaderUniform uniform, string annotation)
        {
            int split = annotation.IndexOfAny(new char[] { ' ', '\t' });
            string directive = split < 0 ? annotation : annotation.Substring(0, split);
            string paramText = split < 0 ? string.Empty : annotation.Substring(split);

            if (!directive.Equals("slider", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            foreach (Match match in s_param.Matches(paramText))
            {
                string key = match.Groups["key"].Value;
                if (!float.TryParse(match.Groups["value"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
                {
                    continue;
                }

                switch (key)
                {
                    case "min": uniform.MinValue = value; break;
                    case "max": uniform.MaxValue = value; break;
                    case "step": uniform.Step = value; break;
                }
            }
        }

        private static ShaderUniformKind KindFromType(string type)
        {
            switch (type)
            {
                case "float": return ShaderUniformKind.Float;
                case "vec2": return ShaderUniformKind.Vec2;
                case "vec3": return ShaderUniformKind.Vec3;
                case "vec4": return ShaderUniformKind.Vec4;
                case "int": return ShaderUniformKind.Int;
                case "ivec2": return ShaderUniformKind.IVec2;
                case "ivec3": return ShaderUniformKind.IVec3;
                case "ivec4": return ShaderUniformKind.IVec4;
                case "bool": return ShaderUniformKind.Bool;
                case "bvec2": return ShaderUniformKind.BVec2;
                case "bvec3": return ShaderUniformKind.BVec3;
                case "bvec4": return ShaderUniformKind.BVec4;
                case "mat2": return ShaderUniformKind.Mat2;
                case "mat3": return ShaderUniformKind.Mat3;
                case "mat4": return ShaderUniformKind.Mat4;
                case "sampler2D": return ShaderUniformKind.Sampler2D;
                case "samplerCube": return ShaderUniformKind.SamplerCube;
                default: return ShaderUniformKind.Unknown;
            }
        }

        private static int ComponentCountFromKind(ShaderUniformKind kind)
        {
            switch (kind)
            {
                case ShaderUniformKind.Vec2:
                case ShaderUniformKind.IVec2:
                case ShaderUniformKind.BVec2:
                    return 2;
                case ShaderUniformKind.Vec3:
                case ShaderUniformKind.IVec3:
                case ShaderUniformKind.BVec3:
                    return 3;
                case ShaderUniformKind.Vec4:
                case ShaderUniformKind.IVec4:
                case ShaderUniformKind.BVec4:
                case ShaderUniformKind.Mat2:
                    return 4;
                case ShaderUniformKind.Mat3:
                    return 9;
                case ShaderUniformKind.Mat4:
                    return 16;
                default:
                    return 1;
            }
        }

        private static bool IsColourName(string name)
        {
            string n = name.ToLowerInvariant();
            return n.Contains("color", StringComparison.Ordinal) ||
                   n.Contains("colour", StringComparison.Ordinal) ||
                   n.Contains("tint", StringComparison.Ordinal) ||
                   n.EndsWith("rgb", StringComparison.Ordinal) ||
                   n.EndsWith("rgba", StringComparison.Ordinal);
        }
    }
}
