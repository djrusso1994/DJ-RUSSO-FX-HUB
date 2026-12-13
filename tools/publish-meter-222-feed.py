import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="2.0.22"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="2.0.21"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-visual-evolution-222" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-visual-evolution-222\",\"productId\":\"meter-x\",\"version\":\"2.0.22\",\"date\":\"2026-12-13\",\"title\":[\"Settings & layout\",\"Impostazioni e layout\",\"Ajustes y diseño\",\"Réglages et disposition\",\"Einstellungen und Layout\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"improved\",\"lines\":[[\"Separate effects labels and compact menus, improved analyzer spacing, distinct FX icons, resize buffer reuse and lower scene rendering cost under load. Visual approval and real 60 FPS still pending.\",\"Etichette degli effetti separate, menu più compatti, spaziature degli analizzatori, icone FX distinte, riuso dei buffer e riduzione del costo delle scene sotto carico. Verifica visiva e 60 FPS reali ancora da confermare.\",\"Etiquetas separadas, menús compactos, espaciado de analizadores, iconos FX distintos, reutilización de búferes y menor coste gráfico. Validación visual y 60 FPS pendientes.\",\"Libellés séparés, menus compacts, espacement des analyseurs, icônes FX distinctes, réutilisation des tampons et coût graphique réduit. Validation visuelle et 60 FPS à confirmer.\",\"Separate Beschriftungen, kompakte Menüs, Analyzer-Abstände, eigene FX-Symbole, Pufferwiederverwendung und geringere Grafiklast. Sichtprüfung und 60 FPS noch offen.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
