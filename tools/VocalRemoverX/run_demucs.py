import os, sys
from pathlib import Path
import soundfile as sf
import subprocess, tempfile
import imageio_ffmpeg
from demucs.separate import main
# Decode every input to PCM via bundled FFmpeg; Demucs then uses local WAV.
source=sys.argv[-1]
with tempfile.TemporaryDirectory(prefix="vocalx-") as temp:
    wav=str(Path(temp)/"source.wav")
    subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(),"-nostdin","-v","error","-y","-i",source,"-ac","2","-ar","44100","-c:a","pcm_s16le",wav],check=True)
    main(sys.argv[1:-1]+[wav])
