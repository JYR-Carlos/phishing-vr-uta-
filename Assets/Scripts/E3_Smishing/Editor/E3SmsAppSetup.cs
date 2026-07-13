using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PhishingVR.E3.Editor
{
    /// <summary>
    /// Instala la app de mensajería E3SmsApp dentro del "Phone Canvas" de la
    /// escena E3_Smishing y carga el contenido de chats por defecto.
    /// Desactiva los placeholders visuales antiguos (App Title / Background App /
    /// Header Bar) sin borrarlos. Idempotente.
    /// </summary>
    public static class E3SmsAppSetup
    {
        const string ScenePath = "Assets/Scenes/E3_Smishing.unity";
        const string Tag = "[E3SmsAppSetup]";
        static readonly string[] Placeholders = { "App Title", "Background App", "Header Bar" };

        [MenuItem("PhishingVR/E3/Setup App de Mensajeria (SMS)")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            GameObject canvasGo = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Phone Canvas") { canvasGo = root; break; }
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Phone Canvas") { canvasGo = t.gameObject; break; }
                if (canvasGo != null) break;
            }
            if (canvasGo == null)
                throw new System.Exception("No se encontró 'Phone Canvas' en la escena.");

            // Apagar los placeholders del mock anterior (sin borrarlos).
            foreach (Transform child in canvasGo.transform)
            {
                foreach (var name in Placeholders)
                    if (child.name == name && child.gameObject.activeSelf)
                    {
                        child.gameObject.SetActive(false);
                        Debug.Log($"{Tag} Placeholder desactivado: {name}");
                    }
            }

            // Componente de la app sobre el propio canvas.
            if (!canvasGo.TryGetComponent<E3SmsApp>(out var app))
                app = canvasGo.AddComponent<E3SmsApp>();

            if (app.chats == null || app.chats.Count == 0)
            {
                app.chats = E3DefaultChats.Create();
                Debug.Log($"{Tag} Contenido por defecto cargado: {app.chats.Count} chats.");
            }
            EditorUtility.SetDirty(app);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"{Tag} App de mensajería instalada en Phone Canvas. Escena guardada.");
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
