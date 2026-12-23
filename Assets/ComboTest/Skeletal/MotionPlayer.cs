using UnityEngine;

namespace ComboTest.Skeletal
{
    // Standalone player. No camera, legacy prefab, GUI or Animator required.
    public class MotionPlayer : MonoBehaviour
    {
        [Tooltip("Defaults to the BodyRig on this object.")]
        public BodyRig improved;
        public bool playing = true, loop = true;
        [Range(.05f, 3)] public float speed = 1;
        public MotionSequence Sequence { get; private set; }
        public float Seconds { get; private set; }
        public int Frame => Mathf.Min(Sequence.Length - 1, Mathf.FloorToInt(Seconds * Sequence.Fps + .00002f));

        protected virtual void Awake()
        {
            if (!improved) improved = GetComponent<BodyRig>();
            improved.Initialize();
        }

        protected virtual void Start()
        {
            if (Sequence == null) SetSequence(improved.library.sequence);
        }

        public void SetSequence(params string[] ids)
        {
            Sequence = new MotionSequence(improved.library, improved.Fps, ids);
            foreach (var step in Sequence.Steps)
                if (step.type == MotionType.Recorded && (step.first < 0 || step.first + step.frames > improved.SourceCount))
                    throw new System.ArgumentOutOfRangeException(nameof(ids), step.name + " exceeds the JSON recording.");
            Seek(0);
        }

        public void Step(int direction)
        {
            playing = false;
            Seek(Mathf.Clamp(Frame + direction, 0, Sequence.Length - 1) / (float)Sequence.Fps);
        }

        public void Advance(float delta)
        {
            if (!playing || !float.IsFinite(delta) || delta <= 0) return;
            float time = Seconds + delta * speed;
            if (time >= Sequence.Duration)
            {
                if (loop) time %= Sequence.Duration;
                else playing = false;
            }
            Seek(time);
        }

        protected virtual void Update() => Advance(Time.deltaTime);

        public virtual void Seek(float seconds)
        {
            Seconds = Mathf.Clamp(seconds, 0, Sequence.Duration);
            improved.Evaluate(Sequence, Seconds);
        }
    }
}
