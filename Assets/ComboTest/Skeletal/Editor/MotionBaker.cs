using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ComboTest.Skeletal
{
    public static class MotionBaker
    {
        [MenuItem("CONTEXT/BodyRig/Export AnimationClip")]
        private static void Export(MenuCommand context)
        {
            var source = (BodyRig)context.context;
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Sequence"), false, () => Save(source, "Sequence", source.library.sequence));
            foreach (var motion in source.library.motions)
                menu.AddItem(new GUIContent(motion.name), false, () => Save(source, motion.name, new[] { motion.name }));
            menu.ShowAsContext();
        }

        private static void Save(BodyRig source, string name, string[] ids)
        {
            string path = EditorUtility.SaveFilePanelInProject("Save skeletal clip", name, "anim", "Choose a new clip.");
            if (string.IsNullOrEmpty(path)) return;
            var clip = Bake(source, ids);
            AssetDatabase.CreateAsset(clip, AssetDatabase.GenerateUniqueAssetPath(path));
            Selection.activeObject = clip;
        }

        // Evaluate a private copy. Exporting never scrubs or dirties the inspected scene.
        public static AnimationClip Bake(BodyRig source, string[] ids)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var rig = ((GameObject)Object.Instantiate(source.gameObject, scene)).GetComponent<BodyRig>();
                rig.Initialize();
                var sequence = new MotionSequence(rig.library, rig.Fps, ids);
                int rate = rig.Fps * 3;
                int count = sequence.Length * 3 + 1;
                var channels = new List<Channel>();
                foreach (var node in rig.GetComponentsInChildren<Transform>(true))
                {
                    if (node == rig.transform) continue;
                    string path = AnimationUtility.CalculateTransformPath(node, rig.transform);
                    void Track(string property, Func<float> read, bool renderer = false) =>
                        channels.Add(new Channel(path, property, read, renderer, count));
                    Track("m_LocalPosition.x", () => node.localPosition.x);
                    Track("m_LocalPosition.y", () => node.localPosition.y);
                    Track("m_LocalRotation.x", () => node.localRotation.x);
                    Track("m_LocalRotation.y", () => node.localRotation.y);
                    Track("m_LocalRotation.z", () => node.localRotation.z);
                    Track("m_LocalRotation.w", () => node.localRotation.w);
                    Track("m_LocalScale.x", () => node.localScale.x);
                    Track("m_LocalScale.y", () => node.localScale.y);
                    if (!node.TryGetComponent<SpriteRenderer>(out var art)) continue;
                    Track("m_Enabled", () => art.enabled ? 1 : 0, true);
                    Track("m_SortingOrder", () => art.sortingOrder, true);
                }
                for (int i = 0; i < count; i++)
                {
                    float time = (float)i / rate;
                    rig.Evaluate(sequence, time);
                    foreach (var channel in channels) channel.Sample(i, time);
                }
                var clip = new AnimationClip { frameRate = rate, name = string.Join("_", ids) };
                AnimationUtility.SetEditorCurves(clip, channels.ConvertAll(c => c.binding).ToArray(),
                    channels.ConvertAll(c => c.Curve()).ToArray());
                clip.EnsureQuaternionContinuity();
                return clip;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private sealed class Channel
        {
            public readonly EditorCurveBinding binding;
            private readonly Func<float> read;
            private readonly bool discrete, scale;
            private readonly Keyframe[] keys;
            private bool constant = true;

            public Channel(string path, string property, Func<float> read, bool renderer, int count)
            {
                binding = EditorCurveBinding.FloatCurve(path, renderer ? typeof(SpriteRenderer) : typeof(Transform), property);
                this.read = read;
                discrete = renderer;
                scale = property.StartsWith("m_LocalScale", StringComparison.Ordinal);
                keys = new Keyframe[count];
            }

            public void Sample(int i, float time)
            {
                float value = read();
                keys[i] = new Keyframe(time, value);
                if (i == 0) return;
                constant &= Mathf.Approximately(value, keys[0].value);
                var last = keys[i - 1];
                float slope = discrete || (scale && last.value * value < 0)
                    ? float.PositiveInfinity : (value - last.value) / (time - last.time);
                last.outTangent = keys[i].inTangent = slope;
                keys[i - 1] = last;
            }

            public AnimationCurve Curve() => constant
                ? AnimationCurve.Constant(0, keys[keys.Length - 1].time, keys[0].value)
                : new AnimationCurve(keys);
        }
    }
}
