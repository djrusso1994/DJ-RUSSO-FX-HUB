import sys
from pathlib import Path
import subprocess, tempfile
print("VX:STAGE:loading",flush=True)
import torch
import imageio_ffmpeg
import demucs.separate as sep
args=sys.argv[1:-1]
source=sys.argv[-1]
if "-d" in args:
    device=args[args.index("-d")+1]
else:
    device="cuda" if torch.cuda.is_available() else "cpu"
    args=["-d",device]+args
print("VX:DEVICE:"+("NVIDIA CUDA" if device=="cuda" else "CPU"),flush=True)
old_model=sep.get_model_from_args
def model(*a,**kw):
    print("VX:STAGE:model",flush=True)
    return old_model(*a,**kw)
sep.get_model_from_args=model
old_apply=sep.apply_model
def apply(*a,**kw):
    print("VX:STAGE:separating",flush=True)
    result=old_apply(*a,**kw)
    print("VX:STAGE:saving",flush=True)
    return result
sep.apply_model=apply
with tempfile.TemporaryDirectory(prefix="vocalx-") as temp:
    wav=str(Path(temp)/"source.wav")
    print("VX:STAGE:decode",flush=True)
    subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(),"-nostdin","-v","error","-y","-i",source,"-ac","2","-ar","44100","-c:a","pcm_s16le",wav],check=True)
    sep.main(args+[wav])
