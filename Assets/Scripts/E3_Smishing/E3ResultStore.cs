using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace PhishingVR.E3
{
    /// <summary>
    /// Registro anónimo de una decisión sobre un chat. Sin ningún dato personal:
    /// la sesión se identifica con un GUID aleatorio generado en el dispositivo.
    /// </summary>
    [Serializable]
    public class E3ChatDecision
    {
        public string sessionId;
        public string chatId;
        public string senderName;
        public bool isPhishing;      // verdad de terreno
        public bool trusted;         // true = "Confiar", false = "No confiar"
        public bool correct;         // trusted == !isPhishing
        public float decisionTimeMs; // cronómetro de la visita que terminó en decisión
        public int visitCount;       // cuántas veces entró al chat antes de decidir
        public float totalViewMs;    // tiempo acumulado mirando el chat (todas las visitas)
        public int answerIndex;      // orden en que respondió (1 = primero)
        public string timestampUtc;
    }

    /// <summary>Resumen de la sesión completa (cuando responde todos los chats).</summary>
    [Serializable]
    public class E3SessionSummary
    {
        public string sessionId;
        public int chatsTotal;
        public int correctCount;
        public float accuracy;          // 0..1
        public float avgDecisionMs;
        public string startedUtc;
        public string finishedUtc;
    }

    /// <summary>
    /// Abstracción del almacenamiento. La implementación actual escribe archivos
    /// locales; cuando exista el servidor/BD externa, se agrega otra implementación
    /// (o un decorador que además haga POST) sin tocar la app de mensajería.
    /// </summary>
    public interface IE3ResultStore
    {
        string SessionId { get; }
        void SaveDecision(E3ChatDecision decision);
        void SaveSessionSummary(E3SessionSummary summary);
    }

    /// <summary>
    /// Implementación local en Application.persistentDataPath/E3_Smishing/:
    ///   - e3_decisions.csv  → una fila por decisión, acumulativo entre sesiones
    ///                          (ideal para análisis en Excel/R/Python).
    ///   - e3_sessions.csv   → una fila por sesión completada.
    ///   - session_(guid).jsonl → respaldo por sesión, un JSON por línea.
    /// Cada escritura hace flush inmediato: en Quest la app puede cerrarse
    /// sin pasar por OnApplicationQuit.
    /// </summary>
    public class E3FileResultStore : IE3ResultStore
    {
        const string DecisionsCsvHeader =
            "session_id,chat_id,sender,is_phishing,trusted,correct,decision_time_ms,visit_count,total_view_ms,answer_index,timestamp_utc";
        const string SessionsCsvHeader =
            "session_id,chats_total,correct_count,accuracy,avg_decision_ms,started_utc,finished_utc";

        readonly string _dir;
        readonly string _decisionsCsv;
        readonly string _sessionsCsv;
        readonly string _sessionJsonl;

        public string SessionId { get; }

        public E3FileResultStore()
        {
            SessionId = Guid.NewGuid().ToString("N");
            _dir = Path.Combine(Application.persistentDataPath, "E3_Smishing");
            Directory.CreateDirectory(_dir);
            _decisionsCsv = Path.Combine(_dir, "e3_decisions.csv");
            _sessionsCsv = Path.Combine(_dir, "e3_sessions.csv");
            _sessionJsonl = Path.Combine(_dir, $"session_{SessionId}.jsonl");
            Debug.Log($"[E3ResultStore] Sesión {SessionId} — datos en {_dir}");
        }

        public void SaveDecision(E3ChatDecision d)
        {
            var inv = CultureInfo.InvariantCulture;
            var row = string.Join(",",
                d.sessionId, d.chatId, Csv(d.senderName),
                d.isPhishing ? 1 : 0, d.trusted ? 1 : 0, d.correct ? 1 : 0,
                d.decisionTimeMs.ToString("F0", inv),
                d.visitCount,
                d.totalViewMs.ToString("F0", inv),
                d.answerIndex,
                d.timestampUtc);
            AppendLine(_decisionsCsv, DecisionsCsvHeader, row);
            AppendLine(_sessionJsonl, null, JsonUtility.ToJson(d));
        }

        public void SaveSessionSummary(E3SessionSummary s)
        {
            var inv = CultureInfo.InvariantCulture;
            var row = string.Join(",",
                s.sessionId, s.chatsTotal, s.correctCount,
                s.accuracy.ToString("F3", inv),
                s.avgDecisionMs.ToString("F0", inv),
                s.startedUtc, s.finishedUtc);
            AppendLine(_sessionsCsv, SessionsCsvHeader, row);
            AppendLine(_sessionJsonl, null, JsonUtility.ToJson(s));
        }

        static string Csv(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value.Contains(",") || value.Contains("\"")
                ? "\"" + value.Replace("\"", "\"\"") + "\""
                : value;
        }

        static void AppendLine(string path, string headerIfNew, string line)
        {
            try
            {
                bool isNew = !File.Exists(path);
                using var writer = new StreamWriter(path, append: true, Encoding.UTF8);
                if (isNew && headerIfNew != null) writer.WriteLine(headerIfNew);
                writer.WriteLine(line);
                writer.Flush();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[E3ResultStore] No se pudo escribir {Path.GetFileName(path)}: {ex.Message}");
            }
        }
    }
}
