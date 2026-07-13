using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PhishingVR.E3.Editor
{
    /// <summary>
    /// Montaje visual de la escena E3_Smishing:
    ///   1. Crea y activa el pipeline URP (el proyecto tenía materiales URP/Lit
    ///      pero corría en Built-in, por eso todo se veía rosado).
    ///   2. Genera texturas procedurales (madera para el suelo, estuco para paredes).
    ///   3. Crea materiales URP (suelo, pared, cromo para el Stand del teléfono).
    ///   4. Los asigna a Ground, Pared 1-4 y Stand en la escena y la guarda.
    /// Ejecutable desde el menú o vía -executeMethod en batch mode.
    /// Es idempotente: puede correrse varias veces sin duplicar assets.
    /// </summary>
    public static class E3VisualSetup
    {
        const string SettingsDir = "Assets/Settings";
        const string TexturesDir = "Assets/Textures/E3";
        const string MaterialsDir = "Assets/Materials/E3";
        const string ScenePath = "Assets/Scenes/E3_Smishing.unity";
        const string Tag = "[E3VisualSetup]";

        [MenuItem("PhishingVR/E3/Setup Visuals (URP + materiales)")]
        public static void Run()
        {
            var pipeline = EnsureUrp();
            GenerateTextures();
            var mats = CreateMaterials();
            ApplyToScene(mats);
            AssetDatabase.SaveAssets();
            Debug.Log($"{Tag} Completado. Pipeline: {(pipeline != null ? pipeline.name : "ya existente")}");
        }

        // Punto de entrada para: Unity.exe -batchmode -executeMethod PhishingVR.E3.Editor.E3VisualSetup.RunBatch
        public static void RunBatch()
        {
            try
            {
                Run();
                Debug.Log($"{Tag} BATCH_OK");
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"{Tag} BATCH_FAIL: {ex}");
                EditorApplication.Exit(1);
            }
        }

        // ── 1. URP ──────────────────────────────────────────────────────────
        static RenderPipelineAsset EnsureUrp()
        {
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset existing)
            {
                Debug.Log($"{Tag} URP ya activo: {existing.name}");
                return existing;
            }

            EnsureFolder(SettingsDir);

            var rendererPath = $"{SettingsDir}/PhishingVR_URP_Renderer.asset";
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }

            var pipelinePath = $"{SettingsDir}/PhishingVR_URP.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            Debug.Log($"{Tag} URP creado y asignado en Graphics/Quality Settings.");
            return pipeline;
        }

        // ── 2. Texturas procedurales ────────────────────────────────────────
        static void GenerateTextures()
        {
            EnsureFolder(TexturesDir);
            var woodPath = $"{TexturesDir}/T_E3_WoodFloor.png";
            var wallPath = $"{TexturesDir}/T_E3_WallPlaster.png";

            if (!File.Exists(woodPath))
            {
                WritePng(woodPath, 1024, 1024, WoodPixel);
                Debug.Log($"{Tag} Textura de madera generada.");
            }
            if (!File.Exists(wallPath))
            {
                WritePng(wallPath, 1024, 1024, PlasterPixel);
                Debug.Log($"{Tag} Textura de estuco generada.");
            }
            AssetDatabase.Refresh();
        }

        // Tablones horizontales de madera con veta Perlin y juntas oscuras.
        static Color WoodPixel(int x, int y)
        {
            const int plankH = 128;
            int row = y / plankH;

            // Tono base por tablón (marrón con variación determinista por fila)
            float tone = Hash01(row * 7919) * 0.14f - 0.07f;
            var baseCol = new Color(0.45f + tone, 0.29f + tone * 0.8f, 0.16f + tone * 0.6f);

            // Veta: bandas alargadas a lo largo de X
            float grain = Mathf.PerlinNoise(x * 0.006f, row * 13.7f + y * 0.11f);
            float streak = Mathf.PerlinNoise(x * 0.045f, y * 0.9f) * 0.08f;
            float shade = 1f - 0.22f * grain - streak;

            // Juntas horizontales entre tablones
            int inPlank = y % plankH;
            if (inPlank < 3 || inPlank > plankH - 3) shade *= 0.55f;

            // Juntas verticales desfasadas por fila (extremos de tablón)
            int joint = (x + row * 431) % 512;
            if (joint < 4) shade *= 0.6f;

            return new Color(baseCol.r * shade, baseCol.g * shade, baseCol.b * shade, 1f);
        }

        // Estuco: blanco cálido con ruido suave de dos octavas.
        static Color PlasterPixel(int x, int y)
        {
            float n1 = Mathf.PerlinNoise(x * 0.012f, y * 0.012f) * 0.06f;
            float n2 = Mathf.PerlinNoise(x * 0.09f, y * 0.09f) * 0.045f;
            float v = 0.86f - n1 - n2;
            return new Color(v + 0.03f, v + 0.015f, v - 0.02f, 1f);
        }

        static float Hash01(int n)
        {
            n = (n << 13) ^ n;
            return ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 2147483647f;
        }

        static void WritePng(string assetPath, int w, int h, System.Func<int, int, Color> pixel)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    pixels[y * w + x] = pixel(x, y);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        // ── 3. Materiales ───────────────────────────────────────────────────
        struct E3Materials { public Material Floor, Wall, Chrome; }

        static E3Materials CreateMaterials()
        {
            EnsureFolder(MaterialsDir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
                throw new System.Exception("Shader URP/Lit no encontrado. ¿Se instaló el paquete com.unity.render-pipelines.universal?");

            var wood = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesDir}/T_E3_WoodFloor.png");
            var plaster = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesDir}/T_E3_WallPlaster.png");

            var mats = new E3Materials
            {
                Floor = GetOrCreateMaterial($"{MaterialsDir}/M_E3_WoodFloor.mat", lit, m =>
                {
                    m.SetTexture("_BaseMap", wood);
                    m.SetTextureScale("_BaseMap", new Vector2(4f, 4f));
                    m.SetFloat("_Smoothness", 0.32f);
                }),
                Wall = GetOrCreateMaterial($"{MaterialsDir}/M_E3_WallPlaster.mat", lit, m =>
                {
                    m.SetTexture("_BaseMap", plaster);
                    m.SetTextureScale("_BaseMap", new Vector2(3f, 2f));
                    m.SetFloat("_Smoothness", 0.15f);
                }),
                Chrome = GetOrCreateMaterial($"{MaterialsDir}/M_E3_Chrome.mat", lit, m =>
                {
                    m.SetColor("_BaseColor", new Color(0.90f, 0.92f, 0.95f));
                    m.SetFloat("_Metallic", 1f);
                    m.SetFloat("_Smoothness", 0.95f);
                    m.EnableKeyword("_METALLICSPECGLOSSMAP"); // sin mapa: usa sliders
                    m.DisableKeyword("_METALLICSPECGLOSSMAP");
                })
            };
            return mats;
        }

        static Material GetOrCreateMaterial(string path, Shader shader, System.Action<Material> configure)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            configure(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ── 4. Asignación en escena ─────────────────────────────────────────
        static void ApplyToScene(E3Materials mats)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            int assigned = 0;
            assigned += Assign(scene, "Ground", mats.Floor);
            assigned += Assign(scene, "Pared 1", mats.Wall);
            assigned += Assign(scene, "Pared 2", mats.Wall);
            assigned += Assign(scene, "Pared 3", mats.Wall);
            assigned += Assign(scene, "Pared 4", mats.Wall);
            assigned += Assign(scene, "Stand", mats.Chrome);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"{Tag} Materiales asignados a {assigned} objetos. Escena guardada.");
        }

        static int Assign(Scene scene, string objectName, Material mat)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != objectName) continue;
                    var renderer = t.GetComponent<MeshRenderer>();
                    if (renderer == null) continue;
                    renderer.sharedMaterial = mat;
                    return 1;
                }
            }
            Debug.LogWarning($"{Tag} No se encontró '{objectName}' con MeshRenderer en la escena.");
            return 0;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
