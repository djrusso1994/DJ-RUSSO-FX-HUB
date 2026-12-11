import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="1.2.8"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
old=existing[0]
if tuple(map(int,old["version"].split(".")))>tuple(map(int,r["version"].split("."))):raise SystemExit("Cannot downgrade")
if old==r:raise SystemExit(0)
assert old["version"]=="1.2.7"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-neon-ghost-128" for n in notes)
notes.append({"id":"meter-x-neon-ghost-128","productId":"meter-x","version":"1.2.8","date":"2026-12-11","title":["Neon Ghost redesign","Restyling Neon Ghost","Rediseño Neon Ghost","Refonte Neon Ghost","Neon Ghost Neugestaltung"],"status":"preview","sections":[{"kind":"improved","lines":[["Rounded glass window and panels, scalable brand typography and dark custom settings.","Finestra e pannelli in vetro arrotondati, scritte scalabili e impostazioni scure personalizzate.","Ventana y paneles de vidrio redondeados, tipografía escalable y ajustes oscuros personalizados.","Fenêtre et panneaux arrondis, typographie vectorielle et paramètres sombres personnalisés.","Abgerundetes Glasfenster, skalierbare Schrift und dunkle Einstellungen."],["Subtle animated particles in Balanced and Ultra; Eco stays lightweight.","Particelle animate discrete in Bilanciato e Ultra; Eco resta leggero.","Partículas animadas discretas en Equilibrado y Ultra; Eco sigue ligero.","Particules discrètes en Équilibré et Ultra ; Eco reste léger.","Dezente animierte Partikel in Ausgewogen und Ultra; Eco bleibt schlank."]]},{"kind":"fixed","lines":[["Adaptive spectrum and correlation scales; improved peak/RMS layout.","Scale adattive di spettro e correlazione; disposizione Peak/RMS migliorata.","Escalas adaptables de espectro y correlación; diseño Peak/RMS mejorado.","Échelles adaptatives du spectre et de la corrélation ; disposition Peak/RMS améliorée.","Adaptive Spektrum- und Korrelationsskalen; verbessertes Peak/RMS-Layout."]]},{"kind":"performance","lines":[["Batched waveform and spectrogram drawing; audio capture and FFT unchanged.","Disegno ottimizzato di waveform e spettrogramma; acquisizione audio e FFT invariate.","Dibujo optimizado de forma de onda y espectrograma; captura de audio y FFT sin cambios.","Rendu optimisé de la forme d’onde et du spectrogramme ; capture audio et FFT inchangées.","Optimierte Wellenform- und Spektrogrammdarstellung; Audioaufnahme und FFT unverändert."]]}]})
feed["revision"]+=1;p.write_text(json.dumps(feed,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
