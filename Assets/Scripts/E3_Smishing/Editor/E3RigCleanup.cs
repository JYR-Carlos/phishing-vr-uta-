using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.XR;

namespace PhishingVR.E3.Editor
{
    /// <summary>
    /// Después de reemplazar el rig, cualquier objeto con TrackedPoseDriver que
    /// haya quedado activo FUERA del rig nuevo sigue recibiendo las poses
    /// simuladas/reales y se mueve por su cuenta (manos duplicadas, cámaras
    /// fantasma, objetos que se "despegan" de la vista). Este cleanup los
    /// detecta y desactiva, reportando cada uno.
    /// </summary>
    public static class E3RigCleanup
    {
        const string ScenePath = "Assets/Scenes/E3_Smishing.unity";
        const string RigName = "XR Origin (XR Rig)";
        const string Tag = "[E3RigCleanup]";

        [MenuItem("PhishingVR/E3/Limpiar trackers duplicados")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            Transform rig = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == RigName) { rig = root.transform; break; }
            if (rig == null)
                throw new System.Exception($"No se encontró '{RigName}' en la escena.");

            var toDisable = new List<GameObject>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var tpd in root.GetComponentsInChildren<TrackedPoseDriver>(false))
                {
                    if (tpd.transform.IsChildOf(rig)) continue;
                    toDisable.Add(tpd.gameObject);
                }
                foreach (var cam in root.GetComponentsInChildren<Camera>(false))
                {
                    if (cam.transform.IsChildOf(rig)) continue;
                    toDisable.Add(cam.gameObject);
                }
            }

            if (toDisable.Count == 0)
            {
                Debug.Log($"{Tag} No hay trackers ni cámaras duplicadas fuera del rig. Nada que hacer.");
            }
            else
            {
                foreach (var go in toDisable)
                {
                    Debug.Log($"{Tag} Desactivando duplicado: {Path(go.transform)}");
                    go.SetActive(false);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"{Tag} {toDisable.Count} objeto(s) desactivado(s). Escena guardada.");
            }
        }

        static string Path(Transform t)
        {
            var s = t.name;
            while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
            return s;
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
