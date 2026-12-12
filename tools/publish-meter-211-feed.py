import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="2.0.11"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="2.0.10"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-visual-evolution-211" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-visual-evolution-211\",\"productId\":\"meter-x\",\"version\":\"2.0.11\",\"date\":\"2026-12-12\",\"title\":[\"Visual Evolution\",\"Visual Evolution\",\"Visual Evolution\",\"Visual Evolution\",\"Visual Evolution\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"improved\",\"lines\":[[\"Centered settings tabs and analyzer selector, Info last, and 21 distinct analyzer icons. Shuffle changes Particular and reactive scenes with crossfade. Revised wheel routing and nonmodal resize; real hardware testing is still needed.\",\"Schede e selettori centrati, Info per ultima e 21 icone distinte. Casuale FX cambia Particular e scene reattive con sfumatura. Rotellina e resize non modale rivisti, da verificare su hardware reale.\",\"Pestañas y selectores centrados, Info al final y 21 iconos distintos. FX aleatorio cambia partículas y escenas con fundido. Rueda y redimensionado pendientes de prueba real.\",\"Onglets et sélecteurs centrés, Info en dernier et 21 icônes distinctes. FX aléatoire change particules et scènes avec fondu. Molette et redimensionnement à tester sur matériel réel.\",\"Zentrierte Registerkarten und Auswahl, Info zuletzt, 21 individuelle Symbole. Zufalls-FX wechselt Partikel und Szenen mit Überblendung. Mausrad und Größenänderung auf echter Hardware testen.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
