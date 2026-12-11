import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="1.2.7"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
old=existing[0]
if tuple(map(int,old["version"].split(".")))>tuple(map(int,r["version"].split("."))):raise SystemExit("Cannot downgrade")
if old==r:raise SystemExit(0)
assert old["version"]=="1.2.6"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-liquid-glass-127" for n in notes)
notes.append({"id":"meter-x-liquid-glass-127","productId":"meter-x","version":"1.2.7","date":"2026-12-11","title":["Liquid Glass visual update","Aggiornamento grafico Liquid Glass","Actualización visual Liquid Glass","Mise à jour visuelle Liquid Glass","Liquid-Glass-Designupdate"],"status":"preview","sections":[{"kind":"improved","lines":[["Rounded satin-glass panels, subtle highlights and vector controls.","Pannelli in vetro satinato arrotondati, riflessi delicati e controlli vettoriali.","Paneles de vidrio satinado redondeados, reflejos suaves y controles vectoriales.","Panneaux en verre satiné arrondis, reflets subtils et commandes vectorielles.","Abgerundete Satin-Glass-Panels, dezente Glanzlichter und Vektorsteuerungen."]]},{"kind":"new","lines":[["Eco, Balanced and Ultra graphics profiles saved with existing preferences.","Profili grafici Eco, Bilanciato e Ultra salvati con le impostazioni esistenti.","Perfiles gráficos Eco, Equilibrado y Ultra guardados con los ajustes existentes.","Profils graphiques Eco, Équilibré et Ultra enregistrés avec les préférences existantes.","Grafikprofile Eco, Ausgewogen und Ultra werden mit den Einstellungen gespeichert."]]},{"kind":"fixed","lines":[["Executable version metadata now matches the application version.","I metadati dell'eseguibile corrispondono alla versione dell'applicazione.","Los metadatos del ejecutable coinciden con la versión de la aplicación.","Les métadonnées de l'exécutable correspondent à la version de l'application.","Die EXE-Versionsmetadaten stimmen jetzt mit der Anwendungsversion überein."]]}]})
feed["revision"]+=1;p.write_text(json.dumps(feed,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
