import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="3.0.1"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="3.0.0"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-evolution-301" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-evolution-301\",\"productId\":\"meter-x\",\"version\":\"3.0.1\",\"date\":\"2026-12-13\",\"title\":[\"Graphics refinement\",\"Rifinitura grafica\",\"Refinamiento gráfico\",\"Affinement graphique\",\"Grafikoptimierung\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"improved\",\"lines\":[[\"More spacing, vector theme page icons and a compact random theme switch.\",\"Più spaziatura, icone vettoriali nelle pagine dei temi e interruttore tema casuale compatto.\",\"Más espacio, iconos vectoriales de temas e interruptor aleatorio compacto.\",\"Espacement accru, icônes vectorielles des thèmes et interrupteur aléatoire compact.\",\"Mehr Abstand, Vektorsymbole für Themenseiten und kompakter Zufallsschalter.\"]]},{\"kind\":\"performance\",\"lines\":[[\"Smaller optional live preview with 16 bars at a 10 FPS timer, without particle and reactive scene rendering. Main analyzer target unchanged.\",\"Anteprima live più piccola e disattivabile, 16 barre con timer a 10 FPS, senza rendering di particelle e scene reattive. Obiettivo FPS principale invariato.\",\"Vista previa opcional más pequeña, 16 barras a 10 FPS, sin partículas ni escenas reactivas. Objetivo de FPS principal sin cambios.\",\"Aperçu facultatif réduit, 16 barres à 10 FPS, sans particules ni scènes réactives. Cible FPS principale inchangée.\",\"Kleinere optionale Vorschau, 16 Balken bei 10 FPS, ohne Partikel und reaktive Szenen. Haupt-FPS-Ziel unverändert.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
