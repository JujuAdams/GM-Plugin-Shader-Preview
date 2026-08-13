using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using YoYoStudio.Inspector;
using YoYoStudio.Resources;

namespace DamirLut.ShaderPreview.Inspector;

internal class ShaderPreviewAssetExt : BaseInspectorAssetExt
{
    public override Type SupportedType => typeof(GMShader);

    public override bool HasPreviewGadget => true;

    public override IInspectorPreviewGadget GetPreviewGadget(object _item, IInspectorModule _module)
    {
        utils.Logger.Info($"Creating ShaderPreviewGadget for {_item}");
        return new ShaderPreviewGadget();
    }
}