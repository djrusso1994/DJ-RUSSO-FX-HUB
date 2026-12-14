import json,os
from pathlib import Path
p=Path("evolution-content.json");f=json.loads(p.read_text(encoding="utf-8"))
assert f["schemaVersion"]==1 and f["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"synth-descriptor.json").read_text())
assert r["productId"]=="synth-x" and r["version"]=="1.0.3" and r["kind"]=="vst3"
all_releases=[x for key in ("releases","productReleases") for x in f.get(key,[]) if x["productId"]=="synth-x"]
assert len(all_releases)<=1
if all_releases and all_releases[0]==r:raise SystemExit(0)
if all_releases:assert tuple(map(int,all_releases[0]["version"].split(".")))<tuple(map(int,r["version"].split(".")))
for key in ("releases","productReleases"):
    if key in f:f[key]=[x for x in f[key] if x["productId"]!="synth-x"]
f.setdefault("productReleases",[]).append(r)
notes=f.setdefault("releaseNotes",[])
assert not any(n["id"]=="synth-x-studio-103" for n in notes)
notes.append(json.loads("{\"id\":\"synth-x-studio-103\",\"productId\":\"synth-x\",\"version\":\"1.0.3\",\"date\":\"2026-12-14\",\"title\":[\"Layer Studio\",\"Studio Layer\",\"Estudio de capas\",\"Studio de couches\",\"Layer Studio\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"new\",\"lines\":[[\"Selectable layer inspector with enable, solo, up to three unison voices, detune, stereo spread and start phase.\",\"Layer selezionabili con attivazione, solo, fino a tre voci unison, detune, stereo e fase iniziale.\",\"Capas seleccionables con activación, solo, hasta tres voces unison, detune, estéreo y fase.\",\"Couches sélectionnables avec activation, solo, trois voix unisson, detune, stéréo et phase.\",\"Wählbare Layer mit Aktivierung, Solo, bis zu drei Unison-Stimmen, Detune, Stereo und Startphase.\"],[\"Individual chorus and reverb switches with rate, depth, size and damping.\",\"Chorus e riverbero con attivazione individuale, velocità, profondità, dimensione e smorzamento.\",\"Chorus y reverb con activación individual, velocidad, profundidad, tamaño y amortiguación.\",\"Chorus et réverbération avec activation individuelle, vitesse, profondeur, taille et amortissement.\",\"Chorus und Hall mit Aktivierung, Rate, Tiefe, Größe und Dämpfung.\"]]},{\"kind\":\"improved\",\"lines\":[[\"Crisp transparent native wordmark and temporary sharp Factory tile; original high-resolution covers pending. Existing presets retained; host tests pending.\",\"Logo nativo nitido e trasparente, tessera Factory temporanea; copertine originali ad alta risoluzione da integrare. Preset conservati; test DAW da eseguire.\",\"Logo nativo transparente y tarjeta Factory temporal; portadas originales pendientes. Presets conservados; pruebas DAW pendientes.\",\"Logo natif transparent et vignette Factory temporaire ; pochettes originales à intégrer. Presets conservés ; tests DAW à effectuer.\",\"Scharfer transparenter Schriftzug und temporäre Factory-Kachel; Originalcover ausstehend. Presets erhalten; DAW-Tests ausstehend.\"]]}]}"))
assert len(notes)<=150
f["revision"]+=1
raw=json.dumps(f,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
