#if UNITY_EDITOR_WIN
using System;
using System.IO;
using System.Drawing.Imaging;
using UnityEditor;
using UnityEngine;
using Drawing = System.Drawing;

namespace ComboTest.Skeletal
{
    // Only the currently displayed frame is uploaded. No GIF asset is imported.
    public sealed class ReferenceGif : IDisposable
    {
        private static ReferenceGif loaded;
        private readonly MemoryStream stream;
        private Drawing.Image image;
        private Texture2D texture;
        private float[] ends;
        private int current = -1;
        public int Count => ends.Length;
        public float Duration => ends[Count - 1];

        public ReferenceGif(string path)
        {
            stream = new MemoryStream(File.ReadAllBytes(path));
            try
            {
                image = Drawing.Image.FromStream(stream);
                int count = image.GetFrameCount(FrameDimension.Time);
                var delays = Array.IndexOf(image.PropertyIdList, 0x5100) >= 0
                    ? image.GetPropertyItem(0x5100).Value : Array.Empty<byte>();
                ends = new float[count];
                int ticks = 0;
                for (int i = 0; i < count; i++)
                {
                    int delay = delays.Length >= 4 * (i + 1) ? BitConverter.ToInt32(delays, i * 4) : 5;
                    ticks += Math.Max(1, delay);
                    ends[i] = ticks * .01f;
                }
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                At(0);
            }
            catch { Dispose(); throw; }
        }

        public Texture At(float seconds)
        {
            int index = Array.BinarySearch(ends, seconds + .00001f);
            index = Math.Min(index < 0 ? ~index : index + 1, Count - 1);
            if (current == index) return texture;
            image.SelectActiveFrame(FrameDimension.Time, index);
            using var bitmap = new Drawing.Bitmap(image);
            using var png = new MemoryStream();
            bitmap.Save(png, ImageFormat.Png);
            if (!texture.LoadImage(png.ToArray())) throw new InvalidDataException("Cannot decode GIF frame.");
            current = index;
            return texture;
        }

        public void Dispose()
        {
            if (texture) UnityEngine.Object.DestroyImmediate(texture);
            image?.Dispose();
            stream.Dispose();
        }

        [MenuItem("Tools/Combo Test/Load Reference GIF", true)]
        private static bool Available() => EditorApplication.isPlaying && UnityEngine.Object.FindFirstObjectByType<MotionComparison>();

        [MenuItem("Tools/Combo Test/Load Reference GIF")]
        private static void Load()
        {
            string path = EditorUtility.OpenFilePanel("Load reference GIF", "", "gif");
            if (string.IsNullOrEmpty(path)) return;
            var next = new ReferenceGif(path);
            loaded?.Dispose();
            loaded = next;
            var player = UnityEngine.Object.FindFirstObjectByType<MotionComparison>();
            player.ReferenceFrame = loaded.At;
            player.layout = MotionComparison.Layout.Triple;
            EditorApplication.playModeStateChanged -= Cleanup;
            EditorApplication.playModeStateChanged += Cleanup;
        }

        private static void Cleanup(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingPlayMode) return;
            loaded?.Dispose();
            loaded = null;
            EditorApplication.playModeStateChanged -= Cleanup;
        }
    }
}
#endif
