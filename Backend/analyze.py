"""
Análisis rápido de la BD del escenario E3_Smishing.
Uso:  python analyze.py   (no requiere el servidor corriendo)
"""

import sqlite3

DB_PATH = "data/e3_smishing.db"


def main() -> None:
    con = sqlite3.connect(DB_PATH)

    total_d = con.execute("SELECT COUNT(*) FROM decisions").fetchone()[0]
    total_s = con.execute("SELECT COUNT(*) FROM sessions").fetchone()[0]
    print(f"Totales: {total_d} decisiones | {total_s} sesiones | {total_d + total_s} filas\n")

    print("Precisión por chat (los que más engañan primero):")
    rows = con.execute(
        """SELECT chat_id, COUNT(*), AVG(correct)*100, AVG(decision_time_ms)
           FROM decisions GROUP BY chat_id ORDER BY AVG(correct)"""
    )
    for chat, n, acc, ms in rows:
        print(f"  {chat:<28} {n:>5} resp | {acc:5.1f}% correcto | {ms:6.0f} ms promedio")

    print("\nComportamiento según tipo de mensaje:")
    rows = con.execute(
        """SELECT is_phishing, AVG(decision_time_ms), AVG(visit_count), AVG(correct)*100
           FROM decisions GROUP BY is_phishing"""
    )
    for is_phish, ms, visits, acc in rows:
        tipo = "phishing" if is_phish else "legítimo"
        print(f"  {tipo:<10} {ms:6.0f} ms | {visits:.2f} visitas | {acc:5.1f}% acierto")

    con.close()


if __name__ == "__main__":
    main()
