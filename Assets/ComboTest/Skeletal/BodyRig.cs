using System;
using System.Collections.Generic;
using UnityEngine;
using Pose = ComboTest.ComboData.Pose;

namespace ComboTest.Skeletal
{
    public sealed class BodyRig : MonoBehaviour
    {
        public CharacterProfile profile;
        public MotionLibrary library;
        public Material spriteMaterial;
        [HideInInspector] public Transform character, target;
        [HideInInspector] public Transform[] anchors;
        [HideInInspector] public SpriteRenderer[] visuals;
        [HideInInspector] public SpriteRenderer replacement;
        private MotionSampler sampler;
        private Rig rig;
        private Transform pelvis, spine, chest, neck, head, scarf, backpack;
        private int torsoSlot, headSlot, packSlot, bodySlot;
        private readonly Limb[] arms = new Limb[2], legs = new Limb[2];
        private readonly Vector2[] shoulders = new Vector2[2];
        private readonly Vector2[] contacts = new Vector2[2];
        private readonly Vector2[] feet = new Vector2[2];
        public float SourceFrame => sampler.SourceFrame;
        public int Fps => sampler.Fps;
        public int SourceCount { get; private set; }

        private sealed class Limb
        {
            public Transform upper, lower, tip;
            public int upperSlot, lowerSlot, tipSlot;
        }

        private static Transform Joint(Transform parent, string id)
        {
            var joint = parent.Find(id);
            if (joint) return joint;
            joint = new GameObject(id).transform;
            joint.SetParent(parent, false);
            return joint;
        }

        // Bind by semantic slot, never by file sorting order. Build once during authoring.
        public void Initialize()
        {
            rig = JsonUtility.FromJson<Rig>(library.rigJson.text);
            var clip = JsonUtility.FromJson<ComboData>(library.motionJson.text);
            clip.Validate(rig);
            SourceCount = clip.frames.Length;
            sampler = new MotionSampler(library, rig, clip);
            character = Joint(transform, "Root");
            target = Joint(transform, "Target");
            pelvis = Joint(character, "Pelvis");
            spine = Joint(pelvis, "Spine");
            chest = Joint(spine, "Chest");
            neck = Joint(chest, "Neck");
            head = Joint(neck, "Head");
            scarf = Joint(chest, "Scarf");
            backpack = Joint(chest, "Backpack");
            torsoSlot = sampler.Index("Torso");
            headSlot = sampler.Index("Head");
            packSlot = sampler.Index("BackpackRear");
            bodySlot = sampler.Index("DummyBody");
            var parents = new Dictionary<string, Transform>
            {
                ["Hips"] = pelvis, ["Torso"] = spine, ["Head"] = head, ["HeadBack"] = head,
                ["ScarfNear"] = scarf, ["ScarfFar"] = scarf, ["BackpackRear"] = backpack
            };
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "Left" : "Right";
                string suffix = i == 0 ? "Near" : "Far";
                arms[i] = Chain(chest, side, suffix, "UpperArm", "Forearm", "Hand", "Fist", parents);
                legs[i] = Chain(pelvis, side, suffix, "Thigh", "Shin", "Foot", "Boot", parents);
                parents.Add("Shorts" + suffix, legs[i].upper);
            }
            string[] names = { "ChestPoint", "HeadPoint", "LeftGripPoint", "RightGripPoint", "BodyCenter", "GroundPoint" };
            anchors = new Transform[names.Length];
            for (int i = 0; i < names.Length; i++) anchors[i] = Joint(target, names[i]);
            var art = new Dictionary<string, Sprite>();
            foreach (var entry in profile.artwork) art.Add(entry.slot, entry.sprite);
            visuals = new SpriteRenderer[rig.parts.Length];
            for (int i = 0; i < visuals.Length; i++)
            {
                var part = rig.parts[i];
                var parent = part.parent == "Target" ? target : parents[part.id];
                var image = RendererAt(parent, part.id + "Art");
                image.sprite = art[part.id];
                if (!image.sprite) throw new InvalidOperationException("Missing sprite " + part.id);
                visuals[i] = image;
            }
            replacement = RendererAt(target, "Replacement");
        }

