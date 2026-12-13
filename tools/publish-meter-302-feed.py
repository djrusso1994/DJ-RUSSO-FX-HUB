import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="3.0.2"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="3.0.1"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-evolution-302" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-evolution-302\",\"productId\":\"meter-x\",\"version\":\"3.0.2\",\"date\":\"2026-12-13\",\"title\":[\"Theme gallery & settings\",\"Galleria temi e impostazioni\",\"Galería de temas y ajustes\",\"Galerie de thèmes et réglages\",\"Themengalerie und Einstellungen\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"new\",\"lines\":[[\"30 themes in a single adaptive gallery, preserving previous theme IDs.\",\"30 temi in una sola griglia adattiva, conservando gli identificativi dei temi precedenti.\",\"30 temas en una galería adaptable, conservando los identificadores anteriores.\",\"30 thèmes dans une galerie adaptative, identifiants précédents conservés.\",\"30 Themen in einem adaptiven Raster, bisherige IDs bleiben erhalten.\"]]},{\"kind\":\"improved\",\"lines\":[[\"Compact random theme switch, optional preview only in Effects, and close-button interaction feedback.\",\"Tema casuale compatto, anteprima facoltativa solo in Effetti e feedback della X di chiusura.\",\"Interruptor aleatorio compacto, vista previa opcional solo en Efectos y respuesta del botón de cierre.\",\"Interrupteur aléatoire compact, aperçu facultatif uniquement dans Effets et retour du bouton de fermeture.\",\"Kompakter Zufallsschalter, optionale Vorschau nur in Effekten und Schließen-Feedback.\"]]},{\"kind\":\"performance\",\"lines\":[[\"No continuous graphics preview in the theme gallery. Main analyzer FPS target unchanged; real hardware validation pending.\",\"Nessuna anteprima continua nella galleria dei temi. Obiettivo FPS principale invariato; verifica su hardware reale ancora necessaria.\",\"Sin vista previa continua en la galería. Objetivo FPS principal sin cambios; validación real pendiente.\",\"Pas d’aperçu continu dans la galerie. Cible FPS principale inchangée ; validation réelle à faire.\",\"Keine kontinuierliche Vorschau in der Themengalerie. Haupt-FPS-Ziel unverändert; Hardwaretest ausstehend.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
