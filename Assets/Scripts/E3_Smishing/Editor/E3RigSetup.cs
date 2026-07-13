using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

namespace PhishingVR.E3.Editor
{
    /// <summary>
    /// Reemplaza el rig manual de la escena E3 (que solo tenía TrackedPoseDriver,
    /// sin ningún interactor: por eso no había rayos ni se podía agarrar nada)
    /// por el "XR Origin (XR Rig)" de XRI Starter Assets, que trae interactores
    /// near/far con visual de rayo, locomoción e interacción de UI ya cableados.
    /// El rig antiguo se desactiva, no se borra. Idempotente.
    /// </summary>
    public static class E3RigSetup
    {
        const string ScenePath = "Assets/Scenes/E3_Smishing.unity";
        const string RigPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.0.11/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        const string SampleActionsPath = "Assets/Samples/XR Interaction Toolkit/3.0.11/Starter Assets/XRI Default Input Actions.inputactions";
        const string Tag = "[E3RigSetup]";

        [MenuItem("PhishingVR/E3/Reemplazar rig por Starter Assets")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            GameObject oldRig = null, newRig = null, inputManagerGo = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "XR Origin (VR)") oldRig = root;
                if (root.name == "XR Origin (XR Rig)") newRig = root;
                if (root.GetComponent<InputActionManager>() != null) inputManagerGo = root;
            }

            if (newRig != null)
            {
                Debug.Log($"{Tag} El rig de Starter Assets ya está en la escena; sin cambios de rig.");
            }
            else
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);
                if (prefab == null)
                    throw new System.Exception($"No se encontró el prefab del rig en {RigPrefabPath}");

                newRig = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                if (oldRig != null)
                {
                    newRig.transform.SetPositionAndRotation(
                        oldRig.transform.position, oldRig.transform.rotation);
                    oldRig.SetActive(false);
                    Debug.Log($"{Tag} Rig antiguo desactivado y reemplazado por Starter Assets.");
                }
            }

            // Los interactores del rig nuevo leen el .inputactions del sample:
            // asegurarse de que el InputActionManager de la escena también lo
            // habilite (además del asset original de la raíz del proyecto).
            var sampleActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(SampleActionsPath);
            var manager = inputManagerGo != null
                ? inputManagerGo.GetComponent<InputActionManager>()
                : newRig.GetComponentInChildren<InputActionManager>(true);
            if (manager != null && sampleActions != null)
            {
                var assets = manager.actionAssets ?? new System.Collections.Generic.List<InputActionAsset>();
                if (!assets.Contains(sampleActions))
                {
                    assets.Add(sampleActions);
                    manager.actionAssets = assets;
                    EditorUtility.SetDirty(manager);
                    Debug.Log($"{Tag} XRI Default Input Actions (sample) agregado al InputActionManager.");
                }
            }
            else if (manager == null)
            {
                Debug.LogWarning($"{Tag} No hay InputActionManager en la escena; " +
                    "los interactores podrían no recibir input.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"{Tag} Escena guardada.");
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
    }
}
