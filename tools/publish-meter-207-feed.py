import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="2.0.7"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="2.0.6"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-reactive-207" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-reactive-207\",\"productId\":\"meter-x\",\"version\":\"2.0.7\",\"date\":\"2026-12-12\",\"title\":[\"Audio Reactive & UI Polish\",\"Audio Reactive e grafica\",\"Audio reactivo y gráficos\",\"Réactivité audio et graphismes\",\"Audioreaktivität und Grafik\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"new\",\"lines\":[[\"Independent bass, mids and highs controls from 0 to 100%; adaptive peak response and Drop Boost affect visuals only.\",\"Controlli indipendenti bassi, medi e alti da 0 a 100%; risposta adattiva ai picchi e Drop Boost solo grafici.\",\"Controles independientes de graves, medios y agudos de 0 a 100%; respuesta adaptativa y Drop Boost solo visuales.\",\"Réglages indépendants des basses, médiums et aigus de 0 à 100 % ; réponse adaptative et Drop Boost uniquement visuels.\",\"Separate Bass-, Mitten- und Höhenregler von 0 bis 100 %; adaptive Spitzenreaktion und Drop Boost nur visuell.\"]]},{\"kind\":\"improved\",\"lines\":[[\"Clearer tab icons, stronger settings contrast and DPI-based font sizing; 60 FPS target and existing audio engine retained.\",\"Icone delle schede più leggibili, maggiore contrasto e font basati sui DPI; motore audio esistente e obiettivo 60 FPS mantenuti.\",\"Iconos de pestañas más claros, mayor contraste y fuentes según DPI; motor de audio y objetivo de 60 FPS conservados.\",\"Icônes plus lisibles, contraste accru et polices selon DPI ; moteur audio et objectif 60 FPS conservés.\",\"Besser lesbare Registerkartensymbole, stärkerer Kontrast und DPI-basierte Schriftgröße; Audiomotor und 60-FPS-Ziel bleiben erhalten.\"]]}]}"))
for i,lang in enumerate(("en","it","es","fr","de")):
    feed["manuals"]["meter-x"][lang]["body"][2] += " " + (["Independent bass, mids and highs controls from 0 to 100%; adaptive peak response and Drop Boost affect visuals only.","Controlli indipendenti bassi, medi e alti da 0 a 100%; risposta adattiva ai picchi e Drop Boost solo grafici.","Controles independientes de graves, medios y agudos de 0 a 100%; respuesta adaptativa y Drop Boost solo visuales.","Réglages indépendants des basses, médiums et aigus de 0 à 100 % ; réponse adaptative et Drop Boost uniquement visuels.","Separate Bass-, Mitten- und Höhenregler von 0 bis 100 %; adaptive Spitzenreaktion und Drop Boost nur visuell."][i])
feed["revision"]+=1
p.write_text(json.dumps(feed,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
