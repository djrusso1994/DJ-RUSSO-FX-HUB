import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="2.0.14"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="2.0.12"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-visual-evolution-214" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-visual-evolution-214\",\"productId\":\"meter-x\",\"version\":\"2.0.14\",\"date\":\"2026-12-12\",\"title\":[\"Overlay performance\",\"Prestazioni overlay\",\"Rendimiento overlay\",\"Performances overlay\",\"Overlay-Leistung\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"improved\",\"lines\":[[\"Clickable Settings and Close in overlay; adaptive rendering budget without changing saved preferences. OBS and YouTube testing pending.\",\"Impostazioni e X cliccabili in overlay; rendering adattivo senza modificare le preferenze salvate. Test OBS e YouTube da eseguire.\",\"Ajustes y cierre accesibles en overlay; renderizado adaptativo sin cambiar preferencias. Pruebas OBS y YouTube pendientes.\",\"Paramètres et fermeture accessibles en overlay; rendu adaptatif sans modifier les préférences. Tests OBS et YouTube à effectuer.\",\"Einstellungen und Schließen im Overlay anklickbar; adaptives Rendering ohne Änderung gespeicherter Einstellungen. OBS- und YouTube-Tests ausstehend.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
