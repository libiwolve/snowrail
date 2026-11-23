"""Deterministic, seamless low ambience candidate. Writes only the new undertone.
No external recordings, music copies, runtime synthesis or gameplay RNG.
Run from any directory with Python/numpy. Values below are the saved source recipe.
"""
from pathlib import Path
import json, wave
import numpy as np

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Project/snowrail/Assets/Audio/SandboxDemo'
SR=48000; SECONDS=32; SEED=20261120
n=SR*SECONDS;t=np.arange(n)/SR;rng=np.random.default_rng(SEED)
freq=np.fft.rfftfreq(n,1/SR)
envelope=(1-np.exp(-(freq/48)**6))*np.exp(-(freq/220)**4)
spectrum=(rng.normal(size=len(freq))+1j*rng.normal(size=len(freq)))*envelope
noise=np.fft.irfft(spectrum,n);noise/=np.sqrt(np.mean(noise*noise))
# A slow eight-second swell, without a beat or a tonal progression. All frequencies
# and envelope cycles fit the 32-second period so the boundary is continuous.
swell=.38+.30*(.5-.5*np.cos(2*np.pi*t/8))+.18*np.sin(2*np.pi*t/32+.4)
body=.10*np.sin(2*np.pi*55*t)+.055*np.sin(2*np.pi*55.125*t+.8)
x=(noise*.27+body)*swell
x-=x.mean();x*=.5/np.max(np.abs(x));pcm=np.round(x*32767).astype('<i2')
OUT.mkdir(parents=True,exist_ok=True)
with wave.open(str(OUT/'JourneyUndertone.wav'),'wb') as w:
 w.setnchannels(1);w.setsampwidth(2);w.setframerate(SR);w.writeframes(pcm.tobytes())
report={'seed':SEED,'seconds':SECONDS,'sampleRate':SR,'peak':float(abs(x).max()),'rms':float(np.sqrt(np.mean(x*x))),
 'loopStep':float(abs(x[-1]-x[0])),'maxAdjacentStep':float(abs(np.diff(x)).max()),
 'purpose':'Original synthetic audition candidate; soft low noise with faint 55Hz body. Not a recording or finished music. Runtime gain/location fade in JourneyAudio.asset.'}
(OUT/'JourneyUndertone.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report))
