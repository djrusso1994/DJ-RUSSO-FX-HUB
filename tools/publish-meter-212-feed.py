import json, os
from pathlib import Path
p=Path("evolution-content.json");feed=json.loads(p.read_text(encoding="utf-8"))
assert feed["schemaVersion"]==1 and feed["channel"]=="test"
r=json.loads(Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").read_text())
assert r["productId"]=="meter-x" and r["version"]=="2.0.12"
existing=[x for key in ("releases","productReleases") for x in feed.get(key,[]) if x["productId"]=="meter-x"]
assert len(existing)==1
if existing[0]==r:raise SystemExit(0)
assert existing[0]["version"]=="2.0.11"
for key in ("releases","productReleases"):
    if key in feed:feed[key]=[r if x["productId"]=="meter-x" else x for x in feed[key]]
notes=feed.setdefault("releaseNotes",[])
assert not any(n["id"]=="meter-x-visual-evolution-212" for n in notes)
notes.append(json.loads("{\"id\":\"meter-x-visual-evolution-212\",\"productId\":\"meter-x\",\"version\":\"2.0.12\",\"date\":\"2026-12-12\",\"title\":[\"Action feedback\",\"Feedback comandi\",\"Respuesta de acciones\",\"Retour des actions\",\"Aktionsfeedback\"],\"status\":\"preview\",\"sections\":[{\"kind\":\"improved\",\"lines\":[[\"Neon click feedback and temporary confirmation labels for Shuffle FX and confirmed reset.\",\"Feedback neon al click e conferme temporanee per FX casuale e ripristino confermato.\",\"Respuesta neón al pulsar y confirmaciones temporales de FX y restauración.\",\"Retour néon au clic et confirmations temporaires pour les FX et la réinitialisation.\",\"Neon-Klickfeedback und vorübergehende Bestätigung für FX und Zurücksetzen.\"]]}]}"))
assert len(notes)<=150
feed["revision"]+=1
raw=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
assert len(raw.encode("utf-8"))<=262144
p.write_text(raw,encoding="utf-8")