        private SpriteRenderer RendererAt(Transform parent, string id)
        {
            var node = Joint(parent, id);
            if (!node.TryGetComponent<SpriteRenderer>(out var renderer))
                renderer = node.gameObject.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = spriteMaterial;
            return renderer;
        }

        private Limb Chain(Transform parent, string side, string suffix, string top, string bottom,
            string end, string endArt, Dictionary<string, Transform> parents)
        {
            var upper = Joint(parent, side + top);
            var lower = Joint(upper, side + bottom);
            var tip = Joint(lower, side + end);
            parents.Add(top + suffix, upper);
            parents.Add(bottom + suffix, lower);
            parents.Add(endArt + suffix, tip);
            return new Limb
            {
                upper = upper, lower = lower, tip = tip,
                upperSlot = sampler.Index(top + suffix), lowerSlot = sampler.Index(bottom + suffix),
                tipSlot = sampler.Index(endArt + suffix)
            };
        }

        private static Vector2 XY(Pose pose) => new Vector2(pose.x, pose.y);
        private static Quaternion Z(float angle) => Quaternion.Euler(0, 0, angle);
        private static Vector2 Rotate(Vector2 v, float angle) => Z(angle) * v;
        private static float Angle(Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        private Vector2 Local(Transform tr) => character.InverseTransformPoint(tr.position);

        public void Evaluate(MotionSequence sequence, float seconds)
        {
            sampler.Evaluate(sequence, seconds);
            var pose = sampler.Parts;
            var hero = sampler.Hero;
            character.SetLocalPositionAndRotation(XY(hero), Z(hero.z));
            character.localScale = new Vector3(Mathf.Sign(hero.sx), 1, 1);
            float lean = pose[torsoSlot].z;
            pelvis.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            spine.SetLocalPositionAndRotation(Vector3.zero, Z(lean));
            chest.localPosition = Vector3.up * profile.chestHeight;
            neck.localPosition = Vector3.up * profile.neckHeight;
            head.localRotation = Z(Mathf.DeltaAngle(lean, pose[headSlot].z));
            scarf.localPosition = profile.scarf;
            backpack.localPosition = Vector3.down * profile.chestHeight;
            backpack.localRotation = Z(Mathf.DeltaAngle(lean, pose[packSlot].z));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                float raised = sampler.LiftOff * sampler.Carry;
                arms[i].upper.localPosition = new Vector2(side * (profile.shoulderWidth * .5f + .13f * raised),
                    .32f * raised);
                shoulders[i] = Local(arms[i].upper);
                legs[i].upper.localPosition = new Vector2(side * profile.hipWidth * .5f, -profile.hipDrop + i * .05f);
            }
            PlantFeet();
            ApplyArt(lean);
            PositionTarget();
            for (int i = 0; i < 2; i++)
            {
                Arm(i, lean);
                Leg(i);
            }
        }

        private void ApplyArt(float lean)
        {
            for (int i = 0; i < visuals.Length; i++)
            {
                var renderer = visuals[i];
                var pose = sampler.Parts[i];
                var part = rig.parts[i];
                bool dummy = part.parent == "Target";
                renderer.sortingOrder = pose.order;
                renderer.enabled = pose.visible && !(dummy && profile.targetOverride);
                if (dummy) pose.Apply(renderer.transform, pose, 0);
                else if (part.id == "ScarfNear" || part.id == "ScarfFar")
                    renderer.transform.localRotation = Z(Mathf.DeltaAngle(lean, pose.z));
                else if (part.id == "ShortsNear" || part.id == "ShortsFar")
                    renderer.transform.localRotation = Z(90);
            }
            replacement.enabled = profile.targetOverride != null;
            replacement.sprite = profile.targetOverride;
            replacement.sortingOrder = visuals[bodySlot].sortingOrder;
            if (!replacement.enabled) return;
            var bounds = replacement.sprite.bounds;
            float scale = 2 * Mathf.Abs(profile.groundPoint.y - profile.bodyCenter.y) / bounds.size.y;
            replacement.transform.localScale = new Vector3(scale, scale, 1);
            replacement.transform.localPosition = (Vector3)profile.bodyCenter - bounds.center * scale;
        }

