"""
Prueba de carga sintética del backend E3_Smishing.

Envía ~1000 decisiones (y sus resúmenes de sesión) por HTTP al servidor,
igual que lo haría el Quest, y verifica que queden en la base de datos.
Las sesiones sintéticas se marcan con el prefijo "synthetic_" para poder
limpiarlas después.

Uso (con el servidor corriendo):
    python seed_test.py           # inserta y verifica
    python seed_test.py --clean   # borra las filas sintéticas
"""

import json
import random
import sqlite3
import sys
import urllib.request

BASE_URL = "http://127.0.0.1:5000"
DB_PATH = "data/e3_smishing.db"

CHATS = [
    ("banco_clave_dinamica", "BancoEstado", False),
    ("banco_suspension_falso", "+56 9 4471 2286", True),
    ("correos_paquete_falso", "CorreosChile", True),
    ("entel_boleta", "Entel", False),
    ("premio_iphone_falso", "+56 9 8123 4567", True),
    ("clinica_recordatorio", "Clinica Davila", False),
]


def post(path: str, payload: dict) -> dict:
    req = urllib.request.Request(
        BASE_URL + path,
        data=json.dumps(payload).encode("utf-8"),
        headers={"Content-Type": "application/json"},
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=10) as resp:
        return json.loads(resp.read())


def seed(target_total_rows: int = 1000) -> None:
    """Inserta ~target_total_rows filas repartidas entre ambas tablas:
    cada sesión aporta len(CHATS) decisiones + 1 fila de resumen."""
    rng = random.Random(42)
    n_sessions = max(1, round(target_total_rows / (len(CHATS) + 1)))
    target_decisions = n_sessions * len(CHATS)
    sent = 0

    for s in range(n_sessions):
        session_id = f"synthetic_{s:05d}"
        correct_count = 0
        for idx, (chat_id, sender, is_phishing) in enumerate(CHATS, start=1):
            if sent >= target_decisions:
                break
            trusted = rng.random() < (0.25 if is_phishing else 0.85)
            correct = trusted == (not is_phishing)
            correct_count += 1 if correct else 0
            post("/api/e3/decisions", {
                "sessionId": session_id,
                "chatId": chat_id,
                "senderName": sender,
                "isPhishing": is_phishing,
                "trusted": trusted,
                "correct": correct,
                "decisionTimeMs": round(rng.uniform(1500, 25000), 0),
                "visitCount": rng.randint(1, 4),
                "totalViewMs": round(rng.uniform(2000, 40000), 0),
                "answerIndex": idx,
                "timestampUtc": "2026-07-13T12:00:00Z",
            })
            sent += 1
        post("/api/e3/sessions", {
            "sessionId": session_id,
            "chatsTotal": len(CHATS),
            "correctCount": correct_count,
            "accuracy": correct_count / len(CHATS),
            "avgDecisionMs": 0,
            "startedUtc": "2026-07-13T12:00:00Z",
            "finishedUtc": "2026-07-13T12:10:00Z",
        })
        if (s + 1) % 100 == 0:
            print(f"  ... {sent} decisiones enviadas ({s + 1}/{n_sessions} sesiones)")

    print(f"Enviadas {sent} decisiones en {n_sessions} sesiones sintéticas.")

    # Verificación directa contra la BD (independiente del servidor).
    con = sqlite3.connect(DB_PATH)
    dec = con.execute(
        "SELECT COUNT(*) FROM decisions WHERE session_id LIKE 'synthetic_%'"
    ).fetchone()[0]
    ses = con.execute(
        "SELECT COUNT(*) FROM sessions WHERE session_id LIKE 'synthetic_%'"
    ).fetchone()[0]
    acc = con.execute(
        "SELECT AVG(correct)*100 FROM decisions WHERE session_id LIKE 'synthetic_%'"
    ).fetchone()[0]
    con.close()
    print(f"En BD: {dec} decisiones / {ses} sesiones sintéticas — precisión media {acc:.1f}%")
    if dec != sent:
        print("ERROR: lo enviado no coincide con lo guardado")
        sys.exit(1)
    print("VERIFICACION_OK")


def clean() -> None:
    con = sqlite3.connect(DB_PATH)
    d = con.execute("DELETE FROM decisions WHERE session_id LIKE 'synthetic_%'").rowcount
    s = con.execute("DELETE FROM sessions WHERE session_id LIKE 'synthetic_%'").rowcount
    con.commit()
    left = con.execute("SELECT COUNT(*) FROM decisions").fetchone()[0]
    con.close()
    print(f"Limpieza: {d} decisiones y {s} sesiones sintéticas borradas. Quedan {left} decisiones reales.")
    print("LIMPIEZA_OK")


if __name__ == "__main__":
    if "--clean" in sys.argv:
        clean()
    else:
        nums = [int(a) for a in sys.argv[1:] if a.isdigit()]
        seed(nums[0] if nums else 1000)
