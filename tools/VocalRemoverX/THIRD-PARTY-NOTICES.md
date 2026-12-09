# VOCAL REMOVER X — third-party notices and release gate

Status: SCNet migration candidate / TEST 3.1. Not cleared for public binary/model distribution.

## SCNet / SCNet-large

Copyright (c) 2024 starrytong.

Official code: https://github.com/starrytong/SCNet/tree/5d95bf96b19c3eede63248d171efeca8e3abb948
Official license: https://github.com/starrytong/SCNet/blob/5d95bf96b19c3eede63248d171efeca8e3abb948/LICENSE
Author's explicit confirmation for original and converted SCNet/SCNet-large checkpoints (17 July 2026): https://github.com/starrytong/SCNet/issues/35
Original large checkpoint and configuration: links in the pinned official README.
Paper: https://arxiv.org/abs/2401.13276

MIT License

Copyright (c) 2024 starrytong

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

The author confirms MIT for weights, but the upstream discussion also raises
unanswered MUSDB training-data downstream-rights questions. Do not equate the
model author's license grant with a blanket clearance of all dataset rights.

## Dependencies requiring separate review

- CPython: PSF license and bundled notices.
- PyTorch and any CUDA libraries: each actual wheel and redistributable runtime
  must be inventoried; retain its applicable license/notices and check NVIDIA terms.
- NumPy, SoundFile, PyYAML, einops: verify exact versions, transitive packages,
  native libraries and notices.
- FFmpeg: verify actual executable build configuration, LGPL/GPL obligations,
  applicable source availability and redistribution terms.
- MIDI module: separately review Basic Pitch model, ONNX Runtime, NumPy,
  librosa, Numba, codecs and transitive dependencies.
- .NET and NAudio: retain applicable exact version license notices.
- Other DJ RUSSO FX products: JUCE licensing and all bundled assets/dependencies
  require separate review. Do not label every dependency MIT.

## Release gate

No HTDemucs checkpoints, legacy engine/model ZIPs, or new model binaries may be
published from this branch pending approval of a documented exact-artifact
inventory, license evidence, hashes, notices and dependency review.
Validation downloads upstream inputs into the temporary runner, not a public
release or Actions artifact. An app-only preview is not a complete engine.
Do not enable a legacy fallback or silently download unapproved weights.
