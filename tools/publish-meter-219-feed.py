import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="2.0.19"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="2.0.14"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-visual-evolution-219" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-visual-evolution-219\",\"productId\":\"meter-x\",\"version\":\"2.0.19\",\"date\":\"2026-12-13\",\"title\":[\"Anti-Lag and Beat Shake\",\"Anti-Lag e Beat Shake\",\"Anti-Lag y Beat Shake\",\"Anti-Lag et Beat Shake\",\"Anti-Lag und Beat Shake\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"improved\",\"lines\":[[\"Six new reactive scenes, sample-clock kick detection, elastic Beat Shake, 100% effect defaults and Anti-Lag enabled by default. Existing preferences retained. OBS and YouTube testing pending.\",\"Sei nuove scene reattive, rilevamento della cassa dai campioni, Beat Shake elastico, effetti al 100% e Anti-Lag attivo di default. Preferenze conservate. Test OBS e YouTube da eseguire.\",\"Seis nuevas escenas reactivas, detección del bombo, Beat Shake, efectos al 100% y Anti-Lag activado. Se conservan las preferencias. Pruebas OBS y YouTube pendientes.\",\"Six nouvelles scènes réactives, détection de grosse caisse, Beat Shake, effets à 100 % et Anti-Lag activé. Préférences conservées. Tests OBS et YouTube à effectuer.\",\"Sechs neue reaktive Szenen, Kick-Erkennung, Beat Shake, Effekte bei 100 % und Anti-Lag aktiviert. Einstellungen bleiben erhalten. OBS- und YouTube-Tests ausstehend.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262194
p.write_text(raw,encoding="utf-8")
