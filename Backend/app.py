"""
PhishingVR — Backend de telemetría del escenario E3_Smishing.

Recibe las decisiones y resúmenes de sesión que envía el Quest 3 (o el editor
de Unity en Play Mode) y los guarda en SQLite. Anónimo por diseño: solo se
almacena lo que manda la app (GUID de sesión + métricas), nunca IPs ni
identificadores del dispositivo.

Uso:
    python app.py            # escucha en 0.0.0.0:5000 (toda la LAN)

Endpoints:
    GET  /health             → ping de vida
    POST /api/e3/decisions   → una decisión de chat (JSON de E3ChatDecision)
    POST /api/e3/sessions    → resumen de sesión (JSON de E3SessionSummary)
    GET  /api/e3/stats       → conteos y precisión global (para verificar)
"""

import os
import sqlite3
from datetime import datetime, timezone

from flask import Flask, jsonify, request

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
DB_PATH = os.environ.get("E3_DB", os.path.join(BASE_DIR, "data", "e3_smishing.db"))

SCHEMA = """
CREATE TABLE IF NOT EXISTS decisions (
    id               INTEGER PRIMARY KEY AUTOINCREMENT,
    session_id       TEXT NOT NULL,
    chat_id          TEXT NOT NULL,
    sender           TEXT,
    is_phishing      INTEGER NOT NULL,
    trusted          INTEGER NOT NULL,
    correct          INTEGER NOT NULL,
    decision_time_ms REAL,
    visit_count      INTEGER,
    total_view_ms    REAL,
    answer_index     INTEGER,
    timestamp_utc    TEXT,
    received_utc     TEXT NOT NULL,
    UNIQUE (session_id, chat_id)
);

CREATE TABLE IF NOT EXISTS sessions (
    id              INTEGER PRIMARY KEY AUTOINCREMENT,
    session_id      TEXT NOT NULL UNIQUE,
    chats_total     INTEGER,
    correct_count   INTEGER,
    accuracy        REAL,
    avg_decision_ms REAL,
    started_utc     TEXT,
    finished_utc    TEXT,
    received_utc    TEXT NOT NULL
);
"""


def get_db() -> sqlite3.Connection:
    con = sqlite3.connect(DB_PATH)
    con.execute("PRAGMA journal_mode=WAL")
    con.execute("PRAGMA foreign_keys=ON")
    return con


def init_db() -> None:
    os.makedirs(os.path.dirname(DB_PATH), exist_ok=True)
    with get_db() as con:
        con.executescript(SCHEMA)


def now_utc() -> str:
    return datetime.now(timezone.utc).isoformat()


app = Flask(__name__)
init_db()


@app.get("/health")
def health():
    return jsonify(ok=True, db=os.path.basename(DB_PATH))


@app.post("/api/e3/decisions")
def add_decision():
    d = request.get_json(force=True, silent=True)
    if not d or "sessionId" not in d or "chatId" not in d:
        return jsonify(ok=False, error="JSON inválido: faltan sessionId/chatId"), 400

    with get_db() as con:
        cur = con.execute(
            """INSERT OR IGNORE INTO decisions
               (session_id, chat_id, sender, is_phishing, trusted, correct,
                decision_time_ms, visit_count, total_view_ms, answer_index,
                timestamp_utc, received_utc)
               VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)""",
            (
                d["sessionId"],
                d["chatId"],
                d.get("senderName"),
                1 if d.get("isPhishing") else 0,
                1 if d.get("trusted") else 0,
                1 if d.get("correct") else 0,
                d.get("decisionTimeMs"),
                d.get("visitCount"),
                d.get("totalViewMs"),
                d.get("answerIndex"),
                d.get("timestampUtc"),
                now_utc(),
            ),
        )
    # rowcount 0 = ya existía (reintento del cliente): responder ok igual.
    return jsonify(ok=True, inserted=cur.rowcount == 1)


@app.post("/api/e3/sessions")
def add_session():
    s = request.get_json(force=True, silent=True)
    if not s or "sessionId" not in s:
        return jsonify(ok=False, error="JSON inválido: falta sessionId"), 400

    with get_db() as con:
        cur = con.execute(
            """INSERT OR IGNORE INTO sessions
               (session_id, chats_total, correct_count, accuracy,
                avg_decision_ms, started_utc, finished_utc, received_utc)
               VALUES (?, ?, ?, ?, ?, ?, ?, ?)""",
            (
                s["sessionId"],
                s.get("chatsTotal"),
                s.get("correctCount"),
                s.get("accuracy"),
                s.get("avgDecisionMs"),
                s.get("startedUtc"),
                s.get("finishedUtc"),
                now_utc(),
            ),
        )
    return jsonify(ok=True, inserted=cur.rowcount == 1)


@app.get("/api/e3/decisions/recent")
def recent_decisions():
    """Últimas decisiones guardadas, para revisar desde el navegador.
    Parámetro opcional: ?limit=N (por defecto 20, máximo 200)."""
    limit = min(int(request.args.get("limit", 20)), 200)
    with get_db() as con:
        con.row_factory = sqlite3.Row
        rows = con.execute(
            "SELECT * FROM decisions ORDER BY id DESC LIMIT ?", (limit,)
        ).fetchall()
    return jsonify([dict(r) for r in rows])


@app.get("/api/e3/stats")
def stats():
    with get_db() as con:
        decisions = con.execute("SELECT COUNT(*) FROM decisions").fetchone()[0]
        sessions = con.execute("SELECT COUNT(*) FROM sessions").fetchone()[0]
        row = con.execute(
            """SELECT AVG(correct) * 100.0, AVG(decision_time_ms)
               FROM decisions"""
        ).fetchone()
    return jsonify(
        decisions=decisions,
        sessions=sessions,
        accuracy_pct=round(row[0], 1) if row[0] is not None else None,
        avg_decision_ms=round(row[1], 0) if row[1] is not None else None,
    )


if __name__ == "__main__":
    # 0.0.0.0 para que el Quest llegue por la IP LAN del PC.
    app.run(host="0.0.0.0", port=5000)
