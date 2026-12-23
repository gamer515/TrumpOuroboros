using UnityEngine;

namespace ComboTest
{
    [RequireComponent(typeof(ComboPlayer))]
    public sealed class ComboControls : MonoBehaviour
    {
        private ComboPlayer player;
        private Camera view;
        private Rect originalViewport;
        private static readonly Color Bar = new Color32(26, 34, 49, 255);
        private static readonly Color Active = new Color32(91, 221, 193, 255);
        private static readonly float[] Speeds = { 0.25f, 0.5f, 1f };
        private static readonly string[] SpeedLabels = { "0.25x", "0.5x", "1x" };
        private const float Width = 760, Height = 78;
        private float Scale => Mathf.Min(1.4f, Mathf.Min(Screen.width / Width, Screen.height / 440f));

        private void OnEnable()
        {
            player = GetComponent<ComboPlayer>();
            view = Camera.main;
            if (view) originalViewport = view.rect;
        }

        private void LateUpdate()
        {
            if (!view || Screen.height == 0) return;
            float bottom = Height * Scale / Screen.height;
            view.rect = new Rect(0, bottom, 1, 1 - bottom);
        }

        private void OnDisable()
        {
            if (view) view.rect = originalViewport;
        }

        private void OnGUI()
        {
            float scale = Scale;
            float left = (Screen.width - Width * scale) / 2;
            var matrix = GUI.matrix;
            var color = GUI.color;
            GUI.color = Bar;
            GUI.DrawTexture(new Rect(0, Screen.height - Height * scale, Screen.width, Height * scale), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.matrix = Matrix4x4.TRS(new Vector3(left, Screen.height - Height * scale), Quaternion.identity, new Vector3(scale, scale, 1));

            GUI.Label(new Rect(16, 6, 205, 24), $"{player.Seconds:0.00} s    |    {player.Frame:000} / {player.LastFrame}");
            GUI.changed = false;
            float seek = GUI.HorizontalSlider(new Rect(188, 11, 554, 20), player.Seconds, 0, player.Duration);
            if (GUI.changed)
            {
                player.SetPlaying(false);
                player.Evaluate(seek);
            }

            if (Button(16, 86, player.Playing ? "Pause" : "Play", player.Playing)) player.SetPlaying(!player.Playing);
            if (Button(108, 78, "Restart")) player.Restart();
            if (Button(196, 56, "< Prev")) player.Step(-1);
            if (Button(258, 56, "Next >")) player.Step(1);
            for (int i = 0; i < Speeds.Length; i++)
                if (Button(345 + i * 61, 56, SpeedLabels[i], player.speed == Speeds[i])) player.speed = Speeds[i];
            if (Button(548, 80, player.loop ? "Loop on" : "Loop off", player.loop)) player.loop = !player.loop;
            if (Button(635, 108, player.followCamera ? "Camera on" : "Camera off", player.followCamera))
                player.followCamera = !player.followCamera;
            GUI.matrix = matrix;
        }

        private static bool Button(float x, float width, string text, bool active = false)
        {
            var previous = GUI.backgroundColor;
            if (active) GUI.backgroundColor = Active;
            bool clicked = GUI.Button(new Rect(x, 34, width, 32), text);
            GUI.backgroundColor = previous;
            return clicked;
        }
    }
}
