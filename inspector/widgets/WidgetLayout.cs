using YoYoStudio.Core.Utils;
using YoYoStudio.GUI;

namespace DamirLut.ShaderPreview.Inspector.Widgets;

/// <summary>Small helpers for positioning gadgets using DPI-aware measurements.</summary>
internal static class WidgetLayout
{
    public static void Stretch(GUIBase gadget, float left, float top, float right, float bottom)
    {
        gadget.Left = GUIMeasurement.DpiPixels(left);
        gadget.Top = GUIMeasurement.DpiPixels(top);
        gadget.Right = GUIMeasurement.DpiPixels(right);
        gadget.Bottom = GUIMeasurement.DpiPixels(bottom);
    }

    public static void Fixed(GUIBase gadget, float left, float top, float width, float height)
    {
        gadget.Left = GUIMeasurement.DpiPixels(left);
        gadget.Top = GUIMeasurement.DpiPixels(top);
        gadget.Width = GUIMeasurement.DpiPixels(width);
        gadget.Height = GUIMeasurement.DpiPixels(height);
    }
}
