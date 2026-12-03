using UnityEditor;
using UnityEngine;

namespace SundownCounty.EditorTools
{
    /// <summary>Import rules for the ported assets. The county shaders work in display (gamma) space, so the material
    /// atlas is read raw (no sRGB decode) and keeps the original's trilinear, anisotropic, clamped sampling. Sounds are
    /// decoded to PCM on load so voice envelopes can be measured from the exact samples.</summary>
    public sealed class SundownImport : AssetPostprocessor
    {
        const string Root = "Assets/_Project/Resources/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root + "Textures/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = false;
            t.alphaIsTransparency = false;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.mipmapEnabled = true;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            t.wrapMode = TextureWrapMode.Clamp;
            t.npotScale = TextureImporterNPOTScale.None;
            t.maxTextureSize = 2048;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.isReadable = false;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Root + "Audio/") && !assetPath.StartsWith(Root + "Music/")) return;
            var a = (AudioImporter)assetImporter;
            bool music = assetPath.StartsWith(Root + "Music/");
            a.forceToMono = false;
            a.loadInBackground = music;
            var s = a.defaultSampleSettings;
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            s.quality = 1f;
            s.preloadAudioData = !music;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            a.defaultSampleSettings = s;
        }
    }
}
