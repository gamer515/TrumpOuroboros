using UnityEngine;
using Pose = ComboTest.ComboData.Pose;

namespace ComboTest.Skeletal
{
    // Semantic slot lookup is cached once when reading the source rig.
    internal sealed class MotionSampler
    {
        private readonly ComboData clip;
        private readonly MotionLibrary library;
        private readonly Pose[] buffer;
        private readonly Rig rig;
        private readonly int torso, head, scarfNear, scarfFar, pack;
        public Pose Hero, Target;
        public Pose[] Parts { get; }
        public float SourceFrame { get; private set; }
        public float Strike, Hold, Carry, Grab, FootLock, Settle, LiftOff, PlantX;
        public float Gait, Stride, Gesture;
        public int Fps => clip.fps;

        public MotionSampler(MotionLibrary library, Rig rig, ComboData clip)
        {
            this.library = library;
            this.rig = rig;
            this.clip = clip;
            Parts = new Pose[rig.parts.Length];
            buffer = new Pose[Parts.Length];
            torso = Index("Torso");
            head = Index("Head");
            scarfNear = Index("ScarfNear");
            scarfFar = Index("ScarfFar");
            pack = Index("BackpackRear");
        }

        public int Index(string id)
        {
            int i = System.Array.FindIndex(rig.parts, p => p.id == id);
            if (i < 0) throw new System.ArgumentException("Missing slot " + id);
            return i;
        }

        // Monotone cubic tangents preserve impact extrema and avoid overshooting a plant.
        private static float Spline(float p, float a, float b, float n, float t)
        {
            float d = b - a;
            float left = (a - p) * d > 0 ? 2 * (a - p) * d / (b - p) : 0;
            float right = (n - b) * d > 0 ? 2 * (n - b) * d / (n - a) : 0;
            return a + t * (left + t * (3 * d - 2 * left - right + t * (left + right - 2 * d)));
        }

        private static Pose Interpolate(Pose p, Pose a, Pose b, Pose n, float t, bool continuous)
        {
            if (!continuous)
            {
                p.z = a.z + Mathf.DeltaAngle(a.z, p.z);
                b.z = a.z + Mathf.DeltaAngle(a.z, b.z);
                n.z = b.z + Mathf.DeltaAngle(b.z, n.z);
            }
            a.x = Spline(p.x, a.x, b.x, n.x, t);
            a.y = Spline(p.y, a.y, b.y, n.y, t);
            a.z = Spline(p.z, a.z, b.z, n.z, t);
            if (a.sx * b.sx > 0) a.sx = Spline(p.sx, a.sx, b.sx, n.sx, t);
            if (a.sy * b.sy > 0) a.sy = Spline(p.sy, a.sy, b.sy, n.sy, t);
            return a;
        }

        private static float Ease(float a, float b, float x) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        private static float Window(Vector2Int span, float frame, float fadeIn, float fadeOut) =>
            Ease(span.x - fadeIn, span.x, frame) * (1 - Ease(span.y, span.y + fadeOut, frame));

        private float AngleAt(int index, float frame)
        {
            float f = Mathf.Clamp(frame, 0, clip.frames.Length - 1);
            int i = (int)f;
            return Mathf.LerpAngle(clip.frames[i].poses[index].z,
                clip.frames[Mathf.Min(i + 1, clip.frames.Length - 1)].poses[index].z, f - i);
        }

        public void Evaluate(MotionSequence sequence, float seconds)
        {
            int index = sequence.Locate(seconds, out float local);
            Motion motion = sequence.Steps[index];
            if (index > 0 && local < library.blendFrames)
            {
                var last = sequence.Steps[index - 1];
                if (last.type != MotionType.Recorded || motion.type != MotionType.Recorded ||
                    last.first + last.frames != motion.first)
                {
                    Sample(last, last.frames - 1);
                    System.Array.Copy(Parts, buffer, Parts.Length);
                    var oldHero = Hero;
                    var oldTarget = Target;
                    float oldStrike = Strike, oldHold = Hold, oldCarry = Carry, oldGrab = Grab;
                    float oldLock = FootLock, oldSettle = Settle, oldX = PlantX, oldLift = LiftOff;
                    float oldStride = Stride, oldGait = Gait, oldGesture = Gesture;
                    Sample(motion, local);
                    float t = Ease(0, Mathf.Min(library.blendFrames, motion.frames - 1), local);
                    Hero = Blend(oldHero, Hero, t);
                    Target = Blend(oldTarget, Target, t);
                    for (int i = 0; i < Parts.Length; i++) Parts[i] = Blend(buffer[i], Parts[i], t);
                    Strike = Mathf.Lerp(oldStrike, Strike, t);
                    Hold = Mathf.Lerp(oldHold, Hold, t);
                    Carry = Mathf.Lerp(oldCarry, Carry, t);
                    Grab = Mathf.Lerp(oldGrab, Grab, t);
                    FootLock = Mathf.Lerp(oldLock, FootLock, t);
                    Settle = Mathf.Lerp(oldSettle, Settle, t);
                    PlantX = Mathf.Lerp(oldX, PlantX, t);
                    Stride = Mathf.Lerp(oldStride, Stride, t);
                    Gesture = Mathf.Lerp(oldGesture, Gesture, t);
                    Gait = Mathf.LerpAngle(oldGait * Mathf.Rad2Deg, Gait * Mathf.Rad2Deg, t) * Mathf.Deg2Rad;
                    LiftOff = Mathf.Lerp(oldLift, LiftOff, t);
                    return;
                }
            }
            Sample(motion, local);
        }

