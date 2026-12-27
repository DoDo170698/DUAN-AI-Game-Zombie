"""Night sky over a flooded city, 4096 x 2048: thin torn clouds lit from below, glow of the city, far towers in the haze. Row means stay those of the old picture, so probes baked under it still fit."""
import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter
R=Path(__file__).resolve().parents[2].as_posix()+'/'; W,H=4096,2048; HH=H//2; rng=np.random.default_rng(77)
old=np.array(Image.open(R+'Assets/GameZombie/Art/Textures/Surfaces/T_Env_NightSky_BC.png').convert('RGB').resize((64,H),Image.BOX)).astype(np.float32).mean(1)
az=(np.arange(W,dtype=np.float32)+.5)/W*2*math.pi; el=(1-(np.arange(HH,dtype=np.float32)+.5)/HH)*math.pi/2
def vnoise(u,v,seed):
    g=np.random.default_rng(seed).random((256,256),dtype=np.float32); iu,iv=np.floor(u).astype(np.int32),np.floor(v).astype(np.int32); fu,fv=u-iu,v-iv; fu=fu*fu*(3-2*fu); fv=fv*fv*(3-2*fv)
    a,b,c,d=g[iv&255,iu&255],g[iv&255,(iu+1)&255],g[(iv+1)&255,iu&255],g[(iv+1)&255,(iu+1)&255]; return (a+(b-a)*fu)+((c+(d-c)*fu)-(a+(b-a)*fu))*fv
def fbm(u,v,seed,o=5):
    s=0; a=.5; 
    for k in range(o): s=s+a*vnoise(u,v,seed+k); u,v=u*2.03+7.1,v*2.03+3.7; a*=.5
    return s/(1-.5**o)
