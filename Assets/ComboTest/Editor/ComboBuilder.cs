using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ComboTest.Editor
{
    public static class ComboBuilder
    {
        private const string Root = "Assets/ComboTest/";
        private const string Runtime = Root + "Runtime/";
        private const string Prefab = Root + "ComboRoot.prefab";

        [MenuItem("Tools/Combo Test/Build Demo")]
        public static void Build()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/AnimationPrototype.unity")
                throw new InvalidOperationException("Open AnimationPrototype in Edit Mode to rebuild the demo.");

            var roots = scene.GetRootGameObjects();
            var camera = roots.Select(r => r.GetComponent<Camera>()).Single(c => c && c.CompareTag("MainCamera"));
            var instance = roots.SingleOrDefault(r => r.name == "ComboRoot");
            if (instance && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instance) != Prefab)
                throw new InvalidOperationException("Another object already uses the name ComboRoot.");

            var rigAsset = Load<TextAsset>(Runtime + "Rig.json");
            var clipAsset = Load<TextAsset>(Runtime + "Combo.json");
            var rig = JsonUtility.FromJson<Rig>(rigAsset.text);
            var clip = JsonUtility.FromJson<ComboData>(clipAsset.text);
            clip.Validate(rig);
            var material = Load<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
            var sprites = rig.parts.Select(part => Import(part, rig.ppu)).ToArray();
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if (existing && !existing.GetComponent<ComboPlayer>())
                throw new InvalidOperationException("ComboRoot.prefab belongs to another asset.");

            var root = existing ? PrefabUtility.LoadPrefabContents(Prefab) : new GameObject("ComboRoot");
            try
            {
                var hero = Child(root.transform, "Hero");
                var target = Child(root.transform, "Target");
                var renderers = new SpriteRenderer[sprites.Length];
                for (int i = 0; i < sprites.Length; i++)
                {
                    var part = rig.parts[i];
                    var node = Child(part.parent == "Hero" ? hero : target, part.id);
                    var renderer = Ensure<SpriteRenderer>(node.gameObject);
                    renderer.sprite = sprites[i];
                    renderer.sharedMaterial = material;
                    renderer.sortingLayerID = 0;
                    renderers[i] = renderer;
                }
                foreach (var anchor in rig.anchors)
                    Child(target, anchor.id).localPosition = new Vector3(anchor.x, anchor.y, 0);

                var substitute = Ensure<SpriteRenderer>(Child(target, "Replacement").gameObject);
                substitute.sharedMaterial = material;
                var player = Ensure<ComboPlayer>(root);
                player.Bind(rigAsset, clipAsset, hero, target, renderers, substitute);
                Ensure<ComboControls>(root);
                player.Initialize(null);
                player.Evaluate(0);
                PrefabUtility.SaveAsPrefabAsset(root, Prefab, out bool success);
                if (!success) throw new InvalidOperationException("Failed to save combo prefab.");
            }
            finally
            {
                if (existing) PrefabUtility.UnloadPrefabContents(root);
                else UnityEngine.Object.DestroyImmediate(root);
            }

            if (!instance)
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Prefab), scene);
                Undo.RegisterCreatedObjectUndo(instance, "Create combo demo");
            }
            Undo.RecordObjects(new UnityEngine.Object[] {camera, camera.transform}, "Frame combo");
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(249, 244, 228, 255);
            camera.transform.rotation = Quaternion.identity;
            var preview = instance.GetComponent<ComboPlayer>();
            preview.Initialize(camera);
            preview.Evaluate(0);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Transform Child(Transform parent, string id)
        {
            var child = parent.Find(id);
            if (child) return child;
            child = new GameObject(id).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static T Ensure<T>(GameObject obj) where T : Component =>
            obj.TryGetComponent<T>(out var component) ? component : obj.AddComponent<T>();

        private static T Load<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException($"Missing {path}");

        private static Sprite Import(Rig.Part part, int ppu)
        {
            string path = Runtime + part.file;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            if (width != part.width || height != part.height)
                throw new InvalidOperationException($"Incorrect source size: {path}");
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spritePixelsPerUnit = ppu;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(part.pivotX, part.pivotY);
            settings.npotScale = TextureImporterNPOTScale.None;
            settings.alphaSource = TextureImporterAlphaSource.FromInput;
            settings.alphaIsTransparency = true;
            settings.mipmapEnabled = false;
            settings.filterMode = FilterMode.Bilinear;
            settings.wrapMode = TextureWrapMode.Clamp;
            importer.SetTextureSettings(settings);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            var sprite = Load<Sprite>(path);
            var pivot = new Vector2(width * part.pivotX, height * part.pivotY);
            if (Vector2.Distance(sprite.pivot, pivot) > 0.01f || sprite.pixelsPerUnit != ppu ||
                sprite.rect.size != new Vector2(width, height))
                throw new InvalidOperationException($"Incorrect sprite geometry: {path}");
            return sprite;
        }
    }
}
