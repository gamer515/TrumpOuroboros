using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using OneWay.Meadow;

namespace OneWay.Meadow.Editor
{
    internal static class MeadowBoardBuilder
    {
        private const string Root = "Assets/OneWay/MeadowBoard";
        private const string ModelPath = Root + "/Models/MeadowBoard.fbx";
        private const string PrefabPath = Root + "/MeadowBoard.prefab";
        private const string MaterialFolder = Root + "/Materials";

        // Runs after the package's Editor script has compiled.
        [InitializeOnLoadMethod]
        private static void ScheduleFirstImport()
        {
            EditorApplication.delayCall += CreateIfMissing;
        }

        private static void CreateIfMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
                return;

            try
            {
                Build();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Meadow Board setup: " + exception.Message +
                    " Use Tools > OneWay > Create Meadow Board Prefab to retry.");
            }
        }

        [MenuItem("Tools/OneWay/Create Meadow Board Prefab")]
        public static void CreateFromMenu()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null)
            {
                Selection.activeObject = existing;
                EditorGUIUtility.PingObject(existing);
                return;
            }

            var prefab = Build();
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
        }

        private static GameObject Build()
        {
            Shader shader = ResolveShader();
            ConfigureModel();

            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder(Root, "Materials");

            var grass = MakeMaterial(shader, "Grass", 0.16f, 0f, 0.32f);
            var stone = MakeMaterial(shader, "Limestone", 0.70f, 0f, 0.24f);
            var rose = MakeMaterial(shader, "Rose", 0.48f, 0f, 0.31f);
            var deck = MakeMaterial(shader, "Apricot", 0.35f, 0f, 0.38f);
            var cloth = MakeMaterial(shader, "Velvet", 0.41f, 0f, 0.53f);
            var gold = MakeMaterial(shader, "Gold", 0.784f, 0.78f, 0f);

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (source == null)
                throw new InvalidOperationException("MeadowBoard.fbx is missing.");

            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("MeadowBoard");
                SceneManager.MoveGameObjectToScene(root, preview);
                var grassPivot = CreateGroup(root.transform, "GrassPivot");
                grassPivot.gameObject.AddComponent<MeadowGrassRotation>();
                var border = CreateGroup(root.transform, "StoneBorder");
                var mountain = CreateGroup(root.transform, "RosePeaks");
                var theatre = CreateGroup(root.transform, "CloudTheatre");

                var model = (GameObject)PrefabUtility.InstantiatePrefab(source, preview);
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely,
                    InteractionMode.AutomatedAction);

                var renderers = model.GetComponentsInChildren<MeshRenderer>(true);
                if (renderers.Length != 10)
                    throw new InvalidOperationException($"Expected 10 meshes, imported {renderers.Length}.");

                MovePart(renderers, "Grass", grassPivot, grass);
                MovePart(renderers, "StoneBorder", border, stone);
                MovePart(renderers, "MountainRing", mountain, rose);
                MovePart(renderers, "LeftTray", mountain, rose);
                MovePart(renderers, "RightTray", mountain, rose);
                MovePart(renderers, "StageFloor", theatre, deck);
                MovePart(renderers, "Curtain", theatre, cloth);
                MovePart(renderers, "GoldRail", theatre, gold);
                MovePart(renderers, "CurtainRings", theatre, gold);
                MovePart(renderers, "GoldEyelets", theatre, gold);

                UnityEngine.Object.DestroyImmediate(model);
                VerifyLayout(root.transform, grassPivot);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (prefab == null)
                    throw new InvalidOperationException("Could not save the Meadow Board prefab.");

                AssetDatabase.SaveAssets();
                return prefab;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            SceneManager.MoveGameObjectToScene(group.gameObject, parent.gameObject.scene);
            group.SetParent(parent, false);
            return group;
        }

        private static void MovePart(MeshRenderer[] renderers, string name, Transform parent, Material material)
        {
            var renderer = renderers.Single(r => r.gameObject.name == name);
            renderer.transform.SetParent(parent, true);
            renderer.sharedMaterial = material;
        }

        private static void VerifyLayout(Transform root, Transform grassPivot)
        {
            var mesh = grassPivot.GetComponentInChildren<MeshRenderer>();
            Bounds bounds = mesh.bounds;
            if (Mathf.Abs(bounds.size.x - 9.54f) > 0.1f ||
                Mathf.Abs(bounds.size.z - 9.54f) > 0.1f ||
                bounds.size.y > 0.2f ||
                Mathf.Abs(bounds.center.x) > 0.02f ||
                Mathf.Abs(bounds.center.z) > 0.02f)
                throw new InvalidOperationException("Grass import dimensions or up axis are incorrect.");

            if (root.GetComponentsInChildren<MeshRenderer>().Length != 10 ||
                grassPivot.GetComponentsInChildren<MeshRenderer>().Length != 1)
                throw new InvalidOperationException("The prefab hierarchy is incomplete.");

            grassPivot.localRotation = Quaternion.Euler(0f, 90f, 0f);
            bool centerValid = Mathf.Abs(mesh.bounds.center.x) < 0.02f &&
                               Mathf.Abs(mesh.bounds.center.z) < 0.02f;
            grassPivot.localRotation = Quaternion.identity;
            if (!centerValid)
                throw new InvalidOperationException("Grass rotation pivot is displaced.");
        }

        private static Shader ResolveShader()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline;
            string shaderName = pipeline == null ? "Standard" : "Universal Render Pipeline/Lit";
            if (pipeline != null && !pipeline.GetType().Name.Contains("Universal"))
                throw new InvalidOperationException("Meadow Board supports URP and Built-in Render Pipeline.");

            var shader = Shader.Find(shaderName);
            if (shader == null)
                throw new InvalidOperationException($"Shader {shaderName} is unavailable.");
            return shader;
        }

        private static void ConfigureModel()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
                throw new InvalidOperationException("Meadow Board FBX importer is unavailable.");

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.SaveAndReimport();
        }

        private static Texture2D LoadTexture(string prefix, string suffix)
        {
            string path = Root + "/Textures/" + prefix + "_" + suffix + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                throw new InvalidOperationException($"Texture missing: {path}");

            bool normal = suffix == "Normal";
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = suffix == "BaseColor";
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material MakeMaterial(Shader shader, string name, float smoothness,
            float metallic, float aoStrength)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            bool urp = material.HasProperty("_BaseMap");
            string baseMap = urp ? "_BaseMap" : "_MainTex";
            string baseColor = urp ? "_BaseColor" : "_Color";

            material.SetFloat("_Metallic", metallic);
            material.SetFloat(urp ? "_Smoothness" : "_Glossiness", smoothness);
            if (name == "Gold")
            {
                material.SetColor(baseColor, new Color(1f, 0.483f, 0.048f).gamma);
            }
            else
            {
                material.SetColor(baseColor, Color.white);
                material.SetTexture(baseMap, LoadTexture(name, "BaseColor"));
                material.SetTexture("_BumpMap", LoadTexture(name, "Normal"));
                material.SetTexture("_OcclusionMap", LoadTexture(name, "AO"));
                material.SetFloat("_BumpScale", 1f);
                material.SetFloat("_OcclusionStrength", aoStrength);
                material.EnableKeyword("_NORMALMAP");
                material.EnableKeyword("_OCCLUSIONMAP");
            }
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}

