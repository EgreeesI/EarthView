import numpy as np, sys, math, datetime as dt
from PIL import Image, ImageFilter

T = '/home/claude/tex/'
day = np.asarray(Image.open(T+'earth_atmos_2048.jpg').convert('RGB'), dtype=np.float32)/255
night = np.asarray(Image.open(T+'earth_lights_2048.png').convert('RGB'), dtype=np.float32)/255
spec = np.asarray(Image.open(T+'earth_specular_2048.jpg').convert('L'), dtype=np.float32)/255
cl = Image.open(T+'earth_clouds_1024.png').convert('RGBA').getchannel('A').resize((2048,1024), Image.BICUBIC)
cl = np.asarray(cl, dtype=np.float32)/255

def subsolar(t):
    jd = t.timestamp()/86400 + 2440587.5
    n = jd - 2451545.0
    L = math.radians((280.460 + 0.9856474*n) % 360)
    g = math.radians((357.528 + 0.9856003*n) % 360)
    lam = L + math.radians(1.915)*math.sin(g) + math.radians(0.020)*math.sin(2*g)
    eps = math.radians(23.439 - 0.0000004*n)
    dec = math.asin(math.sin(eps)*math.sin(lam))
    ra = math.atan2(math.cos(eps)*math.sin(lam), math.cos(lam))
    gmst = (280.46061837 + 360.98564736629*n) % 360
    lon = math.degrees(ra) - gmst
    lon = (lon + 180) % 360 - 180
    return math.degrees(dec), lon

def vec(lat, lon):
    la, lo = np.radians(lat), np.radians(lon)
    return np.stack([np.cos(la)*np.cos(lo), np.cos(la)*np.sin(lo), np.sin(la)], -1)

def sample(tex, lat, lon):
    h, w = tex.shape[:2]
    fx = (lon + 180)/360*w - 0.5; fy = np.clip((90 - lat)/180*h - 0.5, 0, h-1.001)
    x0 = np.floor(fx).astype(int); y0 = np.floor(fy).astype(int)
    ax = fx - x0; ay = fy - y0
    x0m = x0 % w; x1 = (x0 + 1) % w; y1 = np.minimum(y0 + 1, h-1)
    if tex.ndim == 3: ax = ax[...,None]; ay = ay[...,None]
    return (tex[y0,x0m]*(1-ax)+tex[y0,x1]*ax)*(1-ay) + (tex[y1,x0m]*(1-ax)+tex[y1,x1]*ax)*ay

def render(size, clat, clon, t, clouds=True, radius=0.42, bg='stars', moon=False, seed=1):
    S = size
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    u = (xx - S/2)/(S*radius); v = -(yy - S/2)/(S*radius)
    r2 = u*u + v*v
    inside = r2 <= 1
    z = np.sqrt(np.clip(1 - r2, 0, 1))
    # view frame: camera along center vector
    c = vec(clat, clon)
    east = np.array([-math.sin(math.radians(clon)), math.cos(math.radians(clon)), 0.0])
    north = np.cross(c, east)
    P = z[...,None]*c + u[...,None]*east + v[...,None]*north
    lat = np.degrees(np.arcsin(np.clip(P[...,2], -1, 1)))
    lon = np.degrees(np.arctan2(P[...,1], P[...,0]))
    sl, so = subsolar(t)
    s = vec(sl, so)
    cosz = (P @ s)
    dayc = sample(day, lat, lon)
    nightc = sample(night, lat, lon)
    sp = sample(spec, lat, lon)
    k = np.clip((cosz + 0.08)/0.22, 0, 1)[...,None]  # smooth terminator
    lit = np.clip(cosz, 0, 1)[...,None]
    diffuse = dayc*(0.08 + 1.05*lit**0.8)
    # ocean specular glint (view dir = c)
    hvec = s + c; hvec = hvec/np.linalg.norm(hvec)
    nh = np.clip(P @ hvec, 0, 1)
    glint = (sp*nh**60*0.55)[...,None]*np.array([1.0, 0.95, 0.85])
    col = diffuse + glint*lit
    if clouds:
        cc = sample(cl, lat, lon)[...,None]
        col = col*(1 - cc*0.92*k) + cc*(0.04 + 1.0*lit**0.7)*k
    nl = nightc**1.2*np.array([1.0, 0.82, 0.55])*1.6
    if clouds: nl = nl*(1 - sample(cl, lat, lon)[...,None]*0.7)
    col = col*k + (dayc*0.035 + nl)*(1 - k)
    # twilight warm tint
    tw = np.exp(-((cosz - 0.0)/0.07)**2)[...,None]
    col = col + tw*np.array([0.25, 0.10, 0.02])*0.12*np.clip(1-0.0,0,1)
    # limb atmosphere scattering
    limb = (1 - z)**2.5
    col = col*(1 - 0.35*limb[...,None]) + limb[...,None]*np.array([0.35, 0.6, 1.0])*np.clip(cosz+0.25, 0, 1)[...,None]*0.9
    # background
    rng = np.random.default_rng(seed)
    out = np.zeros((S, S, 3), np.float32)
    if bg == 'stars':
        n = int(S*S/350)
        ys = rng.integers(0, S, n); xs = rng.integers(0, S, n)
        b = rng.random(n)**3
        tint = np.stack([0.85+0.15*rng.random(n), 0.85+0.15*rng.random(n), 0.9+0.1*rng.random(n)], -1)
        out[ys, xs] = b[:,None]*tint
    # outer halo
    rr = np.sqrt(r2)
    halo = np.clip(1 - (rr - 1)/0.06, 0, 1)**3 * (rr > 1)
    # halo brighter on sun side
    ang = (u[...,None]*east + v[...,None]*north) / np.maximum(rr, 1e-6)[...,None]
    sunside = np.clip((ang @ s)*0.8 + 0.35, 0.1, 1)
    out += (halo*sunside)[...,None]*np.array([0.30, 0.55, 1.0])*0.8
    # anti-alias edge
    edge = np.clip((1 - rr)*S*radius, 0, 1)[...,None]
    out = out*(1 - edge) + np.clip(col, 0, 1)*edge
    img = Image.fromarray((np.clip(out, 0, 1)**(1/1.05)*255).astype(np.uint8))
    if moon:
        m = render_moon(int(S*0.07))
        img.paste(m, (int(S*0.86), int(S*0.05)), m)
    return img, (sl, so)

