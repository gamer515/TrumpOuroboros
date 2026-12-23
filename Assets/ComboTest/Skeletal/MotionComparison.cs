using UnityEngine;

namespace ComboTest.Skeletal
{
    // A single source clock drives both actors, the legacy player and the optional GIF.
    public sealed class MotionComparison : MotionPlayer
    {
        public ComboPlayer original;
        public Camera view;
        public enum Layout { Pair, Skeleton, Original, Triple }
        public Layout layout;
        public System.Func<float, Texture> ReferenceFrame;
        private ComboData data;
        private bool picker;
        private string[] names;
        private int selected;
        private readonly string[] speeds = { "0.25x", "0.5x", "1x", "2x" };
        private readonly float[] rates = { .25f, .5f, 1, 2 };
        private readonly string[] modes = { "Both", "Rig", "JSON", "+ GIF" };
        private float Bar => Mathf.Min(90, Screen.height * .27f);
        private int Columns => layout == Layout.Pair ? 2 : layout == Layout.Triple ? 3 : 1;

        protected override void Start()
        {
            original.Initialize(null);
            data = JsonUtility.FromJson<ComboData>(improved.library.motionJson.text);
            names = new string[improved.library.motions.Length + 1];
            names[0] = "Sequence";
            for (int i = 1; i < names.Length; i++) names[i] = improved.library.motions[i - 1].name;
            Select(0);
        }

        public void Select(int index)
        {
            selected = index;
            var ids = index == 0 ? improved.library.sequence : new[] { names[index] };
            SetSequence(ids);
        }

        protected override void Update()
        {
            if (playing) Advance(Time.unscaledDeltaTime);
            else Arrange();
        }

        public override void Seek(float seconds)
        {
            base.Seek(seconds);
            original.Evaluate(improved.SourceFrame / improved.Fps);
            Arrange();
        }

        private void Arrange()
        {
            original.gameObject.SetActive(layout != Layout.Skeleton);
            improved.gameObject.SetActive(layout != Layout.Original);
            float f = improved.SourceFrame;
            var a = data.frames[(int)f].camera;
            var b = data.frames[Mathf.Min((int)f + 1, data.frames.Length - 1)].camera;
            float t = f - (int)f;
            float bottom = Bar / Mathf.Max(1, Screen.height);
            view.rect = new Rect(0, bottom, 1, 1 - bottom);
            view.transform.position = new Vector3(Mathf.Lerp(a.x, b.x, t), Mathf.Lerp(a.y, b.y, t), -10);
            view.orthographicSize = Mathf.Lerp(a.size, b.size, t) * Mathf.Max(1, Columns * (16f / 9) / view.aspect);
            float width = 2 * view.aspect * view.orthographicSize / Columns;
            original.transform.localPosition = Vector3.left * ((Columns - 1) * .5f * width);
            improved.transform.localPosition = Vector3.right * (Columns == 2 ? .5f * width : 0);
        }

        private static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void OnGUI()
        {
            if (Sequence == null) return;
            float w = Screen.width, h = Screen.height - Bar, cell = w / Columns;
            var ink = new Color(.09f, .115f, .16f);
            if (Columns == 3)
            {
                var area = new Rect(2 * cell, 0, cell, h);
                Fill(area, ink);
                var texture = ReferenceFrame?.Invoke(improved.SourceFrame / improved.Fps);
                if (texture) GUI.DrawTexture(area, texture, ScaleMode.ScaleToFit);
                else GUI.Label(new Rect(area.x + 10, h * .45f, cell - 20, 60), "Tools > Combo Test > Load Reference GIF");
            }
            for (int i = 0; i < Columns; i++)
            {
                if (i > 0) Fill(new Rect(i * cell, 0, 1, h), new Color(0, 0, 0, .2f));
                string caption = i == 2 ? "GIF" : i == 1 || layout == Layout.Skeleton ? "SKELETAL IK" : "JSON";
                Fill(new Rect(i * cell + 8, 8, 106, 24), ink);
                GUI.Label(new Rect(i * cell + 16, 9, 98, 23), caption);
            }
            Fill(new Rect(0, h, w, Bar), ink);
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(0, h, 0), Quaternion.identity,
                new Vector3(Mathf.Min(1, w / 850), Bar / 90, 1));
            float width = Mathf.Max(w, 850);
            int step = Sequence.Locate(Seconds, out _);
            GUI.Label(new Rect(14, 5, 295, 24), $"{Sequence.Steps[step].name}    {Seconds:F2}s    Frame {Frame} / {Sequence.Length - 1}");
            float seek = GUI.HorizontalSlider(new Rect(310, 12, width - 330, 20), Seconds, 0, Sequence.Duration);
            if (!Mathf.Approximately(seek, Seconds)) { playing = false; Seek(seek); }
            if (GUI.Button(new Rect(12, 38, 65, 34), playing ? "Pause" : "Play"))
            {
                if (Seconds >= Sequence.Duration) Seek(0);
                playing = !playing;
            }
            if (GUI.Button(new Rect(82, 38, 44, 34), "-1")) Step(-1);
            if (GUI.Button(new Rect(130, 38, 44, 34), "+1")) Step(1);
            if (GUI.Button(new Rect(178, 38, 55, 34), "Reset")) Seek(0);
            loop = GUI.Toggle(new Rect(244, 45, 60, 26), loop, "Loop");
            int rate = GUI.Toolbar(new Rect(308, 38, 196, 34), System.Array.IndexOf(rates, speed), speeds);
            if (rate >= 0) speed = rates[rate];
            layout = (Layout)GUI.Toolbar(new Rect(518, 38, 206, 34), (int)layout, modes);
            if (GUI.Button(new Rect(738, 38, width - 752, 34), names[selected] + "  ^")) picker = !picker;
            if (picker)
            {
                int rows = Mathf.CeilToInt(names.Length / 7f);
                var menu = new Rect(12, -rows * 36 - 8, width - 24, rows * 36);
                Fill(menu, ink);
                int choice = GUI.SelectionGrid(menu, selected, names, 7);
                if (choice != selected) { picker = false; Select(choice); }
            }
            GUI.matrix = matrix;
        }
    }
}
