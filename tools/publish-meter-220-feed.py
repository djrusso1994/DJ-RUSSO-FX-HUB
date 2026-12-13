import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="2.0.20"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="2.0.19"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-visual-evolution-220" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-visual-evolution-220\",\"productId\":\"meter-x\",\"version\":\"2.0.20\",\"date\":\"2026-12-13\",\"title\":[\"Stability & Motion\",\"Stabilità e movimento\",\"Estabilidad y movimiento\",\"Stabilité et mouvement\",\"Stabilität und Bewegung\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"improved\",\"lines\":[[\"Selected 30/60 FPS target is no longer lowered by Anti-Lag. Seven independent Motion FX, random startup, persistent freeze log (TXT) and improved settings spacing. Actual 60 FPS and OBS/YouTube smoothness still require testing.\",\"L'Anti-Lag non abbassa più la frequenza selezionata 30/60 FPS. Sette Motion FX indipendenti, avvio casuale, log blocchi persistente (TXT) e spaziature migliorate. Fluidità reale a 60 FPS e con OBS/YouTube da verificare.\",\"Anti-Lag mantiene el objetivo de 30/60 FPS. Siete Motion FX, inicio aleatorio, registro de bloqueos (TXT) y ajustes mejorados. Fluidez real pendiente de pruebas.\",\"Anti-Lag conserve la cible 30/60 FPS. Sept Motion FX, démarrage aléatoire, journal de blocage (TXT) et réglages améliorés. Fluidité réelle à tester.\",\"Anti-Lag behält das 30/60-FPS-Ziel bei. Sieben Motion FX, Zufallsstart, Hängerprotokoll (TXT) und verbesserte Einstellungen. Tatsächliche Flüssigkeit noch zu testen.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