def render_moon(d):
    yy, xx = np.mgrid[0:d, 0:d].astype(np.float32)
    u = (xx-d/2)/(d/2); v = (yy-d/2)/(d/2); r2 = u*u+v*v
    rng = np.random.default_rng(5)
    base = 0.62 + 0.08*rng.standard_normal((d, d))
    for _ in range(14):
        cx, cy, rr = rng.uniform(-0.7,0.7), rng.uniform(-0.7,0.7), rng.uniform(0.08,0.3)
        base -= 0.12*np.exp(-((u-cx)**2+(v-cy)**2)/(rr*rr))
    z = np.sqrt(np.clip(1-r2,0,1)); shade = 0.35+0.65*np.clip(-0.5*u-0.3*v+0.8*z,0,1)
    g = np.clip(base*shade,0,1)
    a = np.clip((1-np.sqrt(r2))*d/2,0,1)
    arr = np.dstack([g,g,g*1.02,a]); arr = (np.clip(arr,0,1)*255).astype(np.uint8)
    return Image.fromarray(arr, 'RGBA').filter(ImageFilter.SMOOTH)

if __name__ == '__main__':
    t = dt.datetime(2026, 11, 26, 8, 26, tzinfo=dt.timezone.utc)
    views = {
        'europe': (45, 15, True, True),
        'europe_noclouds': (45, 15, False, False),
        'americas': (15, -80, True, True),
        'asia': (25, 100, True, False),
        'atlantic': (20, -30, True, False),
    }
    for name, (la, lo, c, m) in views.items():
        im, ss = render(1400, la, lo, t, clouds=c, moon=m, seed=hash(name) % 1000)
        im.save(f'/home/claude/prev_{name}.jpg', quality=90)
        print(name, ss)

def render_map(W, t, clouds=True):
    H = W//2
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    lon = xx/W*360 - 180; lat = 90 - yy/H*180
    P = vec(lat, lon); sl, so = subsolar(t); s = vec(sl, so)
    cosz = P @ s
    k = np.clip((cosz + 0.08)/0.22, 0, 1)[...,None]
    d = sample(day, lat, lon)*(0.25+0.85*np.clip(cosz,0,1)[...,None]**0.5)
    if clouds:
        cc = sample(cl, lat, lon)[...,None]; d = d*(1-cc*0.8)+cc*0.9*np.clip(cosz+0.2,0,1)[...,None]
    n = sample(day, lat, lon)*0.10 + sample(night, lat, lon)**1.2*np.array([1,0.82,0.55])*1.5
    col = d*k + n*(1-k)
    return Image.fromarray((np.clip(col,0,1)*255).astype(np.uint8))
