// 裂隙小队 · 角色烘焙贴图的导入设置（Tools/bake_lods.py、bake_game.py 生成的 PNG）
// *_normal.png → 法线贴图；*_metalSmooth.png → 线性（不做 sRGB）；全部开 mipmap、各向异性，最大 4096（以后升级精度不用改这里）
using UnityEditor;

namespace RiftSquad.EditorTools
{
    public class CharTexImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            var p = assetPath.Replace('\\', '/');
            if (!p.Contains("/Resources/Kane/") && !p.Contains("/Resources/CharHD/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.mipmapEnabled = true; ti.anisoLevel = 4; ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            if (p.EndsWith("_normal.png")) ti.textureType = TextureImporterType.NormalMap;
            else if (p.EndsWith("_metalSmooth.png")) { ti.sRGBTexture = false; ti.alphaSource = TextureImporterAlphaSource.FromInput; }
        }
    }
}
