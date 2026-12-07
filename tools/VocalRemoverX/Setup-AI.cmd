@echo off
setlocal
set "ENGINE=%LOCALAPPDATA%\DJ Russo\Vocal Remover X\engine"
echo VOCAL REMOVER X - AI engine setup
echo Requires 64-bit Python 3.11. Install from python.org if missing.
py -3.11 -c "import struct; assert struct.calcsize('P')==8" || goto fail
choice /C CN /M "Choose C for CPU or N for NVIDIA CUDA 12.8"
if errorlevel 2 (set "INDEX=https://download.pytorch.org/whl/cu128") else (set "INDEX=https://download.pytorch.org/whl/cpu")
py -3.11 -m venv "%ENGINE%" || goto fail
"%ENGINE%\Scripts\python.exe" -m pip install --upgrade pip || goto fail
"%ENGINE%\Scripts\python.exe" -m pip install --force-reinstall torch==2.8.0 torchaudio==2.8.0 --index-url "%INDEX%" || goto fail
"%ENGINE%\Scripts\python.exe" -m pip install demucs==4.0.1 "numpy<2" soundfile || goto fail
"%ENGINE%\Scripts\python.exe" -c "import torch,demucs; print('CUDA available:',torch.cuda.is_available())" || goto fail
echo Setup complete. Model is downloaded on first separation.
pause
exit /b 0
:fail
echo Setup failed. See messages above.
pause
exit /b 1
