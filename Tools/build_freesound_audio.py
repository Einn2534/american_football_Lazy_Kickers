"""Builds the 15 game clips from CC0 Freesound recordings listed in Docs/art-audio-source.md.

Usage: python Tools/build_freesound_audio.py <source folder> <output folder>
The source folder holds clips/<freesound id>.wav (FSD50K) and loops/<freesound id>.wav (FSL10K).
Output is 44100 Hz mono 16-bit PCM. Loudness targets follow the clips these replaced, so the gains
in GameAudio.cs stay valid. Requires numpy and ffmpeg (loudness measurement only).
"""
from pathlib import Path
import re,subprocess,sys,wave
import numpy as np

SRC,OUT=Path(sys.argv[1]),Path(sys.argv[2])
SR=44100
PEAK=.80
MAX_DRIVE=1.4  # transient-heavy clips stop here instead of being crushed to reach the target

def read(kind,clip):
    with wave.open(str(SRC/kind/f'{clip}.wav'),'rb') as w:
        assert w.getframerate()==SR and w.getsampwidth()==2,clip
        return np.frombuffer(w.readframes(w.getnframes()),'<i2').reshape(-1,w.getnchannels()).mean(1)/32768

def cut(clip,start,end,fade_out,fade_in=.002):
    data=read('clips',clip)[int(start*SR):int(end*SR)].copy()
    data-=data.mean()
    n=int(fade_in*SR);data[:n]*=np.linspace(0,1,n)
    n=int(fade_out*SR);data[-n:]*=np.cos(np.linspace(0,np.pi/2,n))**2
    return data

def layer(*parts):
    out=np.zeros(max(len(data) for data,_ in parts))
    for data,gain in parts:out[:len(data)]+=data/np.max(np.abs(data))*gain
    return out

def save(path,data):
    with wave.open(str(path),'wb') as w:
        w.setnchannels(1);w.setsampwidth(2);w.setframerate(SR)
        w.writeframes((np.clip(data,-1,1)*32767).round().astype('<i2').tobytes())

def loudness(path,integrated):
    """Integrated LUFS for music, loudest 400 ms for effects (padded so short clips register)."""
    log=subprocess.run(['ffmpeg','-hide_banner','-nostats','-i',str(path),'-af','adelay=500,apad=pad_dur=1,ebur128','-f','null','-'],
                       capture_output=True,text=True,encoding='utf-8',errors='replace').stderr
    if integrated:return float(re.findall(r'I:\s+(-?[\d.]+) LUFS',log)[-1])
    return max(float(x) for x in re.findall(r'M:\s*(-?[\d.]+)',log))

def limit(data,ceiling=PEAK):
    """Soft knee above 70% of the ceiling; leaves everything below it untouched."""
    knee=.7*ceiling;size=np.abs(data);over=size>knee
    out=data.copy();out[over]=np.sign(data[over])*(knee+(ceiling-knee)*np.tanh((size[over]-knee)/(ceiling-knee)))
    return out

def finish(name,data,target,integrated=False,drive=MAX_DRIVE):
    path=OUT/f'{name}.wav';gain=.5/np.max(np.abs(data))
    for _ in range(4):
        save(path,limit(data*gain));error=target-loudness(path,integrated)
        if abs(error)<.2:break
        gain=min(gain*10**(error/20),drive*PEAK/np.max(np.abs(data)))
    print(f'{name:14} {len(data)/SR:6.2f}s peak {np.max(np.abs(limit(data*gain))):.2f} loudness {loudness(path,integrated):6.1f} (target {target})')

def chorus(key,piano):
    """One 12-bar chorus at 120 BPM: exactly 24 s. The bass stems carry a one-beat (0.5 s) count-in."""
    drums,bass,organ,keys={'C':(270677,270673,270669,270694),'F':(270675,270671,270692,270696)}[key]
    n=24*SR;out=np.zeros(n)
    parts=[(read('loops',drums),1.),(read('loops',bass)[SR//2:],.9),(read('loops',organ),1.)]
    if piano:parts.append((read('loops',keys),.9))
    for data,gain in parts:
        data=data[:n].copy();m=int(.004*SR);data[-m:]*=np.linspace(1,0,m)
        out[:len(data)]+=data*gain
    return out

def main():
    OUT.mkdir(parents=True,exist_ok=True)
    finish('Button',np.pad(cut(387216,0,.10,.03,.0005),(0,int(.02*SR))),-20)
    finish('Denied',cut(387537,0,.42,.12),-14)
    finish('Hire',cut(351304,.50,1.50,.35),-12)
    finish('Upgrade',cut(138491,0,1.10,.25),-10)
    finish('Supply',cut(434143,.66,.96,.12),-16)
    finish('Throw',cut(346373,.10,.33,.06),-16)
    finish('Catch',cut(88499,3.85,4.15,.08),-18,drive=2.2)
    finish('Fail',cut(330523,0,.80,.15),-15)
    finish('Block',layer((cut(348243,.06,.35,.08),1.),(cut(321810,.06,.42,.08),.6)),-16,drive=1.8)
    finish('TD',layer((cut(182571,.35,1.95,.90,.01),1.),(cut(380695,1.92,2.62,.25),.55)),-11)
    finish('Promote',cut(397353,0,1.50,.25),-9)
    finish('Champion',cut(139972,.10,5.0,1.6,.01),-11)
    finish('ChampionJingle',cut(380696,.05,3.85,.20),-17)
    finish('Bgm1',np.concatenate([chorus('C',False),chorus('F',True),chorus('C',True)]),-22,True)
    finish('Bgm2',read('loops',383975),-22,True)

if __name__=='__main__':main()
