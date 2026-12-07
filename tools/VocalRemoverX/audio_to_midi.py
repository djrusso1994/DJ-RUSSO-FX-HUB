"""Offline monophonic melody/bass transcription beta. No extra model or packages."""
import sys, math, struct, wave
import numpy as np
from pathlib import Path
src,dst=sys.argv[1:3]
with wave.open(src,'rb') as f:
    sr=f.getframerate(); channels=f.getnchannels()
    width=f.getsampwidth()
    if width!=2: raise ValueError('Expected PCM16 stem')
    data=np.frombuffer(f.readframes(f.getnframes()),dtype='<i2').astype(np.float32).reshape(-1,channels).mean(axis=1)/32768
# Use a 22050-ish rate for fast FFT-based autocorrelation, preserving bass range.
dec=max(1,sr//22050)
if dec>1:
    n=len(data)//dec
    data=data[:n*dec].reshape(-1,dec).mean(axis=1)
    sr=sr/dec
frame=2048; hop=512
low=max(2,int(sr/1200)); high=min(frame//2,int(sr/45))
window=np.hanning(frame)
frames=[]; rms=[]
for i in range(0,max(0,len(data)-frame+1),hop):
    s=data[i:i+frame]; r=float(np.sqrt(np.mean(s*s))); rms.append(r)
    if r<0.0007: frames.append(None); continue
    s=(s-np.mean(s))*window
    fft=np.fft.rfft(s,n=frame*2)
    ac=np.fft.irfft(fft*np.conj(fft))[:frame]
    if ac[0]<=1e-10: frames.append(None);continue
    ac=ac/ac[0]
    peaks=np.where((ac[1:-1]>ac[:-2])&(ac[1:-1]>=ac[2:]))[0]+1
    peaks=peaks[(peaks>=low)&(peaks<=high)]
    if not len(peaks): frames.append(None);continue
    best=float(np.max(ac[peaks]))
    valid=peaks[ac[peaks]>=max(.35,best*.86)]
    if not len(valid): frames.append(None);continue
    k=int(valid[0]); a,b,c=ac[k-1:k+2]; denom=a-2*b+c
    lag=k+float(np.clip(.5*(a-c)/denom,-.5,.5)) if abs(denom)>1e-9 else k
    note=int(round(69+12*math.log2(sr/lag/440)))
    frames.append(note if 24<=note<=96 else None)
gate=max(.0007,(float(np.percentile(rms,90)) if rms else 0)*.05)
frames=[n if r>=gate else None for n,r in zip(frames,rms)]
# suppress isolated glitches
for i in range(1,len(frames)-1):
    if frames[i-1]==frames[i+1] and frames[i]!=frames[i-1]: frames[i]=frames[i-1]
notes=[]; start=0; last=None
for i,n in enumerate(frames+[None]):
    if n==last: continue
    if last is not None and i-start>=3:
        velocity=int(np.clip(45+float(np.mean(rms[start:i]))*160,45,115))
        notes.append((start*hop/sr,i*hop/sr,last,velocity))
    start=i;last=n
if not notes: raise ValueError('No confident melodic notes detected')
def vlq(n):
    v=[n&127]; n>>=7
    while n: v.insert(0,(n&127)|128); n>>=7
    return bytes(v)
# fixed 120 BPM for absolute timing; no claim of tempo detection.
events=[]
for a,b,n,v in notes:
    on=round(a*960); off=max(on+1,round(b*960))
    events.extend([(on,1,bytes([0x90,n,v])),(off,0,bytes([0x80,n,0]))])
events.sort()
track=bytearray(b'\x00\xff\x51\x03\x07\xa1\x20')
prev=0
for tick,_,msg in events:
    track.extend(vlq(tick-prev));track.extend(msg);prev=tick
track.extend(b'\x00\xff\x2f\x00')
Path(dst).write_bytes(b'MThd'+struct.pack('>IHHH',6,0,1,480)+b'MTrk'+struct.pack('>I',len(track))+track)
