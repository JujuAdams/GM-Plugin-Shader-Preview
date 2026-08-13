using System;
using YoYoStudio.GUI;

namespace DamirLut.ShaderPreview.Inspector.Widgets;

/// <summary>
/// Abstraction over a single editable shader uniform. Implementations own one
/// or more gadget(s) and translate user input into a typed value that the
/// <see cref="UniformInspectorPanel"/> forwards to the renderer.
/// </summary>
internal interface IUniformWidget : IDisposable
{
    string UniformName { get; }

    GUIBase RootGadget { get; }

    event Action<string, object> ValueChanged;

    object GetValue();

    void SetValue(object value);
}
