using System;
using System.Collections.Generic;
using UnityEngine;

namespace ComboTest
{
    [Serializable]
    public sealed class Rig
    {
        public int ppu;
        public Part[] parts;
        public Anchor[] anchors;

        [Serializable]
        public sealed class Part
        {
            public string id, parent, file;
            public int width, height;
            public float pivotX, pivotY;
        }

        [Serializable]
        public struct Anchor
        {
            public string id;
            public float x, y;
        }
    }

    [Serializable]
    public sealed class ComboData
    {
        public int fps;
        public float duration;
        public Cue[] events;
        public Sample[] frames;

        [Serializable]
        public struct Cue
        {
            public string name;
            public int frame;
        }

        [Serializable]
        public sealed class Sample
        {
            public Pose hero, target;
            public CameraPose camera;
            public Pose[] poses;
        }

        [Serializable]
        public struct CameraPose
        {
            public float x, y, size;
        }

        [Serializable]
        public struct Pose
        {
            public float x, y, z, sx, sy;
            public int order;
            public bool visible;

            public void Apply(Transform node, Pose next, float t)
            {
                node.SetLocalPositionAndRotation(
                    new Vector3(Mathf.Lerp(x, next.x, t), Mathf.Lerp(y, next.y, t), 0),
                    Quaternion.Euler(0, 0, Mathf.LerpAngle(z, next.z, t)));
                node.localScale = new Vector3(Scale(sx, next.sx, t), Scale(sy, next.sy, t), 1);
            }

            // Mirroring changes at the next sample, never by shrinking through zero.
            private static float Scale(float a, float b, float t) =>
                Mathf.Sign(a) == Mathf.Sign(b) ? Mathf.Lerp(a, b, t) : a;
        }

        public void Validate(Rig rig)
        {
            if (rig.ppu <= 0 || rig.parts == null || rig.anchors == null || fps <= 0 ||
                frames == null || frames.Length == 0 || !Mathf.Approximately(duration * fps, frames.Length))
                throw new InvalidOperationException("Invalid rig or clip timing.");

            var ids = new HashSet<string>();
            foreach (var part in rig.parts)
            {
                if (!ids.Add(part.id) || (part.parent != "Hero" && part.parent != "Target") ||
                    part.file != $"Sprites/{part.parent}/{part.id}.png" || part.id.Contains("/") || part.id.Contains("\\"))
                    throw new InvalidOperationException($"Invalid rig part: {part.id}");
            }
            if (!ids.Contains("DummyBody")) throw new InvalidOperationException("Missing DummyBody.");
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i].poses?.Length != rig.parts.Length || frames[i].camera.size <= 0)
                    throw new InvalidOperationException($"Invalid frame {i}.");
            }
            int previous = -1;
            foreach (var cue in events)
            {
                if (cue.frame < 0 || cue.frame < previous || cue.frame >= frames.Length)
                    throw new InvalidOperationException($"Invalid event frame: {cue.frame}");
                previous = cue.frame;
            }
        }
    }
}
