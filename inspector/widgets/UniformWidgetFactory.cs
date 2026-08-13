using DamirLut.ShaderPreview.Renderers;

namespace DamirLut.ShaderPreview.Inspector.Widgets;

/// <summary>
/// Maps a parsed <see cref="ShaderUniform"/> to the appropriate editor widget.
/// New uniform kinds are added here.
/// </summary>
internal static class UniformWidgetFactory
{
    public static IUniformWidget Create(ShaderUniform uniform)
    {
        if (uniform == null)
        {
            return null;
        }

        switch (uniform.Kind)
        {
            case ShaderUniformKind.Float:
                return new FloatWidget(uniform);

            case ShaderUniformKind.Vec2:
            case ShaderUniformKind.Vec3:
            case ShaderUniformKind.Vec4:
                return uniform.ColourHint ? new ColorWidget(uniform) : new VectorWidget(uniform);

            case ShaderUniformKind.Int:
                return new IntWidget(uniform);

            case ShaderUniformKind.IVec2:
            case ShaderUniformKind.IVec3:
            case ShaderUniformKind.IVec4:
            case ShaderUniformKind.BVec2:
            case ShaderUniformKind.BVec3:
            case ShaderUniformKind.BVec4:
                return new VectorWidget(uniform);

            case ShaderUniformKind.Bool:
                return new BoolWidget(uniform);

            case ShaderUniformKind.Sampler2D:
            case ShaderUniformKind.SamplerCube:
                return new SamplerWidget(uniform);

            default:
                return null;
        }
    }
}