sm=lambda a,b,x: np.clip((x-a)/(b-a),0,1)**2*(3-2*np.clip((x-a)/(b-a),0,1))
E=np.sin(el)[:,None]; C=np.cos(el)[:,None]; k=1/(E+.16); X=C*np.cos(az)[None]*k; Z=C*np.sin(az)[None]*k
w1=fbm(X*.9+5,Z*.9+5,11,3)-.5; w2=fbm(X*.9+40,Z*.9+9,21,3)-.5
low=fbm(X*1.15+w1*1.9,Z*1.5+w2*1.9,31,6); high=fbm(X*2.6+w2*2.4+60,Z*1.0+w1*1.2+20,51,5)
cloud=sm(.44,.74,low); veil=sm(.42,.8,high)*.5
h=np.clip(1-np.arcsin(E)/(math.pi/2),0,1)      # 1 at the horizon
glow=np.exp(-((1-h)*90/9.)) ; wide=np.exp(-((1-h)*90/24.))
city=(.55+.45*np.cos(az-1.1))*.8+.35*np.exp(-((np.angle(np.exp(1j*(az-3.9))))/.35)**2); city=city[None].astype(np.float32)
lerp=lambda a,b,t: np.array(a,np.float32)*(1-t[...,None])+np.array(b,np.float32)*t[...,None]
one=np.ones((HH,W),np.float32)
sky=lerp((19,28,46),(35,42,60),(wide*one)); sky+=np.array((62,46,34),np.float32)*(glow*city)[...,None]+np.array((20,17,16),np.float32)*(wide*city)[...,None]
# stars where no cloud is
st=np.zeros((HH,W),np.float32); n=1500; yy=(rng.random(n)**1.4*HH*.8).astype(int); xx=rng.integers(0,W,n); st[yy,xx]=rng.random(n)**4*95+10; st=st+.35*(np.roll(st,1,1)+np.roll(st,-1,1)+np.roll(st,1,0)+np.roll(st,-1,0))+.12*(np.roll(st,(1,1),(0,1))+np.roll(st,(-1,1),(0,1))+np.roll(st,(1,-1),(0,1))+np.roll(st,(-1,-1),(0,1)))
sky+=(st*(1-np.clip(cloud*1.6+veil,0,1))*(1-glow))[...,None]*np.array((.9,.95,1.),np.float32)
under=lerp((50,56,70),(104,88,78),np.clip(wide*city*1.25,0,1)*one); edge=np.clip(low-fbm(X*1.15+w1*1.9+.09,Z*1.5+w2*1.9+.05,31,6),-.08,.08)*4.5
sky=sky*(1-(cloud*.8)[...,None])+under*(1+edge)[...,None]*(cloud*.8)[...,None]; sky=sky*(1-(veil*.55)[...,None])+(under*.92)*(veil*.55)[...,None]
# towers: far, blue with haze, a few rooms still lit
ppd=W/360.
def tower(a,wd,ht,tone,lit):
    global sky
    x0=int(a*ppd); w=max(3,int(wd*ppd)); t=int(ht*ppd); ys=np.arange(HH-t,HH); xs=(x0+np.arange(w))%W; f=np.linspace(.30,.62,t)[:,None]   # the lower part drowns in haze
    side=np.where(np.arange(w)<w*.62,1.,.86)[None]
    body=np.array(tone,np.float32)[None,None]*side[...,None]; s=sky[np.ix_(ys,xs)]; s=s*f[...,None]+body*(1-f[...,None])
    m=np.zeros((t,w),np.float32); 
    for y in range(5,t-4,5):
        for x in range(2,w-2,4):
            if rng.random()<lit: m[y:y+2,x:x+2]=rng.random()*.7+.3
    c=np.where(rng.random((t//5+1,w//4+1))<.7,1,0).repeat(5,0).repeat(4,1)[:t,:w]
    s+=m[...,None]*np.where(c[...,None]>0,np.array((92,70,40),np.float32),np.array((58,74,80),np.float32))
    sky[np.ix_(ys,xs)]=s
    if ht>9: yy,xx=HH-t-6,(x0+w//2)%W; sky[yy:yy+7,xx]*=.7; sky[yy-1:yy+2,[xx,(xx+1)%W]]+=np.array((120,14,10),np.float32)
for _ in range(150): tower(rng.random()*360,rng.random()*2.4+1.2,rng.random()**2*5+1.6,(27,33,46),.03)
for a,wd,ht in ((12,2.4,12),(17,1.8,15.5),(24,3,9),(66,2.2,13),(71,1.6,10),(118,2.6,16.5),(123,2,11),(168,2,12),(205,2.4,14),(211,1.7,10.5),(214,2.8,8.5),(258,2.1,15),(264,2.6,10),(300,1.8,12.5),(338,2.5,16),(344,1.7,11)): tower(a,wd,ht,(30,37,52),.085)
hz=np.exp(-np.arange(HH)[::-1]/(3.2*ppd))[:,None]*.5; sky=sky*(1-hz[...,None])+np.array((74,70,74),np.float32)*hz[...,None]
soft=np.array(Image.fromarray(np.clip(sky,0,255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.7))).astype(np.float32)
# means as before, row by row
d=soft.mean(1)-old[:HH]; k=np.ones(121)/121; d=np.stack([np.convolve(np.pad(d[:,c],60,mode='edge'),k,'valid') for c in range(3)],1); soft-=d[:,None]*.85
full=np.concatenate([soft,np.repeat(old[HH:,None],W,1)],0)+(rng.random((H,W,1),dtype=np.float32)-.5)*1.6
im=Image.fromarray(np.clip(full,0,255).astype(np.uint8)); im.save(R+'.tmp/dense/art/T_Env_NightSky_BC.png'); im.crop((0,0,W,HH+60)).resize((2000,524),Image.LANCZOS).save(R+'.tmp/dense/sky_new.jpg',quality=88)
new=np.array(im.resize((64,H),Image.BOX)).astype(float).mean(1); print('rows old/new',[(old[i].round().tolist(),new[i].round().tolist()) for i in (10,300,700,1000)])
