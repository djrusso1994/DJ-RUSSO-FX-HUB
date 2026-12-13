import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="3.0.0"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="2.0.23"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-evolution-300" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-evolution-300\",\"productId\":\"meter-x\",\"version\":\"3.0.0\",\"date\":\"2026-12-13\",\"title\":[\"Evolution 3.0\",\"Evolution 3.0\",\"Evolution 3.0\",\"Evolution 3.0\",\"Evolution 3.0\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"new\",\"lines\":[[\"24 color themes, arranged in two pages; preserves existing theme IDs.\",\"24 temi cromatici in due pagine; mantiene gli identificativi dei temi esistenti.\",\"24 temas en dos páginas; conserva los identificadores existentes.\",\"24 thèmes sur deux pages ; identifiants existants conservés.\",\"24 Farbthemen auf zwei Seiten; bestehende IDs bleiben erhalten.\"]]},{\"kind\":\"improved\",\"lines\":[[\"Compact settings header, larger preview and coordinated theme refresh including the Settings button.\",\"Intestazione impostazioni compatta, anteprima più grande e aggiornamento coordinato del tema anche sul pulsante Impostazioni.\",\"Cabecera compacta, vista previa ampliada y actualización del tema en el botón Ajustes.\",\"En-tête compact, aperçu agrandi et rafraîchissement du thème du bouton Paramètres.\",\"Kompakte Kopfzeile, größere Vorschau und aktualisierte Themenfarben der Einstellungsschaltfläche.\"]]},{\"kind\":\"performance\",\"lines\":[[\"Adaptive decorative detail after slow frames. Real 60 FPS and OBS/YouTube smoothness still require hardware validation.\",\"Dettagli decorativi adattivi dopo i fotogrammi lenti. I 60 FPS reali e la fluidità con OBS/YouTube richiedono ancora verifiche su hardware.\",\"Detalle decorativo adaptativo tras fotogramas lentos. 60 FPS reales y OBS/YouTube pendientes de validación.\",\"Détails adaptatifs après les images lentes. Les 60 FPS réels et OBS/YouTube restent à vérifier.\",\"Adaptive Details nach langsamen Bildern. Reale 60 FPS und OBS/YouTube müssen noch auf Hardware geprüft werden.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
