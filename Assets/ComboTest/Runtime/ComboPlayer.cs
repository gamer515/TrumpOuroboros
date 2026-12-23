using System;
using UnityEngine;

namespace ComboTest
{
    public sealed class ComboPlayer : MonoBehaviour
    {
        [SerializeField] private TextAsset rigJson, comboJson;
        [SerializeField] private Transform hero, target;
        [SerializeField] private SpriteRenderer[] parts;
        [SerializeField] private SpriteRenderer replacement;
        [Header("Playback")]
        public bool loop = true;
        public bool followCamera = true;
        [Range(0.25f, 1f)] public float speed = 1;
        [Header("Target override")]
        public Sprite targetSprite;
        [Min(0.01f)] public float targetHeight = 3;
        public Vector2 centerOffset;

        private Rig rig;
        private ComboData data;
        private Camera view;
        private int bodyIndex;
        private double time;
        private ComboData.CameraPose cameraPose;

        public bool Playing { get; private set; }
        public float Seconds => (float)time;
        public int Frame { get; private set; }
        public int LastFrame => data.frames.Length - 1;
        public float Duration => data.duration;
        public event Action<ComboData.Cue> CueReached;

        // Serialized references keep the rig in source order across prefab reloads.
        public void Bind(TextAsset rigAsset, TextAsset clipAsset, Transform heroRoot,
            Transform targetRoot, SpriteRenderer[] renderers, SpriteRenderer substitute)
        {
            rigJson = rigAsset;
            comboJson = clipAsset;
            hero = heroRoot;
            target = targetRoot;
            parts = renderers;
            replacement = substitute;
        }

        private void Awake()
        {
            Initialize(Camera.main);
            Evaluate(0);
        }

        public void Initialize(Camera sceneCamera)
        {
            view = sceneCamera;
            rig = JsonUtility.FromJson<Rig>(rigJson.text);
            data = JsonUtility.FromJson<ComboData>(comboJson.text);
            data.Validate(rig);
            bodyIndex = Array.FindIndex(rig.parts, p => p.id == "DummyBody");
            if (parts.Length != rig.parts.Length || !hero || !target || !replacement)
                throw new InvalidOperationException("Incomplete combo prefab. Run Tools/Combo Test/Build Demo.");
            for (int i = 0; i < parts.Length; i++)
                if (!parts[i] || !parts[i].sprite || parts[i].name != rig.parts[i].id)
                    throw new InvalidOperationException($"Rig binding mismatch at {i}.");
            cameraPose = data.frames[0].camera;
        }

        private void Start() => Restart();

        private void Update()
        {
            if (Playing) Advance(Time.deltaTime * speed);
            else ApplyPose();
        }

        public void Restart()
        {
            Playing = true;
            Evaluate(0);
            Emit(-1, 0);
        }

        public void SetPlaying(bool play)
        {
            if (play && time >= data.duration) Restart();
            else Playing = play;
        }

        public void Step(int direction)
        {
            Playing = false;
            Evaluate((float)Mathf.Clamp(Frame + direction, 0, LastFrame) / data.fps);
        }

        public void Evaluate(float timeSeconds)
        {
            time = Mathf.Clamp(timeSeconds, 0, data.duration);
            ApplyPose();
        }

        public void Advance(double delta)
        {
            if (!Playing || delta <= 0 || !double.IsFinite(delta)) return;
            while (delta >= data.duration - time)
            {
                double remaining = data.duration - time;
                Emit(time, data.duration);
                if (!loop)
                {
                    time = data.duration;
                    Playing = false;
                    ApplyPose();
                    return;
                }
                delta -= remaining;
                time = 0;
                Emit(-1, 0);
            }
            double next = time + delta;
            Emit(time, next);
            time = next;
            ApplyPose();
        }

        private void Emit(double after, double through)
        {
            int previous = SampleIndex(after);
            int current = SampleIndex(through);
            if (current == previous) return;
            foreach (var cue in data.events)
            {
                if (cue.frame > current) break;
                if (cue.frame > previous) CueReached?.Invoke(cue);
            }
        }

        // Both event dispatch and rendering must agree after a float seek to e.g. 3.55 s.
        private double SamplePosition(double seconds)
        {
            double position = seconds * data.fps;
            double nearest = Math.Round(position);
            return Math.Abs(position - nearest) < 0.00001 ? nearest : position;
        }

        private int SampleIndex(double seconds) => (int)Math.Floor(SamplePosition(seconds));

        private void ApplyPose()
        {
            double sample = Math.Min(SamplePosition(time), LastFrame);
            Frame = (int)sample;
            float t = (float)(sample - Frame);
            var a = data.frames[Frame];
            var b = data.frames[Mathf.Min(Frame + 1, LastFrame)];
            a.hero.Apply(hero, b.hero, t);
            a.target.Apply(target, b.target, t);
            for (int i = 0; i < parts.Length; i++)
            {
                var pose = a.poses[i];
                var renderer = parts[i];
                pose.Apply(renderer.transform, b.poses[i], t);
                renderer.enabled = pose.visible && !(targetSprite && rig.parts[i].parent == "Target");
                renderer.sortingOrder = pose.order;
            }
            ApplyTarget(a.poses[bodyIndex]);
            if (followCamera)
            {
                cameraPose.x = Mathf.Lerp(a.camera.x, b.camera.x, t);
                cameraPose.y = Mathf.Lerp(a.camera.y, b.camera.y, t);
                cameraPose.size = Mathf.Lerp(a.camera.size, b.camera.size, t);
            }
            if (view)
            {
                view.transform.position = new Vector3(cameraPose.x, cameraPose.y, -10);
                view.orthographicSize = cameraPose.size * Mathf.Max(1, (16f / 9f) / view.aspect);
            }
        }

        private void ApplyTarget(ComboData.Pose body)
        {
            replacement.enabled = targetSprite && body.visible;
            replacement.sprite = targetSprite;
            replacement.sortingOrder = body.order;
            if (!targetSprite) return;
            var bounds = targetSprite.bounds;
            float scale = targetHeight / bounds.size.y;
            replacement.transform.localScale = new Vector3(scale, scale, 1);
            replacement.transform.localPosition = (Vector3)centerOffset - bounds.center * scale;
        }
    }
}
