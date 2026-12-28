"""Game shots from The Free Firearm Sound Library (CC0): python -I shots.py "FOLDER OF THE LIBRARY" OUT_DIR
Every variation joins another take recorded near the source with a quiet room tail recorded further away. Needs numpy and ffmpeg."""
import subprocess, sys, os, wave, numpy as np
SR = 44100
#      near takes, far takes, length, level of the tail, loudness, darkness (Hz of a gentle low-pass, 0 = none)
MAP = {'LK-W01': (['Walther PPQ/X_39P'], ['Walther PPQ/X_31P'], .95, .22, -13.5, 0),
       'LK-W02': (['Smith & Wesson 642/V_27P'], ['Smith & Wesson 642/V_22P'], 1.25, .40, -12.0, 0),
       'LK-W03': (['Carl Gustav M45/G_31P'], ['Carl Gustav M45/G_20P'], .62, .15, -15.0, 9000),
       'LK-W04': (['PPSh/P_30P'], ['PPSh/P_16P'], .55, .12, -15.0, 0),
       'LK-W05': (['AK-47/C_28P'], ['AK-47/C_31P'], 1.10, .28, -13.0, 0),
       'LK-W06': (['AR-15/D_32P'], ['AR-15/D_24P'], .95, .25, -13.5, 0),
       'LK-W07': (['SKS/U_14P'], ['SKS/U_19P'], 1.35, .42, -12.0, 0),
       'LK-W08': (['Savage 10 .300 Blackout/T_27P'], ['Savage 10 .300 Blackout/T_17P'], .85, .20, -14.0, 7500),
       'LK-W09': (['Nova/O_21P'], ['Nova/O_17P'], 1.45, .45, -11.0, 0),
       'LK-W10': (['Tikka/W_29P'], ['Tikka/W_24P'], 2.00, .55, -10.5, 0)}
def load(root, f):
    r = subprocess.run(['ffmpeg', '-v', 'error', '-i', os.path.join(root, f+'.wav'), '-ac', '2', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True, check=True).stdout
    return np.frombuffer(r, np.float32).reshape(-1, 2).astype(float)
def takes(x, length):
    """Starts of separate shots: far apart, loud, with a silent moment before."""
    e = np.abs(x).max(1); n = SR//1000; m = e[:len(e)//n*n].reshape(-1, n).max(1); out = []
    for i in np.nonzero(m > .25*m.max())[0]:
        if not out or i-out[-1][1] > 1500: out.append([i, i])
        out[-1][1] = i
    return [int(a*n) for a, _ in out if a*n+length*SR < len(x)+SR*.3]
def filt(x, lo, hi):
    f = np.fft.rfft(x, 2*len(x)); w = np.fft.rfftfreq(2*len(x), 1/SR); f *= 1/np.sqrt(1+(lo/np.maximum(w, 1))**6)
    if hi: f *= 1/np.sqrt(1+(w/hi)**4)
    return np.fft.irfft(f)[:len(x)]
def cut(x, at, n):
    a = max(0, at-int(.002*SR)); y = np.zeros(n); s = x[a:a+n]; y[:len(s)] = s; return y
def main(root, out):
    os.makedirs(out, exist_ok=True)
    for name, (near, far, length, tail, loud, dark) in MAP.items():
        n = int(length*SR); N = [(load(root, f)) for f in near]; F = [load(root, f) for f in far]
        a = [(x[:, c], t) for c in (0, 1) for x in N for t in takes(x, length)]; b = [(x.mean(1), t) for x in F for t in takes(x, length)]
        for k in range(3):
            (x, t), (y, u) = a[k % len(a)], b[k % len(b)]; s = cut(x, t, n); q = cut(y, u, n); time = np.arange(n)/SR
            s = s/np.abs(s).max()*np.exp(-time*2.2/length)+tail*q/np.abs(q).max()*np.minimum(1, time/.03)
            s = filt(s, 45, dark); w = int(.05*SR); rms = np.sqrt(np.convolve(s*s, np.ones(w)/w, 'same').max()); s *= 10**(loud/20)*1.6/rms
            s = np.tanh(s*1.25)*.92      # a soft limiter: loud but never cut off
            s *= np.minimum(1, time/.0008)*np.minimum(1, (length-time)/(length*.45))**1.6; s[-1] = 0
            with wave.open(os.path.join(out, f'{name}_{k+1}.wav'), 'wb') as o: o.setnchannels(1); o.setsampwidth(2); o.setframerate(SR); o.writeframes((s*32767).astype('<i2').tobytes())
        c = np.fft.rfft(s); hz = np.fft.rfftfreq(n, 1/SR); p = np.abs(c)**2; print(name, 'near takes', len(a), 'far', len(b), 'peak %.2f' % np.abs(s).max(), 'centre %d Hz' % (np.sum(hz*p)/np.sum(p)))
main(sys.argv[1], sys.argv[2])
