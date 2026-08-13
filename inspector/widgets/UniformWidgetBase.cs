using System;
using DamirLut.ShaderPreview.Renderers;
using YoYoStudio.GUI;

namespace DamirLut.ShaderPreview.Inspector.Widgets;

internal abstract class UniformWidgetBase : IUniformWidget
{
    public string UniformName { get; }

    public GUIBase RootGadget { get; protected set; }

    public event Action<string, object> ValueChanged;

    protected UniformWidgetBase(ShaderUniform uniform)
    {
        UniformName = uniform.Name;
    }

    public abstract object GetValue();

    public abstract void SetValue(object value);

    protected void NotifyChanged(object value)
    {
        ValueChanged?.Invoke(UniformName, value);
    }

    public virtual void Dispose()
    {
        if (RootGadget != null && !RootGadget.Destroyed)
        {
            RootGadget.Destroy();
        }
        RootGadget = null;
    }
}
