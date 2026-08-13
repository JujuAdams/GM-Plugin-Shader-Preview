

namespace DamirLut.ShaderPreview.utils
{
  internal class Logger
  {
    public static void Info(string message)
    {
      try
      {
        YoYoStudio.Core.Utils.Log.WriteLine(YoYoStudio.Core.Utils.eLog.PluginDev, $"[ShaderPreview] {message}");
      }
      catch
      {
      }
    }

    public static void Output(string message)
    {
      try
      {
        YoYoStudio.Core.Utils.StudioConsole.WriteLine(
          YoYoStudio.Core.Utils.eOutputStream.Output, $"[ShaderPreview] {message}");
      }
      catch
      {
      }
    }

    public static void Error(string message)
    {
      try
      {
        YoYoStudio.Core.Utils.StudioConsole.WriteLine(
          YoYoStudio.Core.Utils.eOutputStream.Output, $"[ShaderPreview] ERROR: {message}");
        YoYoStudio.Core.Utils.Log.WriteLine(
          YoYoStudio.Core.Utils.eLog.Critical, $"[ShaderPreview] ERROR: {message}");
      }
      catch
      {
      }
    }
  }
}
