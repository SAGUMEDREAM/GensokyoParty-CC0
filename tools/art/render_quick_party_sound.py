# SPDX-License-Identifier: CC0-1.0
"""Render original Quick Party score and ambience. Python 3, NumPy and SciPy.

Usage: python render_quick_party_sound.py OUTPUT_DIRECTORY
All note events, instruments and soundscapes are synthesized here. No samples.
"""
from pathlib import Path
import argparse
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

RATE = 32000
PULSE = .36  # six eighths per bar, dotted quarter near 56 BPM
TAU = 2*np.pi


def strike(mix, time, samples, gain, pan):
    """Place one voice in the circular mixing buffer using equal-power pan."""
    start = round(time*RATE) % len(mix)
    stereo = gain*samples[:, None]*np.array([np.sqrt((1-pan)/2),np.sqrt((1+pan)/2)])
    first = min(len(samples),len(mix)-start)
    mix[start:start+first] += stereo[:first]
    if first < len(samples):
        mix[:len(samples)-first] += stereo[first:]


def note(mix, at, midi, duration, timbre, gain, pan, rng):
    freq = 440*2**((midi-69)/12)
    t = np.arange(round(duration*RATE))/RATE
    if timbre == "reed":
        vibrato = .0035*(1-np.exp(-t*7))*np.sin(TAU*(4.7*t+.2*t*t))
        phase = TAU*freq*np.cumsum(1+vibrato-.018*np.exp(-t*45))/RATE
        air = sosfilt(butter(2,[900,3900],fs=RATE,btype="bandpass",output="sos"),rng.standard_normal(len(t)))
        wave = np.sin(phase)+.19*np.sin(2*phase)+.055*np.sin(3*phase)+.085*air
        env = (1-np.exp(-t*23))*(.82+.18*np.exp(-t*3))
        release = .12
    else:
        phase = TAU*freq*t
        params = {"string":(2.8,.43,.22), "bass":(2,.26,.08), "chime":(1.9,.28,.16)}
        decay,second,third=params[timbre]
        ratio = 2.65 if timbre=="chime" else 2.004
        wave = np.sin(phase)+second*np.exp(-t*4)*np.sin(ratio*phase)+third*np.exp(-t*7)*np.sin(3.009*phase)
        env = (1-np.exp(-t*185))*np.exp(-decay*t)
        release = .11
    env *= np.minimum(1,np.maximum(0,(duration-t)/release))**2
    strike(mix,at,wave*env,gain,pan)


def tap(mix,at,low,gain,pan,rng):
    t=np.arange(round(RATE*.23))/RATE
    phase=TAU*((85 if low else 440)*t+(2.2 if low else 1.2)*(1-np.exp(-t*45)))
    attack=1-np.exp(-t*950)
    body=np.sin(phase)*np.exp(-t*(22 if low else 51))
    click=rng.standard_normal(len(t))*np.exp(-t*150)*.25
    strike(mix,at,attack*(body+click)*np.minimum(1,(.23-t)/.025),gain,pan)


def room(mix, loop):
    dry=mix.copy()
    for seconds,level in ((.041,.12),(.089,.083),(.151,.054),(.247,.036)):
        shift=round(seconds*RATE)
        wet=np.roll(dry[:,::-1],shift,axis=0)
        if not loop: wet[:shift]=0
        mix += level*wet


# Two answering phrases, a brighter middle register and a descending return.
# Each tuple is (eighth-note offset, MIDI pitch, held eighths).
MELODY = [
 [(0,74,1.8),(2,76,.8),(3,81,2.4)], [(0,79,1.3),(1.5,76,1),(3.5,74,2)],
 [(1,72,.9),(2,74,1.7),(4.5,69,1.2)], [(0,67,2.5),(3.5,69,1),(5,72,.8)],
 [(0,74,.8),(1,76,1.6),(3,81,1.4),(5,84,.7)], [(0,83,1.6),(2,79,.8),(3,76,2.1)],
 [(0,74,2.3),(3,72,1.1),(4.5,69,1)], [(0,67,1.7),(2,69,.7),(3,74,2.8)],
 [(1,79,1.5),(3,81,1),(4.5,84,1)], [(0,86,2.3),(3,83,1.4),(5,79,.8)],
 [(0,81,1.8),(2,79,.8),(3.5,76,1.7)], [(0,74,2.2),(4,76,1.3)],
 [(0,79,1),(1.5,76,1),(3,74,1.6),(5,72,.8)], [(0,69,2.3),(3,74,1.2),(4.5,76,1.1)],
 [(0,72,1.6),(2,69,.9),(3,67,1.7)], [(0,69,2.4),(3.5,72,1.6)]
]
CHORDS = [(50,57,62,65,69),(43,55,59,62,67),(48,55,60,64,67),(45,55,60,64,69),
          (50,57,62,65,69),(43,55,59,62,67),(48,55,60,64,67),(50,53,57,62,65),
          (53,57,60,65,69),(55,59,62,67,71),(48,55,60,64,67),(50,57,62,65,69),
          (43,55,59,62,67),(50,57,62,65,69),(48,55,60,64,67),(45,55,60,64,69)]


