using System;
using System.Collections.Generic;
using System.Runtime.Versioning;
using CorePlugins;
using CorePlugins.Attributes;
using YoYoStudio;

namespace DamirLut.ShaderPreview;

[SupportedOSPlatform("windows")]
public sealed class ShaderPreview : IPlugin
{
  private Action<bool, Exception> m_projectSavedHandler;

  public string Name => "ShaderPreview";
  public string FeatureFlag => "";

  public void Initialise(out List<PluginFunction> pluginCommands)
  {
    pluginCommands = new List<PluginFunction>();

    // Recompile the open shader preview whenever the project is saved and its
    // source files have been written to disk.
    m_projectSavedHandler = OnProjectSaved;
    IDE.OnProjectSaved.DoEveryTime(m_projectSavedHandler);

    utils.Logger.Info("Initialised.");
  }

  public void Unload()
  {
    IDE.OnProjectSaved.Remove(m_projectSavedHandler);
    utils.Logger.Info("Unloaded.");
  }

  private void OnProjectSaved(bool _success, Exception _exception)
  {
    if (!_success)
    {
      utils.Logger.Info("Project save failed, skipping recompile: " + _exception);
      return;
    }

    try
    {
      Inspector.ShaderPreviewGadget.RecompileAll();
    }
    catch (Exception ex)
    {
      utils.Logger.Info("OnProjectSaved error: " + ex.Message);
    }
  }
}
