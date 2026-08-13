using System;
using System.Collections.Generic;

namespace DamirLut.ShaderPreview.Inspector;

/// <summary>
/// Session-wide store of edited uniform values keyed by shader name. Lets the
/// inspector restore user values after a recompile (project save) or when the
/// preview gadget is rebuilt.
/// </summary>
internal static class UniformValueStore
{
    private static readonly Dictionary<string, Dictionary<string, object>> s_values = new(StringComparer.Ordinal);

    public static void Set(string shader, string uniform, object value)
    {
        if (string.IsNullOrEmpty(shader) || string.IsNullOrEmpty(uniform))
        {
            return;
        }

        if (!s_values.TryGetValue(shader, out Dictionary<string, object> map))
        {
            map = new Dictionary<string, object>(StringComparer.Ordinal);
            s_values[shader] = map;
        }
        map[uniform] = value;
    }

    public static bool TryGet(string shader, string uniform, out object value)
    {
        value = null;
        if (string.IsNullOrEmpty(shader) || string.IsNullOrEmpty(uniform))
        {
            return false;
        }
        return s_values.TryGetValue(shader, out Dictionary<string, object> map) && map.TryGetValue(uniform, out value);
    }
}
