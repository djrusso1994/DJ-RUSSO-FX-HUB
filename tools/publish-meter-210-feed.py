import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="2.0.10"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="2.0.9"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-visual-evolution-210" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-visual-evolution-210\",\"productId\":\"meter-x\",\"version\":\"2.0.10\",\"date\":\"2026-12-12\",\"title\":[\"Visual Evolution\",\"Visual Evolution\",\"Visual Evolution\",\"Visual Evolution\",\"Visual Evolution\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"improved\",\"lines\":[[\"Seven default analyzers, three selector groups, animated close/reopen and panel reflow. Particular shuffle with crossfade and confirmed reset. Wheel and resize fixes require real hardware testing.\",\"Primi sette analizzatori predefiniti, selettore a tre gruppi, chiusura e riapertura animate e riassestamento dei pannelli. Shuffle Particular con sfumatura e ripristino con conferma. Rotellina e resize da verificare su hardware reale.\",\"Siete analizadores por defecto, tres grupos, cierre y reapertura animados. FX aleatorio con fundido y restauración confirmada. Rueda y redimensionado pendientes de prueba real.\",\"Sept analyseurs par défaut, trois groupes, fermeture et réouverture animées. FX aléatoire avec fondu et réinitialisation confirmée. Molette et redimensionnement à tester sur matériel réel.\",\"Sieben Standardanalysatoren, drei Gruppen, animiertes Schließen und Öffnen. Zufalls-FX mit Überblendung und bestätigtes Zurücksetzen. Mausrad und Größenänderung auf echter Hardware testen.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
