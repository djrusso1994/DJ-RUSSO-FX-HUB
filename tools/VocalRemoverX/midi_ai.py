"""Local transcription: Basic Pitch ONNX (Apache-2.0) + experimental drum onset classifier."""
import os, sys, json, math
from pathlib import Path
os.environ.setdefault("OMP_NUM_THREADS","2")
os.environ.setdefault("OPENBLAS_NUM_THREADS","2")
os.environ.setdefault("NUMBA_NUM_THREADS","2")
import numpy as np
import librosa
import pretty_midi
from basic_pitch import FilenameSuffix, build_icassp_2022_model_path
from basic_pitch import note_creation
import onnxruntime
from basic_pitch.inference import predict

def tempo_key(y,sr):
    bpm=120.0
    try:
        tempo,_=librosa.beat.beat_track(y=y,sr=sr)
        value=float(np.asarray(tempo).reshape(-1)[0])
        if math.isfinite(value) and 40<=value<=240: bpm=value
    except Exception: pass
    return bpm

def key_from_notes(notes):
    hist=np.zeros(12)
    for n in notes: hist[n.pitch%12]+=(n.end-n.start)*n.velocity
    if hist.sum()<=0:return "—"
    major=np.array([6.35,2.23,3.48,2.33,4.38,4.09,2.52,5.19,2.39,3.66,2.29,2.88])
    minor=np.array([6.33,2.68,3.52,5.38,2.60,3.53,2.54,4.75,3.98,2.69,3.34,3.17])
    names="C C# D D# E F F# G G# A A# B".split()
    scores=[(float(np.dot(hist,np.roll(p,i))/np.linalg.norm(p)),names[i]+" "+mode) for mode,p in [("major",major),("minor",minor)] for i in range(12)]
    return max(scores)[1]

def stage(message):
    print("VX:MIDI:"+message,flush=True)

def health():
    model=build_icassp_2022_model_path(FilenameSuffix.onnx)
    if not model.is_file():raise RuntimeError("Bundled ONNX model missing: "+str(model))
    sess=onnxruntime.InferenceSession(model.read_bytes(),providers=["CPUExecutionProvider"])
    if not sess.get_inputs():raise RuntimeError("Invalid ONNX model")
    stage("READY")

def main():
    if len(sys.argv)>1 and sys.argv[1]=="--health":health();return
    if len(sys.argv)>1 and sys.argv[1]=="--quantize":quantize_cached(sys.argv[2],sys.argv[3],int(sys.argv[4]));return
    source,target=sys.argv[1:3]
    quant=int(sys.argv[3]) if len(sys.argv)>3 else 0
    stage("READING")
    y,sr=librosa.load(source,sr=22050,mono=True)
    if not len(y) or float(np.max(np.abs(y)))<1e-5:raise ValueError("VX:NO_NOTES: silent stem")
    stage("TEMPO")
    bpm=tempo_key(y,sr)
    drum=Path(source).stem.lower()=="drums"
    if drum:
        stage("DRUMS")
        midi=pretty_midi.PrettyMIDI(initial_tempo=bpm,resolution=480)
        ins=pretty_midi.Instrument(0,is_drum=True)
        onset=librosa.onset.onset_detect(y=y,sr=sr,units="samples",backtrack=True)
        for pos in onset:
            frame=y[int(pos):int(pos)+2048]
            if len(frame)<256:continue
            spec=np.abs(np.fft.rfft(frame*np.hanning(len(frame))))**2
            hz=np.fft.rfftfreq(len(frame),1/sr)
            bands=[spec[hz<150].sum(),spec[(hz>=150)&(hz<3000)].sum(),spec[hz>=3000].sum()]
            total=sum(bands)+1e-12
            pitch=36 if bands[0]/total>.48 else 42 if bands[2]/total>.40 else 38
            amp=float(np.sqrt(np.mean(frame*frame)))
            start=float(pos)/sr
            ins.notes.append(pretty_midi.Note(velocity=int(np.clip(45+amp*250,35,127)),pitch=pitch,start=start,end=start+.08))
        midi.instruments.append(ins)
        method="drum onset heuristic"
    else:
        model=build_icassp_2022_model_path(FilenameSuffix.onnx)
        if not model.is_file():raise RuntimeError("Bundled ONNX model missing")
        stage("INFERENCE")
        output,midi,_=predict(source,model_or_model_path=model,onset_threshold=.50,frame_threshold=.30,minimum_note_length=80.0,multiple_pitch_bends=True,midi_tempo=bpm)
        method="Basic Pitch ONNX"
        if not any(i.notes for i in midi.instruments):
            stage("RETRY_NOTES")
            midi,_=note_creation.model_output_to_notes(output,onset_thresh=.35,frame_thresh=.22,min_note_len=5,multiple_pitch_bends=True,midi_tempo=bpm)
            method="Basic Pitch ONNX · sensitive detection"
    notes=[n for i in midi.instruments for n in i.notes]
    if not notes: raise ValueError("VX:NO_NOTES: no confident notes")
    key="—" if drum else key_from_notes(notes)
    write_result(midi,target,bpm,key,method,quant)

def write_result(midi,target,bpm,key,method,quant):
    notes=[n for i in midi.instruments for n in i.notes]
    if not notes: raise ValueError("VX:NO_NOTES: no confident notes")
    stage("QUANTIZE")
    if quant>0:
        step=(60.0/bpm)*4/quant
        # Quantize start only; retain note lengths and adjust bends using original time map.
        for instrument in midi.instruments:
            old=[(n.start,n.end,n) for n in instrument.notes]
            for start,end,n in old:
                new=max(0,round(start/step)*step)
                n.start=new;n.end=max(new+.01,new+end-start)
            for bend in instrument.pitch_bends:
                if old:
                    start,end,_=min(old,key=lambda z:0 if z[0]<=bend.time<=z[1] else min(abs(bend.time-z[0]),abs(bend.time-z[1])))
                    bend.time=max(0,bend.time+(max(0,round(start/step)*step)-start))
    stage("WRITING")
    midi.write(target)
    Path(target+".json").write_text(json.dumps({"bpm":bpm,"key":key,"method":method,"notes":[{"start":float(n.start),"end":float(n.end),"pitch":int(n.pitch),"velocity":int(n.velocity)} for n in sorted(notes,key=lambda n:n.start)]},ensure_ascii=False,allow_nan=False),encoding="utf-8")
    stage("DONE")

def quantize_cached(source,target,quant):
    info=json.loads(Path(source+".json").read_text(encoding="utf-8"))
    midi=pretty_midi.PrettyMIDI(source)
    write_result(midi,target,float(info["bpm"]),str(info["key"]),str(info["method"]),quant)

if __name__=="__main__":main()
