using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace PhishingVR.E3
{
    /// <summary>
    /// Decorador de IE3ResultStore: guarda SIEMPRE en el store interno (archivos
    /// locales, fuente de verdad) y además envía cada registro por HTTP al
    /// backend Flask del PC (Backend/app.py). Best effort: si el servidor no
    /// está corriendo o no hay red, solo se loguea un warning — nunca se
    /// pierden datos porque lo local ya quedó escrito.
    /// </summary>
    public class E3HttpResultStore : IE3ResultStore
    {
        readonly IE3ResultStore _inner;
        readonly string _baseUrl;
        readonly MonoBehaviour _host; // corre las corrutinas de red

        public string SessionId => _inner.SessionId;

        public E3HttpResultStore(IE3ResultStore inner, string baseUrl, MonoBehaviour coroutineHost)
        {
            _inner = inner;
            _baseUrl = baseUrl.TrimEnd('/');
            _host = coroutineHost;
        }

        public void SaveDecision(E3ChatDecision decision)
        {
            _inner.SaveDecision(decision);
            _host.StartCoroutine(Post("/api/e3/decisions", JsonUtility.ToJson(decision)));
        }

        public void SaveSessionSummary(E3SessionSummary summary)
        {
            _inner.SaveSessionSummary(summary);
            _host.StartCoroutine(Post("/api/e3/sessions", JsonUtility.ToJson(summary)));
        }

        IEnumerator Post(string path, string json)
        {
            using var req = new UnityWebRequest(_baseUrl + path, "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 5;
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
                Debug.LogWarning($"[E3HttpResultStore] POST {path} falló: {req.error}. " +
                                 "Los datos quedaron guardados localmente.");
        }
    }
}
