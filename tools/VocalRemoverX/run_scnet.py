"""Vocal Remover X separation adapter for the official SCNet-large model.

No automatic model download and no legacy HTDemucs fallback. The selected
SCNet checkpoint and configuration must already exist in the local model cache.
Upstream: https://github.com/starrytong/SCNet (MIT), pinned by the test workflow.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile

RATE = 44100
SOURCES = ("drums", "bass", "other", "vocals")
SOURCE_COMMIT = "5d95bf96b19c3eede63248d171efeca8e3abb948"


def sha256(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def stage(name):
    print("VX:STAGE:" + name, flush=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("-d", "--device", choices=("cpu", "cuda", "auto"), default="auto")
    parser.add_argument("-o", "--output", required=True, type=Path)
    parser.add_argument("--two-stems", choices=("vocals",))
    parser.add_argument("--model-dir", type=Path, default=Path(__file__).resolve().parent / "model-cache" / "scnet-large")
    parser.add_argument("--source-dir", type=Path, default=Path(__file__).resolve().parent / "engine" / "scnet-source")
    parser.add_argument("input", type=Path)
    args = parser.parse_args()
    stage("loading")
    model_dir = args.model_dir.resolve()
    checkpoint, config = model_dir / "scnet-large.th", model_dir / "config.yaml"
    manifest = json.loads((model_dir / "identity.json").read_text(encoding="utf-8-sig"))
    if manifest.get("sourceCommit") != SOURCE_COMMIT:
        raise ValueError("Unexpected SCNet source version.")
    for path in (checkpoint, config):
        if sha256(path) != manifest["sha256"][path.name]:
            raise ValueError("SCNet file integrity failed: " + path.name)
    source_dir = args.source_dir.resolve()
    if not (source_dir / "scnet" / "SCNet.py").is_file():
        raise FileNotFoundError("Official SCNet source is missing.")
    sys.path.insert(0, str(source_dir))
    import numpy as np
    import torch
    import soundfile as sf
    import yaml
    import imageio_ffmpeg
    from scnet.SCNet import SCNet

    if args.device == "cuda" and not torch.cuda.is_available():
        raise RuntimeError("NVIDIA CUDA was selected but is not available.")
    device = torch.device("cuda" if args.device != "cpu" and torch.cuda.is_available() else "cpu")
    print("VX:DEVICE:" + ("NVIDIA CUDA" if device.type == "cuda" else "CPU"), flush=True)
    stage("decode")
    with tempfile.TemporaryDirectory(prefix="vocalx-scnet-") as temp:
        decoded = Path(temp) / "source.wav"
        subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(), "-nostdin", "-v", "error", "-y",
                        "-i", str(args.input.resolve()), "-ac", "2", "-ar", str(RATE),
                        "-c:a", "pcm_f32le", str(decoded)], check=True)
        audio, rate = sf.read(decoded, dtype="float32", always_2d=True)
    if rate != RATE or audio.shape[1] != 2 or not len(audio) or not np.isfinite(audio).all():
        raise ValueError("Invalid decoded audio.")
    stage("model")
    settings = yaml.safe_load(config.read_text(encoding="utf-8-sig"))["model"]
    if tuple(settings["dims"]) != (4, 64, 128, 256) or set(settings["sources"]) != set(SOURCES):
        raise ValueError("Configuration is not the expected SCNet-large 4-stem model.")
    model = SCNet(**settings)
    # Reject arbitrary pickle execution. If upstream cannot be loaded safely,
    # this test must fail rather than enable unsafe unpickling.
    saved = torch.load(checkpoint, map_location="cpu", weights_only=True)
    state = saved["best_state"] if "best_state" in saved else saved
    model.load_state_dict({k.removeprefix("module."): v for k, v in state.items()}, strict=True)
    del saved, state
    model.eval().to(device)

    stage("separating")
    # Bounded overlap-add; store long-track results on CPU, not VRAM.
    # This preserves stereo channels, original decoded length, and four-source order.
    mixture = torch.from_numpy(audio.T.copy())
    mono = mixture.mean(0)
    mean, std = float(mono.mean()), max(1e-5, float(mono.std(unbiased=False)))
    n = mixture.shape[-1]
    # The upstream inference uses 20s segments; shorter CPU chunks cap memory.
    segment = RATE * (10 if device.type == "cuda" else 6)
    hop = segment // 2
    offsets = list(range(0, n, hop))
    weights = torch.hann_window(segment, periodic=False).clamp_min(1e-3)
    result = torch.zeros((4, 2, n), dtype=torch.float32)
    norm = torch.zeros(n, dtype=torch.float32)
    with torch.inference_mode():
        for idx, start in enumerate(offsets):
            actual = min(segment, n-start)
            chunk = (mixture[:, start:start+actual] - mean) / std
            # Minimum size for STFT reflection padding; fixed windows for consistent overlap.
            chunk = torch.nn.functional.pad(chunk, (0, segment-actual))
            pred = model(chunk.unsqueeze(0).to(device))[0].cpu()
            if pred.shape != (4, 2, segment) or not torch.isfinite(pred).all():
                raise RuntimeError("Unexpected SCNet output.")
            result[..., start:start+actual] += pred[..., :actual] * weights[:actual]
            norm[start:start+actual] += weights[:actual]
            print(f"{min(99, int(99*(idx+1)/len(offsets)))}%|SCNet", flush=True)
    result = result / norm.clamp_min(1e-8) * std
    result += mean / len(SOURCES)
    estimates = {name: result[i].numpy().T for i, name in enumerate(model.sources)}
    if args.two_stems:
        estimates = {"vocals": estimates["vocals"], "no_vocals": audio - estimates["vocals"]}
    stage("saving")
    args.output.mkdir(parents=True, exist_ok=True)
    for name, samples in estimates.items():
        # Float WAV avoids clipping and preserves mix level for downstream export.
        destination = args.output / (name + ".wav")
        temporary = args.output / (name + ".tmp.wav")
        sf.write(temporary, samples, RATE, subtype="FLOAT")
        temporary.replace(destination)
    print("99%|SCNet", flush=True)


if __name__ == "__main__":
    main()
