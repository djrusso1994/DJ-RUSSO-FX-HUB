import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="2.0.8"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="2.0.7"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-particular-208" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-particular-208\",\"productId\":\"meter-x\",\"version\":\"2.0.8\",\"date\":\"2026-12-12\",\"title\":[\"Particular FX\",\"Particular FX\",\"Particular FX\",\"Particular FX\",\"Particular FX\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"new\",\"lines\":[[\"100 Particular presets in 10 families; random startup without immediate repeats, manual selection saved. Kick transient pulses and adjustable visual stop collapse.\",\"100 preset Particular in 10 famiglie; avvio casuale senza ripetizioni immediate, scelta manuale salvata. Impulsi di cassa e collasso visivo allo stop regolabile.\",\"100 presets Particular en 10 familias; inicio aleatorio sin repetición inmediata y selección manual guardada. Pulsos de bombo y colapso visual ajustable.\",\"100 préréglages Particular en 10 familles ; démarrage aléatoire sans répétition immédiate et choix manuel mémorisé. Impulsions de grosse caisse et repli visuel réglable.\",\"100 Particular-Presets in 10 Familien; Zufallsstart ohne direkte Wiederholung und gespeicherte manuelle Wahl. Kickimpulse und einstellbarer visueller Rückzug.\"]]},{\"kind\":\"improved\",\"lines\":[[\"Live rendering during window move and resize; larger vector controls and clipped theme previews. Fresh preferences default to Ultra and full intensity; existing settings retained.\",\"Rendering attivo durante spostamento e resize; controlli vettoriali ingranditi e anteprime dei temi contenute. Nuove preferenze: Ultra e intensità al 100%; quelle esistenti sono mantenute.\",\"Renderizado activo al mover y redimensionar; controles vectoriales mayores y vistas previas contenidas. Ajustes nuevos Ultra e intensidad completa; se conservan los anteriores.\",\"Rendu actif pendant déplacement et redimensionnement ; contrôles vectoriels agrandis et aperçus contenus. Nouveaux réglages Ultra et intensité maximale ; anciens réglages conservés.\",\"Aktives Rendering beim Verschieben und Skalieren; größere Vektorsteuerungen und begrenzte Themenvorschauen. Neue Einstellungen Ultra und volle Intensität; bestehende bleiben erhalten.\"]]}]}"))
for i,lang in enumerate(("en","it","es","fr","de")):
    manual=feed["manuals"]["meter-x"][lang]
    assert len(manual["body"])==4
    manual["body"][2]+=" "+["100 Particular presets in 10 families; random startup without immediate repeats, manual selection saved. Kick transient pulses and adjustable visual stop collapse.","100 preset Particular in 10 famiglie; avvio casuale senza ripetizioni immediate, scelta manuale salvata. Impulsi di cassa e collasso visivo allo stop regolabile.","100 presets Particular en 10 familias; inicio aleatorio sin repetición inmediata y selección manual guardada. Pulsos de bombo y colapso visual ajustable.","100 préréglages Particular en 10 familles ; démarrage aléatoire sans répétition immédiate et choix manuel mémorisé. Impulsions de grosse caisse et repli visuel réglable.","100 Particular-Presets in 10 Familien; Zufallsstart ohne direkte Wiederholung und gespeicherte manuelle Wahl. Kickimpulse und einstellbarer visueller Rückzug."][i]+" "+["Live rendering during window move and resize; larger vector controls and clipped theme previews. Fresh preferences default to Ultra and full intensity; existing settings retained.","Rendering attivo durante spostamento e resize; controlli vettoriali ingranditi e anteprime dei temi contenute. Nuove preferenze: Ultra e intensità al 100%; quelle esistenti sono mantenute.","Renderizado activo al mover y redimensionar; controles vectoriales mayores y vistas previas contenidas. Ajustes nuevos Ultra e intensidad completa; se conservan los anteriores.","Rendu actif pendant déplacement et redimensionnement ; contrôles vectoriels agrandis et aperçus contenus. Nouveaux réglages Ultra et intensité maximale ; anciens réglages conservés.","Aktives Rendering beim Verschieben und Skalieren; größere Vektorsteuerungen und begrenzte Themenvorschauen. Neue Einstellungen Ultra und volle Intensität; bestehende bleiben erhalten."][i]
for languages in feed["manuals"].values():
    for m in languages.values():
        assert len(m["body"])==4 and all(0<len(s.strip())<=6000 for s in m["body"])
assert len(notes)<=150 and len({n["id"].lower() for n in notes})==len(notes)
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
