using System;
using UnityEngine;

namespace ComboTest.Skeletal
{
    public enum MotionType { Recorded, Walk, Run, Persuade }

    [Serializable]
    public sealed class Motion
    {
        public string name;
        public MotionType type;
        [Min(0)] public int first;
        [Min(1)] public int frames;
        [Tooltip("Preserve authored, unwrapped Z angles instead of choosing the shortest arc.")]
        public bool continuousRotation;
        public AnimationCurve timing = AnimationCurve.Linear(0, 0, 1, 1);

        public float Sample(float local)
        {
            float progress = Mathf.Clamp01(local / frames);
            return first + frames * Mathf.Clamp01(timing.Evaluate(progress));
        }
    }

    [CreateAssetMenu(menuName = "Combo Test/Motion library")]
    public sealed class MotionLibrary : ScriptableObject
    {
        public TextAsset rigJson, motionJson;
        public Motion[] motions;
        public string[] sequence;
        [Min(0)] public int blendFrames = 4;
        [Header("Contact and plant windows in source frames")]
        public Vector2Int grab = new Vector2Int(33, 48);
        public Vector2Int pin = new Vector2Int(54, 110);
        public Vector2Int lift = new Vector2Int(117, 159);
        public Vector2Int pivot = new Vector2Int(134, 156);
        public int recovery = 178;

        public Motion Find(string id)
        {
            foreach (var motion in motions)
                if (motion.name == id) return motion;
            throw new ArgumentException($"Missing motion '{id}' in {name}.");
        }
    }

    // A sequence is compiled once. Seeking does not depend on a previously played pose.
    public sealed class MotionSequence
    {
        public readonly Motion[] Steps;
        public readonly int Length;
        public readonly int Fps;
        public float Duration => (float)Length / Fps;

        public MotionSequence(MotionLibrary library, int fps, string[] ids)
        {
            Fps = fps;
            if (ids == null || ids.Length == 0) throw new ArgumentException("Empty sequence.");
            Steps = new Motion[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                var step = library.Find(ids[i]);
                if (step.frames < 1) throw new ArgumentException($"Invalid duration: {step.name}");
                Steps[i] = step;
                Length += step.frames;
            }
        }

        public int Locate(float seconds, out float local)
        {
            local = Mathf.Clamp(seconds * Fps, 0, Length);
            int i = 0;
            while (i < Steps.Length - 1 && local >= Steps[i].frames)
                local -= Steps[i++].frames;
            if (i == Steps.Length - 1 && Steps[i].type == MotionType.Recorded)
                local = Mathf.Min(local, Steps[i].frames - 1);
            return i;
        }
    }
}
