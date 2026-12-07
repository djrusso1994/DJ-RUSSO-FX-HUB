# VOCAL REMOVER X — v0.1.0 TEST 1
Independent Windows WPF prototype; no stable HUB changes or releases.
- Reuses original HUB logo, palette, font and NavNeonButton hover/bounce template. LiquidHover/Particular, full settings, localization, waveform and simultaneous stem mixer are not yet ported.
- Real Demucs 4.0.1 htdemucs CLI; WAV output, 2/4 stems, CPU/CUDA selection, cancellation, individual preview and file drag/drop.
- First setup requires 64-bit Python 3.11 and internet for dependencies/model; MP3/FLAC decoder compatibility and FFmpeg availability require validation. Run Setup-AI.cmd from the artifact. CPU and CUDA variants use separate installation choices in the same local venv. Once dependencies and model are cached, separation runs locally. No upload of audio.
- Windows CI compiles UI only; runtime quality, CPU/GPU, drag/drop, decoder and license/security audit are release gates. No public binary/model redistribution until validated. Demucs upstream: https://github.com/facebookresearch/demucs .
- Local build: Build.cmd (requires .NET 8 SDK, no Visual Studio project creation). CI artifact is self-contained for .NET only.
