import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="3.0.3"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="3.0.2"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-evolution-303" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-evolution-303\",\"productId\":\"meter-x\",\"version\":\"3.0.3\",\"date\":\"2026-12-13\",\"title\":[\"Settings polish\",\"Rifinitura impostazioni\",\"Ajustes refinados\",\"Réglages affinés\",\"Verfeinerte Einstellungen\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"improved\",\"lines\":[[\"Improved spacing in the 30-theme gallery, clearer selected-theme marker and cleaner static color icons.\",\"Spaziatura migliorata nella griglia dei 30 temi, selezione più evidente e icone colore statiche più pulite.\",\"Mejor espaciado en la galería de 30 temas, selección más clara e iconos estáticos más limpios.\",\"Espacement amélioré dans la galerie de 30 thèmes, sélection plus visible et icônes statiques plus nettes.\",\"Verbesserte Abstände in der Galerie mit 30 Themen, deutlichere Auswahl und klarere statische Farbsymbole.\"],[\"Compact preview and random-theme switches without double card rendering; preview separate from the animated panel.\",\"Interruttori Anteprima e Casuale compatti senza doppio riquadro; anteprima separata dal pannello animato.\",\"Interruptores compactos de vista previa y tema aleatorio sin doble marco; vista previa separada del panel animado.\",\"Interrupteurs compacts sans double cadre ; aperçu séparé du panneau animé.\",\"Kompakte Schalter ohne doppelten Rahmen; Vorschau getrennt vom animierten Bereich.\"]]},{\"kind\":\"performance\",\"lines\":[[\"Preview remains optional; real-hardware FPS validation pending.\",\"Anteprima facoltativa; verifica FPS su hardware reale ancora necessaria.\",\"Vista previa opcional; FPS pendientes de verificación en hardware real.\",\"Aperçu facultatif ; validation FPS sur matériel réel à faire.\",\"Optionale Vorschau; FPS-Test auf realer Hardware steht aus.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
