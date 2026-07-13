# Backend E3_Smishing — Telemetría en SQLite

Servidor Flask que recibe las decisiones del escenario de smishing (E3) y las
guarda en `Backend/data/e3_smishing.db` (SQLite). El visor **siempre** guarda
también archivos locales (CSV/JSONL en `persistentDataPath`); este servidor es
la copia centralizada.

## Requisitos

- Python 3.10+ (probado con 3.12)

## Instalación (una vez)

```powershell
cd Backend
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements.txt
```

## Ejecutar el servidor

```powershell
cd Backend
.\.venv\Scripts\python.exe app.py
```

Escucha en `0.0.0.0:5000` (toda la red local). La primera vez Windows
preguntará por el firewall: **permitir en redes privadas**, o el Quest no
podrá conectarse.

## Conectar Unity / el Quest

1. Averigua la IP LAN del PC: `ipconfig` → "Dirección IPv4" (ej. `192.168.1.20`).
2. En Unity, escena `E3_Smishing`, selecciona `Phone Canvas` → componente
   **E3SmsApp** → campo **Server Url** → `http://192.168.1.20:5000`
   (¡no `localhost`! desde el Quest, localhost es el propio visor).
   Si el campo queda vacío, la app solo guarda local (modo offline).
3. Para builds Android: en **Player Settings → Other Settings** activar
   *Allow downloads over HTTP* (es HTTP plano dentro de la LAN).

## Verificar que llegan datos

- `GET http://localhost:5000/health` → ping.
- `GET http://localhost:5000/api/e3/stats` → conteos y precisión global.
- La BD se puede abrir con cualquier visor SQLite (DB Browser for SQLite,
  la extensión SQLite de VS Code, o `python -c "..."`).

## Prueba con datos sintéticos

Con el servidor corriendo:

```powershell
.\.venv\Scripts\python.exe seed_test.py           # inserta ~1000 decisiones de prueba
.\.venv\Scripts\python.exe seed_test.py --clean   # las borra (prefijo synthetic_)
```

## Esquema

- **decisions** — una fila por decisión de chat: sesión (GUID anónimo), chat,
  verdad de terreno, decisión (confiar/no), acierto, tiempo de decisión (ms),
  visitas previas, tiempo total de lectura, orden de respuesta.
  `UNIQUE(session_id, chat_id)` hace idempotentes los reintentos del cliente.
- **sessions** — una fila por sesión completada (resumen y precisión).

Sin datos personales: no se registran IPs ni identificadores del dispositivo.