        private static Pose Blend(Pose a, Pose b, float t)
        {
            var result = t < .5f ? a : b;
            result.x = Mathf.Lerp(a.x, b.x, t);
            result.y = Mathf.Lerp(a.y, b.y, t);
            result.z = Mathf.LerpAngle(a.z, b.z, t);
            result.sx = Mathf.Sign(result.sx) * Mathf.Lerp(Mathf.Abs(a.sx), Mathf.Abs(b.sx), t);
            result.sy = Mathf.Sign(result.sy) * Mathf.Lerp(Mathf.Abs(a.sy), Mathf.Abs(b.sy), t);
            return result;
        }

        private void Sample(Motion motion, float local)
        {
            bool recorded = motion.type == MotionType.Recorded;
            float f = recorded ? motion.Sample(local) : 0;
            f = Mathf.Clamp(f, 0, clip.frames.Length - 1);
            if (Mathf.Abs(f - Mathf.Round(f)) < .00002f) f = Mathf.Round(f);
            SourceFrame = f;
            int i = (int)f;
            var frames = clip.frames;
            var p = frames[Mathf.Max(i - 1, 0)];
            var a = frames[i];
            var b = frames[Mathf.Min(i + 1, frames.Length - 1)];
            var n = frames[Mathf.Min(i + 2, frames.Length - 1)];
            Hero = Interpolate(p.hero, a.hero, b.hero, n.hero, f - i, motion.continuousRotation);
            Target = Interpolate(p.target, a.target, b.target, n.target, f - i, motion.continuousRotation);
            for (int k = 0; k < Parts.Length; k++)
                Parts[k] = Interpolate(p.poses[k], a.poses[k], b.poses[k], n.poses[k], f - i, motion.continuousRotation);

            Stride = motion.type == MotionType.Run ? 1 : motion.type == MotionType.Walk ? .58f : 0;
            Gait = 2 * Mathf.PI * motion.timing.Evaluate(local / motion.frames);
            Gesture = motion.type == MotionType.Persuade ? .5f - .5f * Mathf.Cos(Gait) : 0;
            Grab = Window(library.grab, f, 4, 6);
            Hold = Window(library.pin, f, 6, 7);
            Carry = Window(library.lift, f, 5, 3);
            LiftOff = Ease(library.lift.x + 1, library.lift.x + 7, f);
            float pivotX = frames[Mathf.Clamp(library.pivot.x, 0, frames.Length - 1)].hero.x;
            PlantX = f < library.grab.x ? frames[0].hero.x :
                Mathf.Lerp(pivotX, frames[frames.Length - 1].hero.x, Ease(library.pivot.y, library.recovery, f));
            // A depth turn changes the facing sign in one sample. Keep the carried mass
            // above the pivot and ease the projected width independently from that sign.
            float turn = Window(library.pivot, f, 3, 3) * Carry;
            if (turn > 0)
            {
                Target.x = Mathf.Lerp(Target.x, Hero.x, .8f * turn);
                float level = frames[Mathf.Clamp(library.pivot.x, 0, frames.Length - 1)].target.z;
                Target.z = Mathf.LerpAngle(Target.z, level, .65f * turn);
                float width = Spline(Mathf.Abs(p.target.sy), Mathf.Abs(a.target.sy),
                    Mathf.Abs(b.target.sy), Mathf.Abs(n.target.sy), f - i);
                Target.sy = Mathf.Sign(Target.sy) * Mathf.Lerp(Mathf.Abs(Target.sy), .35f + .65f * width, turn);
            }
            FootLock = Mathf.Max(1 - Ease(library.grab.x - 12, library.grab.x - 8, f),
                Ease(library.lift.x - 2, library.lift.x + 3, f));
            Settle = Ease(library.recovery - 8, library.recovery + 10, f);
            float anticipation = 0;
            Strike = 0;
            foreach (var cue in clip.events)
            {
                if (cue.name != "Hit") continue;
                float phase = f - cue.frame;
                anticipation += Ease(-7, -3, phase) * (1 - Ease(-3, 0, phase));
                Strike += Ease(-2.6f, 0, phase) * (1 - Ease(1, 4, phase));
            }

            // Secondary motion is sampled from history in the clip, not from the last render.
            float lean = Parts[torso].z;
            float lag = Mathf.DeltaAngle(lean, AngleAt(torso, f - 2));
            Parts[torso].z += 5 * anticipation - 3 * Strike - 9 * Stride - 6 * Gesture;
            Parts[head].z += lag * .14f + 7 * Gesture;
            Parts[scarfNear].z = AngleAt(scarfNear, f - 1.6f) + .65f * lag + Stride * 12 * Mathf.Cos(Gait);
            Parts[scarfFar].z = AngleAt(scarfFar, f - 2.5f) + .44f * lag + Stride * 10 * Mathf.Cos(Gait - .5f);
            Parts[pack].z += .24f * lag;
            Hero.x += .075f * Strike - .055f * anticipation;
            Hero.y += .035f * anticipation - .04f * Strike + Stride * (.085f * Mathf.Abs(Mathf.Sin(Gait)) - .06f);
        }
    }
}
