import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="2.0.21"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="2.0.20"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-visual-evolution-221" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-visual-evolution-221\",\"productId\":\"meter-x\",\"version\":\"2.0.21\",\"date\":\"2026-12-13\",\"title\":[\"Rendering & readouts\",\"Rendering e valori\",\"Renderizado y lecturas\",\"Rendu et valeurs\",\"Rendering und Messwerte\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"improved\",\"lines\":[[\"Removed an avoidable frame skip, reused resize buffers, cached FFT windows, added vector metric icons and subtle graph motion. Real-world 60 FPS still needs testing.\",\"Eliminato un salto di fotogramma evitabile, riutilizzati buffer durante il resize, memorizzate finestre FFT, aggiunte icone vettoriali ai valori e micro-movimento dei grafici. I 60 FPS effettivi restano da verificare.\",\"Menos saltos de fotogramas, búferes reutilizados, ventanas FFT en caché, iconos de lectura y movimiento suave. Los 60 FPS reales aún deben probarse.\",\"Sauts d’images réduits, réutilisation des tampons, fenêtres FFT en cache, icônes de mesure et mouvement léger. Les 60 FPS réels restent à tester.\",\"Weniger Bildsprünge, wiederverwendete Puffer, FFT-Fenster-Cache, Messwertsymbole und leichte Bewegung. Reale 60 FPS noch zu prüfen.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
