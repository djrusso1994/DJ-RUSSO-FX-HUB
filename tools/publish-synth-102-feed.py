import json,os
from pathlib import Path
p=Path("evolution-content.json");f=json.loads(p.read_text(encoding="utf-8"))
assert f["schemaVersion"]==1 and f["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"synth-descriptor.json").read_text())
assert r["productId"]=="synth-x" and r["version"]=="1.0.2" and r["kind"]=="vst3"
all_releases=[x for key in ("releases","productReleases") for x in f.get(key,[]) if x["productId"]=="synth-x"]
assert len(all_releases)<=1
if all_releases and all_releases[0]==r:raise SystemExit(0)
if all_releases:assert tuple(map(int,all_releases[0]["version"].split(".")))<tuple(map(int,r["version"].split(".")))
for key in ("releases","productReleases"):
    if key in f:f[key]=[x for x in f[key] if x["productId"]!="synth-x"]
f.setdefault("productReleases",[]).append(r)
notes=f.setdefault("releaseNotes",[])
assert not any(n["id"]=="synth-x-polish-102" for n in notes)
notes.append(json.loads("{\"id\":\"synth-x-polish-102\",\"productId\":\"synth-x\",\"version\":\"1.0.2\",\"date\":\"2026-12-14\",\"title\":[\"Visual Polish\",\"Rifinitura grafica\",\"Mejoras visuales\",\"Finitions visuelles\",\"Grafische Verfeinerung\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"improved\",\"lines\":[[\"Only installed libraries are visible. Compact preset navigation, metallic controls with numeric values and refined graph grids.\",\"Solo le librerie installate sono visibili. Navigazione preset compatta, manopole metalliche con valori numerici e grafici a griglia.\",\"Solo bibliotecas instaladas visibles. Navegación compacta, controles metálicos y gráficas con cuadrícula.\",\"Seules les bibliothèques installées sont visibles. Navigation compacte, boutons métalliques et grilles.\",\"Nur installierte Bibliotheken sichtbar. Kompakte Navigation, Metallregler und Diagrammraster.\"],[\"Refined panels, keyboard frame and separate effect cards. The 22 factory patches and audio engine are unchanged.\",\"Pannelli, cornice tastiera e schede effetti rifiniti. I 22 preset e il motore audio rimangono invariati.\",\"Paneles, teclado y tarjetas de efectos refinados. Los 22 presets y el motor de audio no cambian.\",\"Panneaux, clavier et cartes d’effets affinés. Les 22 presets et le moteur audio sont inchangés.\",\"Verfeinerte Panels, Tastaturrahmen und Effektkarten. Die 22 Presets und Audio-Engine bleiben unverändert.\"]]}]}"))
assert len(notes)<=150
f["revision"]+=1
raw=json.dumps(f,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
