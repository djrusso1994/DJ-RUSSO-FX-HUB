import json,os
from pathlib import Path
p=Path("evolution-content.json");f=json.loads(p.read_text(encoding="utf-8"))
assert f["schemaVersion"]==1 and f["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"synth-descriptor.json").read_text())
assert r["productId"]=="synth-x" and r["version"]=="1.0.1" and r["kind"]=="vst3"
all_releases=[x for key in ("releases","productReleases") for x in f.get(key,[]) if x["productId"]=="synth-x"]
assert len(all_releases)<=1
if all_releases and all_releases[0]==r:raise SystemExit(0)
if all_releases:assert tuple(map(int,all_releases[0]["version"].split(".")))<tuple(map(int,r["version"].split(".")))
for key in ("releases","productReleases"):
    if key in f:f[key]=[x for x in f[key] if x["productId"]!="synth-x"]
f.setdefault("productReleases",[]).append(r)
notes=f.setdefault("releaseNotes",[])
assert not any(n["id"]=="synth-x-library-101" for n in notes)
notes.append(json.loads("{\"id\":\"synth-x-library-101\",\"productId\":\"synth-x\",\"version\":\"1.0.1\",\"date\":\"2026-12-14\",\"title\":[\"Library Update\",\"Aggiornamento libreria\",\"Actualización de biblioteca\",\"Mise à jour de la bibliothèque\",\"Bibliotheksupdate\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"new\",\"lines\":[[\"Library-first UI, approved artwork thumbnails, 22 factory patches, search, favorites and note preview.\",\"Libreria come schermata iniziale, miniature approvate, 22 preset, ricerca, preferiti e anteprima nota.\",\"Biblioteca inicial, miniaturas aprobadas, 22 presets, búsqueda, favoritos y preescucha.\",\"Bibliothèque initiale, miniatures approuvées, 22 presets, recherche, favoris et préécoute.\",\"Bibliothek als Startseite, freigegebene Vorschaubilder, 22 Presets, Suche, Favoriten und Vorschau.\"],[\"Six XP artwork cards; only Factory Library contains playable patches.\",\"Sei copertine XP; soltanto la Factory Library contiene preset utilizzabili.\",\"Seis portadas XP; solo Factory Library contiene presets disponibles.\",\"Six pochettes XP ; seule Factory Library contient des presets jouables.\",\"Sechs XP-Cover; nur Factory Library enthält spielbare Presets.\"]]},{\"kind\":\"improved\",\"lines\":[[\"Revised bass voicing and sub, compact preset navigation, dedicated effects and settings pages. Host listening tests pending.\",\"Bassi e sub rivisti, navigazione preset compatta, schede effetti e impostazioni. Test di ascolto nel DAW da eseguire.\",\"Bajos y sub revisados, navegación compacta, efectos y ajustes separados. Escucha en DAW pendiente.\",\"Basses et sub revus, navigation compacte, effets et réglages séparés. Écoute DAW à vérifier.\",\"Bass und Sub überarbeitet, kompakte Navigation, eigene Effekt- und Einstellungsseiten. DAW-Hörtest ausstehend.\"]]}]}"))
assert len(notes)<=150
f["revision"]+=1
raw=json.dumps(f,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
