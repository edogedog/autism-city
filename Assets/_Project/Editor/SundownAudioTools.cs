using System.Text;
using UnityEditor;
using UnityEngine;

namespace SundownCounty.EditorTools
{
    /// <summary>Audio import + analysis (duration, loudness envelope) used for cutscene timing and lip sync baking.</summary>
    public static class SundownAudioTools
    {
        public const string DonCuloAudioPath = "Assets/donculo.mp3";

        /// <summary>Make the clip readable (GetData needs decompressed samples) and load it.</summary>
        public static AudioClip LoadReadable(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as AudioImporter;
            if (imp == null) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); imp = AssetImporter.GetAtPath(path) as AudioImporter; }
            if (imp == null) return null;
            var s = imp.defaultSampleSettings;
            if (s.loadType != AudioClipLoadType.DecompressOnLoad || imp.loadInBackground)
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                imp.defaultSampleSettings = s;
                imp.loadInBackground = false;
                imp.SaveAndReimport();
            }
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip && clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            return clip;
        }

        /// <summary>RMS loudness per window (seconds), normalised 0..1 against the clip's loudest window.</summary>
        public static float[] Envelope(AudioClip clip, float window, out float duration)
        {
            duration = clip.length;
            int ch = clip.channels, total = clip.samples;
            var data = new float[total * ch];
            clip.GetData(data, 0);
            int per = Mathf.Max(1, Mathf.RoundToInt(window * clip.frequency));
            int n = Mathf.CeilToInt(total / (float)per);
            var env = new float[n];
            float max = 1e-6f;
            for (int w = 0; w < n; w++)
            {
                double sum = 0; int count = 0;
                for (int i = w * per; i < Mathf.Min(total, (w + 1) * per); i++)
                    for (int c = 0; c < ch; c++) { float v = data[i * ch + c]; sum += v * v; count++; }
                env[w] = count > 0 ? Mathf.Sqrt((float)(sum / count)) : 0f;
                max = Mathf.Max(max, env[w]);
            }
            for (int w = 0; w < n; w++) env[w] /= max;
            return env;
        }

        [MenuItem("Sundown County/Analyze Don Culo Audio", priority = 40)]
        public static void AnalyzeDonCulo()
        {
            var clip = LoadReadable(DonCuloAudioPath);
            if (!clip) { Debug.LogError("[Audio] Could not load " + DonCuloAudioPath); return; }
            var env = Envelope(clip, 0.1f, out float dur);
            var sb = new StringBuilder();
            sb.AppendLine($"[Audio] {DonCuloAudioPath}: {dur:0.000}s, {clip.frequency} Hz, {clip.channels} ch");
            for (int i = 0; i < env.Length; i++)
            {
                if (i % 10 == 0) sb.Append($"\n[Audio] {i / 10f,5:0.0}s ");
                int bars = Mathf.RoundToInt(env[i] * 9);
                sb.Append(bars.ToString());
            }
            Debug.Log(sb.ToString());
        }
    }
}