        private void PositionTarget()
        {
            var pose = sampler.Target;
            anchors[0].localPosition = profile.chestPoint;
            anchors[1].localPosition = profile.headPoint;
            anchors[2].localPosition = profile.leftGripPoint;
            anchors[3].localPosition = profile.rightGripPoint;
            anchors[4].localPosition = profile.bodyCenter;
            anchors[5].localPosition = profile.groundPoint;
            float scale = profile.targetScale;
            target.localScale = new Vector3(pose.sx * scale, pose.sy * scale, 1);
            target.SetLocalPositionAndRotation(XY(pose), Z(pose.z));
            // Compensate for a different target size at its current support point.
            float standing = Mathf.Clamp01(1 - Mathf.Abs(Mathf.DeltaAngle(pose.z, 0)) / 90);
            float support = Mathf.Lerp(.63f, -profile.groundPoint.y, standing);
            target.localPosition += Vector3.up * ((scale - 1) * support * (1 - sampler.Carry * sampler.LiftOff));

            // Project the held body into the intersection of both reachable discs.
            float weight = Mathf.Max(sampler.Carry, sampler.Grab, sampler.Hold, sampler.Strike);
            if (weight <= 0) return;
            Vector2 desired = Local(target);
            Vector2 fitted = desired;
            var chestPoint = Local(anchors[0]);
            var headPoint = Local(anchors[1]);
            contacts[0] = Vector2.Lerp(chestPoint, Local(anchors[2]), sampler.Carry);
            contacts[1] = Vector2.Lerp(headPoint, Local(anchors[3]), sampler.Carry);
            // Pass either side of the shoulders, outside the IK singularity during the lift.
            var midpoint = (contacts[0] + contacts[1] - shoulders[0] - shoulders[1]) * .5f;
            float align = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.42f, 1.2f, Mathf.Abs(midpoint.y)));
            fitted.x -= midpoint.x * align * sampler.Carry;
            float reach = profile.upperArm + profile.forearm + profile.knuckles - .004f;
            for (int iteration = 0; iteration < 8; iteration++)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (ContactWeight(i) <= 0) continue;
                    Vector2 delta = contacts[i] + (fitted - desired) - shoulders[i];
                    float inner = Mathf.Abs(profile.upperArm - profile.forearm - profile.knuckles) + .005f;
                    float length = Mathf.Clamp(delta.magnitude, inner, reach);
                    Vector2 direction = delta.sqrMagnitude < 1e-9f ? Vector2.down : delta.normalized;
                    fitted += direction * length - delta;
                }
            }
            Vector2 correction = (fitted - desired) * weight;
            target.position = character.TransformPoint(desired + correction);
            contacts[0] += correction;
            contacts[1] += correction;
        }

        private float ContactWeight(int side) => Mathf.Max(sampler.Carry,
            Mathf.Max(sampler.Grab, side == 0 ? sampler.Strike : sampler.Hold));

        // Analytic planar two-link IK. Endpoint distance is clamped, never the bone scale.
        private static void Solve(Vector2 delta, float upper, float lower, float bend,
            out float topAngle, out float bottomAngle)
        {
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + .0001f, upper + lower);
            float cosine = (upper * upper + distance * distance - lower * lower) / (2 * upper * distance);
            topAngle = Angle(delta) - bend * Mathf.Acos(Mathf.Clamp(cosine, -1, 1)) * Mathf.Rad2Deg;
            bottomAngle = Angle(delta.normalized * distance - Rotate(Vector2.right * upper, topAngle));
        }

        private void Arm(int i, float lean)
        {
            var arm = arms[i];
            float top = sampler.Parts[arm.upperSlot].z;
            float lower = sampler.Parts[arm.lowerSlot].z;
            float swing = Mathf.Cos(sampler.Gait) * (i == 0 ? 1 : -1);
            top = Mathf.LerpAngle(top, -100 + 44 * swing, sampler.Stride);
            lower = Mathf.LerpAngle(lower, -22 + 36 * swing, sampler.Stride);
            if (i == 0)
            {
                top = Mathf.LerpAngle(top, -28, sampler.Gesture);
                lower = Mathf.LerpAngle(lower, 66, sampler.Gesture);
            }

            float contact = ContactWeight(i);
            if (contact > 0)
            {
                float bend = i == 0 ? 1 : -1;
                Vector2 delta = contacts[i] - shoulders[i];
                Solve(delta, profile.upperArm, profile.forearm + profile.knuckles,
                    bend, out float reachTop, out float reachLower);
                if (sampler.Carry > 0)
                {
                    Solve(delta, profile.upperArm, profile.forearm + profile.knuckles,
                        -bend, out float liftTop, out float liftLower);
                    reachTop = Mathf.LerpAngle(reachTop, liftTop, sampler.Carry);
                    reachLower = Mathf.LerpAngle(reachLower, liftLower, sampler.Carry);
                }
                top = Mathf.LerpAngle(top, reachTop, contact);
                lower = Mathf.LerpAngle(lower, reachLower, contact);
            }
            arm.upper.localRotation = Z(top - lean);
            arm.lower.SetLocalPositionAndRotation(Vector3.right * profile.upperArm, Z(lower - top));
            arm.tip.SetLocalPositionAndRotation(Vector3.right * profile.forearm, Quaternion.identity);
            visuals[arm.upperSlot].transform.localScale = new Vector3(profile.upperArm / .56f, 1, 1);
            visuals[arm.lowerSlot].transform.localScale = new Vector3(profile.forearm / .34f, 1, 1);
        }

        // Keep the stance stable in stage space. Lower the pelvis if either leg is too short.
        private void PlantFeet()
        {
            float height = sampler.Hero.y;
            float reach = profile.thigh + profile.shin - .002f;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                float x = side * Mathf.Lerp(.435f, .475f, sampler.Settle)
                    + (sampler.PlantX - sampler.Hero.x) * Mathf.Sign(sampler.Hero.sx);
                float phase = sampler.Gait + i * Mathf.PI;
                x = Mathf.Lerp(x, side * .12f - .43f * sampler.Stride * Mathf.Cos(phase),
                    Mathf.Clamp01(2 * sampler.Stride));
                float y = profile.soleHeight + i * .065f
                    + .32f * sampler.Stride * Mathf.Max(0, Mathf.Sin(phase));
                feet[i] = new Vector2(x, y);
                Vector2 hip = legs[i].upper.localPosition;
                float dx = x - hip.x;
                height = Mathf.Min(height, y - hip.y + Mathf.Sqrt(Mathf.Max(0, reach * reach - dx * dx)));
            }
            var root = character.localPosition;
            root.y = Mathf.Lerp(root.y, height, sampler.FootLock);
            character.localPosition = root;
        }

        private void Leg(int i)
        {
            var leg = legs[i];
            var foot = sampler.Parts[leg.tipSlot];
            var goal = Vector2.Lerp(XY(foot), feet[i] - Vector2.up * character.localPosition.y, sampler.FootLock);
            Solve(goal - (Vector2)leg.upper.localPosition, profile.thigh, profile.shin, -1,
                out float top, out float lower);
            leg.upper.localRotation = Z(top);
            leg.lower.SetLocalPositionAndRotation(Vector3.right * profile.thigh, Z(lower - top));
            leg.tip.SetLocalPositionAndRotation(Vector3.right * profile.shin, Z(Mathf.LerpAngle(foot.z, 0, sampler.FootLock) - lower));
            var upperArt = visuals[leg.upperSlot].transform;
            var lowerArt = visuals[leg.lowerSlot].transform;
            upperArt.localRotation = lowerArt.localRotation = Z(90);
            upperArt.localScale = new Vector3(1, profile.thigh / .42f, 1);
            lowerArt.localScale = new Vector3(1, profile.shin / .42f, 1);
        }
    }
}
