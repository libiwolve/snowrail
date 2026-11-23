"""Deterministic first-pass Foley, seamless ambience and an offline audition.
No runtime synthesis, PCG seed usage or third-party download. Requires numpy/ffmpeg.
Run from repository root. Existing Intro recordings are only read.
"""
from pathlib import Path
import json, subprocess, wave
import numpy as np

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Project/snowrail/Assets/Audio/SandboxDemo'
OUT.mkdir(parents=True,exist_ok=True)
SR=48000
rng=np.random.default_rng(112026)
stats={}

def band(x,lo,hi):
    f=np.fft.rfftfreq(len(x),1/SR)
    gain=(1-np.exp(-(f/lo)**4))*np.exp(-(f/hi)**4)
    return np.fft.irfft(np.fft.rfft(x)*gain,len(x))

def write(name,x,peak=.6):
    x=np.asarray(x,dtype=float); x-=x.mean()
    if peak is not None:x*=peak/max(1e-8,np.max(np.abs(x)))
    stats[name]={'seconds':round(len(x)/SR,3),'peak':round(float(np.max(np.abs(x))),4),'rms':round(float(np.sqrt(np.mean(x*x))),4)}
    with wave.open(str(OUT/(name+'.wav')),'wb') as f:
        f.setnchannels(1 if x.ndim==1 else x.shape[1]);f.setsampwidth(2);f.setframerate(SR);f.writeframes((np.clip(x,-1,1)*32767).astype('<i2').tobytes())
    return x

def paper(seconds,variant,weight):
    t=np.arange(int(SR*seconds))/SR
    env=np.sin(np.pi*t/seconds)**1.6
    grit=band(rng.normal(size=len(t)),800+variant*130,7200)
    flutter=.5+.5*np.sin(t*(130+variant*31)+np.sin(t*73))**2
    snap=band(rng.normal(size=len(t)),120,2000)*np.exp(-t*55)
    tap=np.sin(2*np.pi*165*t)*np.exp(-t*52)
    return (grit*env*flutter*.5+weight*(snap*.6+tap))*np.minimum(1,t/.002)

for i in range(3):
    write('CardPick'+str(i+1),paper(.18+i*.017,i,.13),.32)
    write('CardPlace'+str(i+1),paper(.13+i*.012,i,.8),.42)
for i in range(2):write('CardTurn'+str(i+1),paper(.30+i*.02,i,.30),.36)
write('CardReject',paper(.18,1,.32),.25)
t=np.arange(int(SR*.25))/SR
write('CardAccept',paper(.25,0,.7)+.15*np.sin(2*np.pi*260*t)*np.exp(-t*26),.42)
write('SupplyCloth',paper(.42,0,.55),.40)
t=np.arange(int(SR*.42))/SR
write('SupplyMetal',paper(.42,1,.28)+sum(.15*np.sin(2*np.pi*f*t)*np.exp(-t*d) for f,d in [(732,28),(1197,22),(1883,35)]),.38)
for i in range(3):
    t=np.arange(int(SR*.035))/SR
    # A dry crack with a short lower body survives the music/wind better than a tiny high tick.
    crack=band(rng.normal(size=len(t)),450,6200)*np.exp(-t*(190+i*25))
    body=.18*np.sin(2*np.pi*(1450+i*180)*t)*np.exp(-t*210)
    write('GeigerClick'+str(i+1),(crack+body)*np.minimum(1,t/.00035),.60)

def wind(seconds):
    n=int(seconds*SR); f=np.fft.rfftfreq(n,1/SR)
    # Integer-bin periodic spectrum and periodic envelope: loop boundary remains continuous.
    spectrum=(rng.normal(size=len(f))+1j*rng.normal(size=len(f)))/np.maximum(f,25)**.72
    spectrum[(f<35)|(f>4800)]=0
    x=np.fft.irfft(spectrum,n)
    t=np.arange(n)/n
    return x*(.72+.12*np.sin(2*np.pi*t)+.10*np.sin(6*np.pi*t+.6))
write('SnowWindLoop',wind(24),.50)
write('LakeAirLoop',wind(24),.30)

source=next((ROOT/'Project/snowrail/Assets/Audio').glob('54分钟*.mp3'))
data=subprocess.check_output(['ffmpeg','-v','error','-ss','120','-i',str(source),'-t','24','-f','f32le','-ac','1','-ar',str(SR),'-'])
x=np.frombuffer(data,dtype='<f4').copy()
# Overlap the tail into the head; preserve the original recording's rhythm.
n=SR*2; a=np.linspace(0,1,n,endpoint=False);head=x[-n:]*(1-a)+x[:n]*a
loop=np.concatenate([head,x[n:-n]])
write('RailLoop',loop,.55)
(OUT/'AudioManifest.json').write_text(json.dumps({'seed':112026,'sampleRate':SR,'notes':'Synthetic first-pass Foley/wind; RailLoop excerpt from existing Intro rail recording at 120s with 2s seam. Music references Intro asset, not copied.', 'clips':stats},ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(stats,ensure_ascii=False))
