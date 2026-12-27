using UnityEditor;
using UnityEngine;

/// <summary>Einstellungen fuer die Aufkleber der Sponsoren-Lackierungen.</summary>
public class SponsorenImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("/Resources/Sponsoren/")) return;
        var t = (TextureImporter)assetImporter;
        t.alphaIsTransparency = true; t.mipmapEnabled = true; t.anisoLevel = 4; t.wrapMode = TextureWrapMode.Clamp; t.maxTextureSize = 2048; t.npotScale = TextureImporterNPOTScale.None;
        t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 });
    }
}
