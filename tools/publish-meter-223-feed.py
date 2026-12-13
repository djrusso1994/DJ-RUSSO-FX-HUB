import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="2.0.23"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="2.0.22"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-visual-evolution-223" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-visual-evolution-223\",\"productId\":\"meter-x\",\"version\":\"2.0.23\",\"date\":\"2026-12-13\",\"title\":[\"Analyzer & visual expansion\",\"Espansione analizzatori e grafica\",\"Expansión visual y analizadores\",\"Extension visuelle et analyseurs\",\"Analyzer- und Grafikerweiterung\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"new\",\"lines\":[[\"28 analyzers, 12 themes, 180 Particular presets, 100 scenes and 12 Motion modes. Optional random theme.\",\"28 analizzatori, 12 temi, 180 preset Particular, 100 scene e 12 Motion. Tema casuale facoltativo.\",\"28 analizadores, 12 temas, 180 presets Particular, 100 escenas y 12 modos Motion. Tema aleatorio opcional.\",\"28 analyseurs, 12 thèmes, 180 presets Particular, 100 scènes et 12 modes Motion. Thème aléatoire facultatif.\",\"28 Analyzer, 12 Themes, 180 Particular-Presets, 100 Szenen und 12 Motion-Modi. Zufallsthema optional.\"]]},{\"kind\":\"improved\",\"lines\":[[\"Four analyzer pages with vector icons, fixed header typography, preview padding and centered footer effects in free space.\",\"Quattro pagine con icone vettoriali, titolo allineato, margini anteprima ed effetti centrali nello spazio libero della barra inferiore.\",\"Cuatro páginas con iconos vectoriales, título alineado, márgenes de vista previa y efectos centrados en el espacio libre inferior.\",\"Quatre pages avec icônes vectorielles, titre aligné, marges de prévisualisation et effets centrés dans l’espace libre inférieur.\",\"Vier Seiten mit Vektorsymbolen, fester Titelausrichtung, Vorschauabständen und Effekten im freien Bereich der Fußleiste.\"]]},{\"kind\":\"performance\",\"lines\":[[\"OBS-aware Anti-Lag, cached FFT roots and reduced decorative detail under rendering pressure. Actual 60 FPS and OBS recording remain to be tested on hardware.\",\"Anti-Lag con rilevamento OBS, FFT ottimizzata e dettaglio decorativo adattivo. I 60 FPS reali e la registrazione OBS restano da verificare su hardware.\",\"Anti-Lag con detección OBS, FFT optimizada y detalle decorativo adaptativo. 60 FPS reales y grabación OBS pendientes de prueba.\",\"Anti-Lag détecte OBS, FFT optimisée et détail décoratif adaptatif. Les 60 FPS réels et l’enregistrement OBS restent à vérifier.\",\"Anti-Lag mit OBS-Erkennung, optimierte FFT und adaptive Dekoration. Reale 60 FPS und OBS-Aufnahme müssen auf Hardware geprüft werden.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
