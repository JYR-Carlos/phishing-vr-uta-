using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace PhishingVR.E3.Editor
{
    /// <summary>
    /// Montaje del flujo "agarrar teléfono → sentarse en el sofá → entrenar":
    ///   1. XR: activa el loader OpenXR (quita OculusLoader — el equipo usa OpenXR)
    ///      y habilita los perfiles Meta Quest Touch Plus + Oculus Touch (Link).
    ///   2. Escena: crea la zona de asiento sobre el sofá, el cartel de
    ///      instrucciones y el componente E3TrainingFlow con todo conectado.
    /// Idempotente: puede ejecutarse varias veces.
    /// </summary>
    public static class E3FlowSetup
    {
        const string ScenePath = "Assets/Scenes/E3_Smishing.unity";
        const string Tag = "[E3FlowSetup]";

        [MenuItem("PhishingVR/E3/Setup Flujo (agarrar y sentarse)")]
        public static void Run()
        {
            ConfigureXR();
            SetupSceneFlow();
            AssetDatabase.SaveAssets();
            Debug.Log($"{Tag} Completado.");
        }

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

        // ── 1. Configuración XR ─────────────────────────────────────────────
        static void ConfigureXR()
        {
            foreach (var group in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android })
            {
                var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);
                if (settings == null || settings.Manager == null)
                {
                    Debug.LogWarning($"{Tag} Sin XRGeneralSettings para {group}; se omite.");
                    continue;
                }

                // El proyecto usa OpenXR (regla del equipo): fuera OculusLoader.
                XRPackageMetadataStore.RemoveLoader(settings.Manager,
                    "Unity.XR.Oculus.OculusLoader", group);
                if (!settings.Manager.activeLoaders.Any(l => l is OpenXRLoader))
                {
                    if (XRPackageMetadataStore.AssignLoader(settings.Manager,
                            "UnityEngine.XR.OpenXR.OpenXRLoader", group))
                        Debug.Log($"{Tag} OpenXR Loader asignado en {group}.");
                    else
                        Debug.LogWarning($"{Tag} No se pudo asignar OpenXR Loader en {group}.");
                }

                FeatureHelpers.RefreshFeatures(group);
                EnableFeature(group, MetaQuestTouchPlusControllerProfile.featureId);
                EnableFeature(group, OculusTouchControllerProfile.featureId);
                EditorUtility.SetDirty(settings);
            }
        }

        static void EnableFeature(BuildTargetGroup group, string featureId)
        {
            var feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, featureId);
            if (feature == null)
            {
                Debug.LogWarning($"{Tag} Feature {featureId} no encontrado para {group}.");
                return;
            }
            if (!feature.enabled)
            {
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
                Debug.Log($"{Tag} Habilitado {featureId} en {group}.");
            }
        }

        // ── 2. Flujo en la escena ───────────────────────────────────────────
        static void SetupSceneFlow()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var phoneGo = FindInScene(scene, "Phone XR Interactable");
            var sofaGo = FindInScene(scene, "Sofa02");
            var screenGo = FindInScene(scene, "Phone Canvas");
            var standGo = FindInScene(scene, "Stand");
            if (phoneGo == null || sofaGo == null)
                throw new System.Exception($"No se encontró el teléfono o el sofá en la escena. " +
                    $"phone={(phoneGo != null)} sofa={(sofaGo != null)}");

            var phone = phoneGo.GetComponent<XRGrabInteractable>();
            if (phone == null)
                throw new System.Exception("'Phone XR Interactable' no tiene XRGrabInteractable.");

            // Sin gravedad hasta el primer agarre; al soltar, XRI aplica gravedad.
            var so = new SerializedObject(phone);
            var prop = so.FindProperty("m_ForceGravityOnDetach");
            if (prop != null) { prop.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }

            var rb = phoneGo.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.useGravity = false;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            // Zona de asiento: caja trigger sobre el sofá, a la altura de la
            // cabeza de una persona sentada (~0.7–1.5 m sobre el piso).
            var sitZoneGo = FindInScene(scene, "E3_SitZone") ?? new GameObject("E3_SitZone");
            var bounds = CombinedBounds(sofaGo);
            sitZoneGo.transform.position = new Vector3(bounds.center.x, 1.1f, bounds.center.z);
            if (!sitZoneGo.TryGetComponent<BoxCollider>(out var box))
                box = sitZoneGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(Mathf.Max(bounds.size.x, 1f), 0.8f, Mathf.Max(bounds.size.z, 1f));

            // Cartel de instrucciones flotando sobre el pedestal del teléfono.
            var hintText = EnsureHintCanvas(scene, standGo != null ? standGo.transform.position : bounds.center);

            // Componente de flujo con todo conectado.
            var flowGo = FindInScene(scene, "E3_Flow") ?? new GameObject("E3_Flow");
            if (!flowGo.TryGetComponent<E3TrainingFlow>(out var flow))
                flow = flowGo.AddComponent<E3TrainingFlow>();
            flow.phone = phone;
            flow.sitZone = box;
            flow.phoneScreen = screenGo;
            flow.hintText = hintText;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"{Tag} Flujo montado: teléfono={phoneGo.name}, zona sobre {sofaGo.name}, " +
                      $"pantalla={(screenGo != null ? screenGo.name : "(no encontrada)")}.");
        }

        static TextMeshProUGUI EnsureHintCanvas(Scene scene, Vector3 anchor)
        {
            var existing = FindInScene(scene, "E3_HintCanvas");
            if (existing != null)
                return existing.GetComponentInChildren<TextMeshProUGUI>(true);

            var canvasGo = new GameObject("E3_HintCanvas");
            canvasGo.transform.position = anchor + new Vector3(0f, 0.9f, 0f);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = canvas.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(600, 160);
            rect.localScale = Vector3.one * 0.0018f;

            // Mirar hacia el origen del rig (spawn del usuario).
            var origin = FindInScene(scene, "XR Origin (VR)");
            if (origin != null)
            {
                var look = canvasGo.transform.position - origin.transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    canvasGo.transform.rotation = Quaternion.LookRotation(look);
            }

            var textGo = new GameObject("TMP_Hint");
            textGo.transform.SetParent(canvasGo.transform, false);
            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.rectTransform.sizeDelta = new Vector2(600, 160);
            tmp.fontSize = 44;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.outlineWidth = 0.2f;
            tmp.text = "Toma el teléfono del pedestal";
            return tmp;
        }

        // ── Corrección de pivote del teléfono ───────────────────────────────
        // El root del XRGrabInteractable estaba ~0.8 m por encima de la malla
        // visible (Visuals con offset local grande). XRI atrae el objeto a la
        // mano por el pivote, así que al agarrarlo "saltaba". Esto re-centra el
        // root en el centro visual sin mover nada en el mundo.
        [MenuItem("PhishingVR/E3/Corregir pivote del teléfono")]
        public static void FixPhonePivot()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = FindInScene(scene, "Phone XR Interactable");
            if (root == null)
                throw new System.Exception("No se encontró 'Phone XR Interactable'.");

            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0)
                throw new System.Exception("El teléfono no tiene MeshRenderers para calcular su centro.");

            var b = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds);

            var offset = b.center - root.transform.position;
            if (offset.magnitude < 0.01f)
            {
                Debug.Log($"{Tag} Pivote ya centrado (desvío {offset.magnitude:F3} m); sin cambios.");
                return;
            }

            // Guardar el estado mundial de los hijos directos, mover el root y restaurar.
            var children = new System.Collections.Generic.List<(Transform t, Vector3 pos, Quaternion rot)>();
            foreach (Transform child in root.transform)
                children.Add((child, child.position, child.rotation));

            root.transform.position = b.center;
            foreach (var (t, pos, rot) in children)
            {
                t.position = pos;
                t.rotation = rot;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"{Tag} Pivote re-centrado: root movido {offset.magnitude:F2} m a {b.center}. Escena guardada.");
        }

        public static void FixPhonePivotBatch()
        {
            try
            {
                FixPhonePivot();
                Debug.Log($"{Tag} BATCH_OK");
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"{Tag} BATCH_FAIL: {ex}");
                EditorApplication.Exit(1);
            }
        }

        static GameObject FindInScene(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t.gameObject;
            }
            return null;
        }

        static Bounds CombinedBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
