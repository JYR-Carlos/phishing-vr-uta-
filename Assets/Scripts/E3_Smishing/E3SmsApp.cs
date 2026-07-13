using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PhishingVR.E3
{
    /// <summary>
    /// App de mensajería del teléfono virtual (estilo SMS de fábrica).
    ///
    /// - Bandeja de entrada con varios chats (mezcla de smishing y mensajes legítimos).
    /// - El usuario puede entrar a cada chat pero NO puede escribir: en lugar del
    ///   campo de texto hay dos botones: "Confiar" y "No confiar".
    /// - Al entrar a un chat parte un cronómetro invisible; volver atrás lo reinicia.
    /// - Al decidir: se guarda la decisión + tiempo (vía IE3ResultStore) y el chat
    ///   queda bloqueado (se puede releer, no cambiar la respuesta).
    /// - Al responder todos los chats se guarda el resumen de sesión y se dispara
    ///   OnAllChatsAnswered (gancho para E3Manager / ScenarioResult).
    ///
    /// Toda la UI se construye por código dentro del canvas del teléfono (400x800),
    /// así el contenido de los chats se edita solo en datos, sin tocar la escena.
    /// </summary>
    public class E3SmsApp : MonoBehaviour
    {
        [Header("Contenido del entrenamiento")]
        public List<E3ChatDefinition> chats = new List<E3ChatDefinition>();
        [Tooltip("Barajar el orden de los chats al iniciar (por defecto fijo, para comparar entre participantes).")]
        public bool randomizeOrder = false;

        [Header("Servidor (opcional)")]
        [Tooltip("URL base del backend Flask del PC, ej. http://192.168.1.20:5000 — vacío = solo guardado local.")]
        public string serverUrl = "";

        public event Action OnAllChatsAnswered;
        public IE3ResultStore Store { get; set; } // inyectable; por defecto E3FileResultStore

        // ── colores de la app ────────────────────────────────────────────────
        static readonly Color ColHeader   = new Color32(0x2D, 0x6C, 0xDF, 0xFF);
        static readonly Color ColBg       = new Color32(0xF4, 0xF5, 0xF7, 0xFF);
        static readonly Color ColRow      = Color.white;
        static readonly Color ColRowDone  = new Color32(0xE3, 0xE5, 0xE8, 0xFF);
        static readonly Color ColBubble   = new Color32(0xE9, 0xE9, 0xEB, 0xFF);
        static readonly Color ColText     = new Color32(0x16, 0x16, 0x18, 0xFF);
        static readonly Color ColTextSoft = new Color32(0x6B, 0x6F, 0x76, 0xFF);
        static readonly Color ColTrust    = new Color32(0x16, 0xA3, 0x4A, 0xFF);
        static readonly Color ColDistrust = new Color32(0xDC, 0x26, 0x26, 0xFF);

        class ChatState
        {
            public E3ChatDefinition def;
            public bool answered;
            public bool trusted;
            public int visits;
            public float totalViewMs;
            public TextMeshProUGUI rowStatus;
            public Image rowBg;
        }

        readonly List<ChatState> _states = new List<ChatState>();
        RectTransform _root, _inboxView, _chatView, _chatMessages;
        TextMeshProUGUI _inboxTitle, _chatTitle, _lockedLabel;
        GameObject _decisionBar, _lockedBar;
        ChatState _openChat;
        float _enterTime;      // Time.unscaledTime al entrar al chat abierto
        int _answeredCount;
        string _startedUtc;
        bool _built;

        void Awake()
        {
            Store ??= string.IsNullOrWhiteSpace(serverUrl)
                ? new E3FileResultStore()
                : (IE3ResultStore)new E3HttpResultStore(new E3FileResultStore(), serverUrl, this);
            _startedUtc = DateTime.UtcNow.ToString("o");

            if (chats == null || chats.Count == 0)
                chats = E3DefaultChats.Create();
            if (randomizeOrder)
                chats = chats.OrderBy(_ => UnityEngine.Random.value).ToList();

            foreach (var def in chats)
                _states.Add(new ChatState { def = def });

            BuildUi();
            ShowInbox();
        }

        // ── navegación y cronómetro ──────────────────────────────────────────

        void ShowInbox()
        {
            // Volver atrás reinicia el cronómetro del chat que se estaba revisando:
            // se acumula lo visto en totalViewMs pero el tiempo de decisión parte
            // de cero en la próxima visita.
            if (_openChat != null && !_openChat.answered)
                _openChat.totalViewMs += ElapsedMs();
            _openChat = null;

            _chatView.gameObject.SetActive(false);
            _inboxView.gameObject.SetActive(true);
        }

        void OpenChat(ChatState state)
        {
            _openChat = state;
            if (!state.answered)
            {
                state.visits++;
                _enterTime = Time.unscaledTime; // cronómetro invisible
            }

            _chatTitle.text = state.def.senderName;
            RebuildMessages(state);
            _decisionBar.SetActive(!state.answered);
            _lockedBar.SetActive(state.answered);
            if (state.answered)
                _lockedLabel.text = state.trusted
                    ? "Ya respondiste: Confiar"
                    : "Ya respondiste: No confiar";

            _inboxView.gameObject.SetActive(false);
            _chatView.gameObject.SetActive(true);
        }

        void Decide(bool trusted)
        {
            if (_openChat == null || _openChat.answered) return;

            float decisionMs = ElapsedMs();
            _openChat.totalViewMs += decisionMs;
            _openChat.answered = true;
            _openChat.trusted = trusted;
            _answeredCount++;

            var d = new E3ChatDecision
            {
                sessionId = Store.SessionId,
                chatId = _openChat.def.chatId,
                senderName = _openChat.def.senderName,
                isPhishing = _openChat.def.isPhishing,
                trusted = trusted,
                correct = trusted == !_openChat.def.isPhishing,
                decisionTimeMs = decisionMs,
                visitCount = _openChat.visits,
                totalViewMs = _openChat.totalViewMs,
                answerIndex = _answeredCount,
                timestampUtc = DateTime.UtcNow.ToString("o"),
            };
            Store.SaveDecision(d);
            Debug.Log($"[E3SmsApp] {d.chatId}: {(trusted ? "Confiar" : "No confiar")} " +
                      $"({(d.correct ? "correcto" : "incorrecto")}) en {decisionMs:F0} ms");

            // Bloquear el chat: fuera botones, se marca en la bandeja.
            _decisionBar.SetActive(false);
            _lockedBar.SetActive(true);
            _lockedLabel.text = trusted ? "Ya respondiste: Confiar" : "Ya respondiste: No confiar";
            _openChat.rowStatus.text = "Respondido";
            _openChat.rowBg.color = ColRowDone;

            if (_answeredCount == _states.Count)
                FinishSession();
        }

        float ElapsedMs() => (Time.unscaledTime - _enterTime) * 1000f;

        void FinishSession()
        {
            var decisions = _states.Count(s => s.answered);
            var correct = _states.Count(s => s.answered && s.trusted == !s.def.isPhishing);
            Store.SaveSessionSummary(new E3SessionSummary
            {
                sessionId = Store.SessionId,
                chatsTotal = _states.Count,
                correctCount = correct,
                accuracy = decisions > 0 ? (float)correct / decisions : 0f,
                avgDecisionMs = 0f, // el detalle por chat ya está en e3_decisions.csv
                startedUtc = _startedUtc,
                finishedUtc = DateTime.UtcNow.ToString("o"),
            });
            _inboxTitle.text = "Mensajes — Completado";
            Debug.Log($"[E3SmsApp] Entrenamiento completado: {correct}/{_states.Count} correctos.");
            OnAllChatsAnswered?.Invoke();

            // TODO: aquí puede conectarse E3Manager para emitir el ScenarioResult
            // agregado hacia TelemetryManager cuando se integre con MainScene.
        }

        // ── construcción de la UI ────────────────────────────────────────────

        void BuildUi()
        {
            if (_built) return;
            _built = true;

            _root = Panel("E3_SmsAppRoot", (RectTransform)transform, ColBg);
            Stretch(_root);

            BuildInbox();
            BuildChatView();
        }

        void BuildInbox()
        {
            _inboxView = Panel("InboxView", _root, ColBg);
            Stretch(_inboxView);

            var header = Panel("Header", _inboxView, ColHeader);
            TopBar(header, 80);
            _inboxTitle = Text("Title", header, "Mensajes", 32, Color.white, FontStyles.Bold);
            Stretch((RectTransform)_inboxTitle.transform, 24, 0, 0, 0);
            _inboxTitle.alignment = TextAlignmentOptions.MidlineLeft;

            var scroll = MakeScroll("InboxScroll", _inboxView, 80, 0, out var content);
            foreach (var state in _states)
            {
                var row = Panel("Row_" + state.def.chatId, content, ColRow);
                var le = row.gameObject.AddComponent<LayoutElement>();
                le.minHeight = le.preferredHeight = 96;
                state.rowBg = row.GetComponent<Image>();

                var sender = Text("Sender", row, state.def.senderName, 26, ColText, FontStyles.Bold);
                Place(sender.rectTransform, 24, -8, 300, 40, top: true);
                sender.alignment = TextAlignmentOptions.MidlineLeft;

                string preview = state.def.messages.Count > 0 ? state.def.messages[0].text : "";
                var prev = Text("Preview", row, preview, 20, ColTextSoft, FontStyles.Normal);
                Place(prev.rectTransform, 24, -50, 300, 34, top: true);
                prev.alignment = TextAlignmentOptions.MidlineLeft;
                prev.textWrappingMode = TextWrappingModes.NoWrap;
                prev.overflowMode = TextOverflowModes.Ellipsis;

                state.rowStatus = Text("Status", row, "", 18, ColTextSoft, FontStyles.Italic);
                Place(state.rowStatus.rectTransform, -140, -8, 130, 34, top: true, right: true);
                state.rowStatus.alignment = TextAlignmentOptions.MidlineRight;

                var btn = row.gameObject.AddComponent<Button>();
                btn.targetGraphic = state.rowBg;
                var captured = state;
                btn.onClick.AddListener(() => OpenChat(captured));

                var sep = Panel("Sep", row, new Color(0, 0, 0, 0.08f));
                Place(sep, 0, 0, 400, 2, top: false);
            }
        }

        void BuildChatView()
        {
            _chatView = Panel("ChatView", _root, ColBg);
            Stretch(_chatView);

            var header = Panel("Header", _chatView, ColHeader);
            TopBar(header, 80);

            var back = MakeButton("BackBtn", header, "<  Volver", 24, new Color(1, 1, 1, 0.18f), Color.white);
            Place((RectTransform)back.transform, 12, 0, 140, 56, top: false);
            var backRt = (RectTransform)back.transform;
            backRt.anchorMin = new Vector2(0, 0.5f); backRt.anchorMax = new Vector2(0, 0.5f);
            backRt.pivot = new Vector2(0, 0.5f);
            backRt.anchoredPosition = new Vector2(12, 0);
            back.onClick.AddListener(ShowInbox);

            _chatTitle = Text("Title", header, "", 28, Color.white, FontStyles.Bold);
            Stretch(_chatTitle.rectTransform, 170, 0, 10, 0);
            _chatTitle.alignment = TextAlignmentOptions.MidlineLeft;

            var scroll = MakeScroll("MsgScroll", _chatView, 80, 100, out var content);
            _chatMessages = content;

            // Barra de decisión: reemplaza el campo de texto típico del SMS.
            _decisionBar = Panel("DecisionBar", _chatView, Color.white).gameObject;
            BottomBar((RectTransform)_decisionBar.transform, 100);
            var trust = MakeButton("BtnConfiar", (RectTransform)_decisionBar.transform, "Confiar", 26, ColTrust, Color.white);
            AnchorHalf((RectTransform)trust.transform, left: true);
            trust.onClick.AddListener(() => Decide(true));
            var distrust = MakeButton("BtnNoConfiar", (RectTransform)_decisionBar.transform, "No confiar", 26, ColDistrust, Color.white);
            AnchorHalf((RectTransform)distrust.transform, left: false);
            distrust.onClick.AddListener(() => Decide(false));

            // Barra de chat bloqueado (ya respondido).
            _lockedBar = Panel("LockedBar", _chatView, ColRowDone).gameObject;
            BottomBar((RectTransform)_lockedBar.transform, 100);
            _lockedLabel = Text("LockedLabel", (RectTransform)_lockedBar.transform, "", 24, ColTextSoft, FontStyles.Italic);
            Stretch(_lockedLabel.rectTransform);
            _lockedLabel.alignment = TextAlignmentOptions.Center;
        }

        void RebuildMessages(ChatState state)
        {
            for (int i = _chatMessages.childCount - 1; i >= 0; i--)
                Destroy(_chatMessages.GetChild(i).gameObject);

            foreach (var msg in state.def.messages)
            {
                var bubble = Panel("Bubble", _chatMessages, ColBubble);
                var vlg = bubble.gameObject.AddComponent<VerticalLayoutGroup>();
                vlg.padding = new RectOffset(18, 18, 12, 12);
                vlg.spacing = 4;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = false;
                vlg.childForceExpandHeight = false;
                vlg.childAlignment = TextAnchor.UpperLeft;

                var body = Text("Body", bubble, msg.text, 22, ColText, FontStyles.Normal);
                body.alignment = TextAlignmentOptions.TopLeft;
                body.textWrappingMode = TextWrappingModes.Normal;
                var bodyLe = body.gameObject.AddComponent<LayoutElement>();
                bodyLe.preferredWidth = 300;

                var time = Text("Time", bubble, msg.timeLabel, 16, ColTextSoft, FontStyles.Normal);
                time.alignment = TextAlignmentOptions.MidlineRight;
            }
        }

        // ── helpers UGUI ─────────────────────────────────────────────────────

        static RectTransform Panel(string name, RectTransform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return rt;
        }

        static TextMeshProUGUI Text(string name, RectTransform parent, string text, float size, Color color, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.raycastTarget = false;
            return tmp;
        }

        static Button MakeButton(string name, RectTransform parent, string label, float fontSize, Color bg, Color fg)
        {
            var rt = Panel(name, parent, bg);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = rt.GetComponent<Image>();
            var txt = Text("Label", rt, label, fontSize, fg, FontStyles.Bold);
            Stretch(txt.rectTransform);
            txt.alignment = TextAlignmentOptions.Center;
            return btn;
        }

        static RectTransform MakeScroll(string name, RectTransform parent, float topOffset, float bottomOffset, out RectTransform content)
        {
            var area = Panel(name, parent, Color.clear);
            Stretch(area, 0, 0, topOffset, bottomOffset);
            area.gameObject.AddComponent<RectMask2D>();

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.layer = parent.gameObject.layer;
            content = (RectTransform)contentGo.transform;
            content.SetParent(area, false);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;

            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10;
            vlg.padding = new RectOffset(12, 12, 12, 12);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = area.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;
            return area;
        }

        static void Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        static void TopBar(RectTransform rt, float height)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(0, -height);
            rt.offsetMax = Vector2.zero;
        }

        static void BottomBar(RectTransform rt, float height)
        {
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = new Vector2(0, height);
        }

        static void AnchorHalf(RectTransform rt, bool left)
        {
            rt.anchorMin = left ? new Vector2(0, 0) : new Vector2(0.5f, 0);
            rt.anchorMax = left ? new Vector2(0.5f, 1) : new Vector2(1, 1);
            rt.offsetMin = new Vector2(left ? 14 : 7, 14);
            rt.offsetMax = new Vector2(left ? -7 : -14, -14);
        }

        static void Place(RectTransform rt, float x, float y, float w, float h, bool top = true, bool right = false)
        {
            var ax = right ? 1f : 0f;
            var ay = top ? 1f : 0f;
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(right ? 1f : 0f, top ? 1f : 0f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, y);
        }
    }
}