def promenade():
    rng=np.random.default_rng(46812)
    mix=np.zeros((round(16*6*PULSE*RATE),2))
    for bar,(melody,chord) in enumerate(zip(MELODY,CHORDS)):
        start=bar*6*PULSE
        for offset,pitch,held in melody:
            lead = "string" if 8<=bar<12 else "reed"
            note(mix,start+offset*PULSE,pitch,held*PULSE,lead,.38,.10,rng)
        note(mix,start+.009,chord[0],1.1,"bass",.32,-.06,rng)
        order = [(0,1),(1.5,2),(2.5,3),(4,2),(5,4)] if bar%2==0 else [(0,2),(2,4),(3,1),(4.5,3)]
        for offset,degree in order:
            note(mix,start+offset*PULSE+rng.uniform(.003,.018),chord[degree],.89,"string",rng.uniform(.085,.148),-.42,rng)
        if 8<=bar<12 or bar==15:
            note(mix,start+3.01*PULSE,chord[3]+7,2.1*PULSE,"reed",.13,.44,rng)
        if bar in (3,7,11,14):
            note(mix,start+4.52*PULSE,chord[4]+12,.99,"chime",.095,.48,rng)
        tap(mix,start+.016,True,.14,-.1,rng)
        if bar%4!=3: tap(mix,start+3.03*PULSE,False,.07,.47,rng)
    room(mix,True)
    return mix


def band(rng,n,lo,hi):
    """Steady-state filtered circular noise, including filter memory at loop seam."""
    raw=rng.standard_normal(n)
    sos=butter(3,[lo,hi],btype="bandpass",fs=RATE,output="sos")
    buf=sosfilt(sos,np.concatenate((raw[-RATE:],raw)))[RATE:]
    return buf/np.std(buf)


def habitat(bamboo):
    rng=np.random.default_rng(2337 if bamboo else 1248)
    seconds=14 if bamboo else 16
    n=seconds*RATE
    t=np.arange(n)/RATE
    mix=np.zeros((n,2))
    for pan in (-.65,.63):
        # Integer modulation cycles keep the wind speed continuous at wrap.
        swell=.6+.18*np.sin(TAU*t/seconds+rng.uniform(0,TAU))+.12*np.sin(TAU*3*t/seconds+rng.uniform(0,TAU))
        layer=band(rng,n,185 if bamboo else 130,1200 if bamboo else 950)*.30
        layer+=band(rng,n,1400 if bamboo else 1050,4250)*(.11 if bamboo else .18)
        strike(mix,0,layer*swell,.34,pan)
    if bamboo:
        for at,pitch in [(2.52,64),(2.76,71),(7.88,62),(11.09,67),(11.42,64)]:
            note(mix,at,pitch,.20,"string",.044,rng.uniform(-.7,.7),rng)
    else:
        for at in np.sort(rng.uniform(0,seconds,58)):
            tau=np.arange(round(.18*RATE))/RATE
            f=rng.uniform(560,1450)
            wave=np.sin(TAU*(f*tau+.21*f*tau*tau))*np.exp(-tau*35)*(1-np.exp(-tau*120))
            strike(mix,at,wave,.026,rng.uniform(-.85,.85))
    return mix


def ribbon():
    rng=np.random.default_rng(2974)
    mix=np.zeros((round(3.8*RATE),2))
    for at,pitch,length in [(0,74,.32),(.24,76,.28),(.46,79,.38),(.78,81,.42),(1.12,86,1.27)]:
        note(mix,at,pitch,length,"reed",.37,.07,rng)
        note(mix,at+.012,pitch-12,length+.22,"string",.29,-.28,rng)
    for at,pitch in [(.00,50),(.47,55),(1.12,50),(1.17,57),(1.23,62),(1.31,66),(1.41,69)]:
        note(mix,at,pitch,1.81,"string",.22,.3,rng)
    tap(mix,.0,True,.19,-.1,rng)
    tap(mix,1.12,True,.21,.0,rng)
    note(mix,1.51,86,1.84,"chime",.16,.48,rng)
    room(mix,False)
    return mix


def save(path,mix,rms):
    mix-=mix.mean(axis=0)
    mix*=min(rms/np.sqrt(np.mean(mix**2)),.77/np.max(np.abs(mix)))
    wavfile.write(path,RATE,np.rint(mix*32767).astype('<i2'))
    print(f"{path.name}  {len(mix)/RATE:.2f} s  peak {20*np.log10(np.abs(mix).max()):.2f} dBFS  RMS {20*np.log10(np.sqrt(np.mean(mix**2))):.2f} dBFS")


if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("output",type=Path)
    dest=parser.parse_args().output
    dest.mkdir(exist_ok=True,parents=True)
    save(dest/"market-promenade.wav",promenade(),.105)
    save(dest/"ravine-stream.wav",habitat(False),.042)
    save(dest/"bamboo-canopy.wav",habitat(True),.036)
    save(dest/"festival-ribbon.wav",ribbon(),.107)

