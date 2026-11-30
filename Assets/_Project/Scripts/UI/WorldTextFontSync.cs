using UnityEngine;

namespace SundownCounty.UI
{
    /// <summary>
    /// TextMesh signs use the custom depth-tested WorldText material. Dynamic fonts rebuild their atlas texture
    /// when new characters are requested, so keep the sign materials pointed at the current atlas.
    /// </summary>
    public static class WorldTextFontSync
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Font.textureRebuilt -= OnRebuilt;
            Font.textureRebuilt += OnRebuilt;
        }

        static void OnRebuilt(Font font) => SyncAll(font);

        public static void SyncAll(Font onlyFont = null)
        {
            foreach (var tm in Object.FindObjectsByType<TextMesh>())
            {
                if (!tm.font || (onlyFont && tm.font != onlyFont)) continue;
                var r = tm.GetComponent<MeshRenderer>();
                if (r && r.sharedMaterial && r.sharedMaterial.shader.name == "SundownCounty/WorldText")
                    r.sharedMaterial.mainTexture = tm.font.material.mainTexture;
            }
        }
    }
}
