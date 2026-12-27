"""Sixteen rooms behind glass at night, 4 x 4 cells of 256: curtains, a lamp, a television, a shape that stands too still."""
import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
R=Path(__file__).resolve().parents[2].as_posix()+'/'; rng=np.random.default_rng(9); Q=4; N=256*2; atlas=Image.new('RGB',(1024,1024))
def glow(w,h,cx,cy,r,inner,outer):
    y,x=np.mgrid[0:h,0:w]; d=np.clip(np.hypot(x-cx*w,(y-cy*h))/(r*w),0,1)[...,None]; d=d*d*(3-2*d); return np.array(inner,float)*(1-d)+np.array(outer,float)*d
def room(k):
    warm=((255,196,112),(96,48,18)); white=((214,232,216),(58,78,74)); tv=((110,160,230),(14,20,42)); red=((230,60,36),(38,8,6)); dim=((178,112,52),(34,18,9)); teal=((150,214,190),(24,50,46))
    ink,cur,extra={0:(warm,'half','lamp'),1:(warm,'thin',''),2:(white,'none','tube'),3:(tv,'half','tv'),4:(warm,'thin','man'),5:(dim,'thin',''),6:(red,'none','altar'),7:(white,'blind',''),8:(warm,'none','shelf'),9:(teal,'thin',''),10:(dim,'half','lamp'),11:(warm,'blind',''),12:(white,'half','clothes'),13:(dim,'none','man'),14:(tv,'thin',''),15:(warm,'paper','')}[k]
    a=glow(N,N,.5+.25*(rng.random()-.5),.22 if extra in ('tube','lamp','') else .6,.85,*ink); im=Image.fromarray(np.clip(a,0,255).astype(np.uint8)); d=ImageDraw.Draw(im); m=lambda c,t: tuple(int(v*t) for v in c)
    d.rectangle((0,int(N*.86),N,N),fill=m(ink[1],.5))
    if extra=='lamp': d.line((N*.5,0,N*.5,N*.17),fill=m(ink[1],.4),width=5); d.polygon([(N*.40,N*.27),(N*.60,N*.27),(N*.54,N*.16),(N*.46,N*.16)],fill=m(ink[0],.55)); d.ellipse((N*.465,N*.25,N*.535,N*.31),fill=(255,244,214))
    if extra=='tube': d.rectangle((N*.2,N*.08,N*.8,N*.105),fill=(244,255,248)); d.rectangle((N*.62,N*.42,N*.95,N*.86),fill=m(ink[1],.7))
    if extra=='tv': d.rectangle((N*.3,N*.52,N*.7,N*.78),fill=(8,10,16)); d.rectangle((N*.33,N*.55,N*.67,N*.75),fill=(190,222,255))
    if extra=='shelf':
        for y in (.34,.52,.70):
            d.rectangle((N*.08,N*y,N*.92,N*(y+.015)),fill=m(ink[1],.35)); x=.1
            while x<.88: w=.03+rng.random()*.06; h=.05+rng.random()*.09; d.rectangle((N*x,N*(y-h),N*(x+w),N*y),fill=m([ink[1],(120,40,24),(40,60,70),(150,110,50)][rng.integers(4)],.55)); x+=w+.012
    if extra=='altar':
        d.rectangle((N*.25,N*.55,N*.75,N*.9),fill=(26,5,4)); 
        for x in (.36,.64): d.ellipse((N*(x-.02),N*.42,N*(x+.02),N*.5),fill=(255,170,90))
        d.rectangle((N*.44,N*.3,N*.56,N*.5),fill=(120,40,22))
    if extra=='clothes':
        d.line((0,N*.3,N,N*.27),fill=m(ink[1],.3),width=4)
        for x in (.15,.4,.66): d.polygon([(N*x,N*.29),(N*(x+.18),N*.29),(N*(x+.2),N*.62),(N*(x-.02),N*.62)],fill=m([(120,70,60),(50,70,96),(150,140,120)][rng.integers(3)],.6))
    if extra=='man': c=m(ink[1],.22); d.ellipse((N*.42,N*.25,N*.57,N*.43),fill=c); d.polygon([(N*.45,N*.4),(N*.54,N*.4),(N*.70,N*.52),(N*.72,N),(N*.27,N),(N*.29,N*.52)],fill=c)
    im=im.filter(ImageFilter.GaussianBlur(3 if extra!='man' else 5)); a=np.array(im).astype(float); y,x=np.mgrid[0:N,0:N]/N
    folds=lambda f,p: .72+.2*np.sin(x*f+1.7*np.sin(x*11+p)+p)+.08*np.sin(x*f*2.3)
    if cur=='half': w=np.where(x<.24+.03*np.sin(y*6),1,0)+np.where(x>.78-.04*np.sin(y*5),1,0); a=a*(1-w[...,None])+(a.mean((0,1))*folds(70,2)[...,None]*np.array((1,.8,.62))*.85)*w[...,None]
    if cur=='thin': a=np.array(Image.fromarray(a.astype(np.uint8)).filter(ImageFilter.GaussianBlur(11))).astype(float)*folds(58,rng.random()*6)[...,None]*np.array((.95,.9,.84))
    if cur=='blind': a*=(.5+.5*(np.sin(y*150)>-.2))[...,None]
    if cur=='paper': 
        a=a*.55; p=Image.fromarray(np.clip(a,0,255).astype(np.uint8)); d=ImageDraw.Draw(p)
        for _ in range(7): x0,y0=rng.random(2)*N*.75; d.rectangle((x0,y0,x0+N*.3,y0+N*.24),fill=tuple(int(v) for v in np.array((150,96,48))*(.5+rng.random()*.5)))
        a=np.array(p).astype(float)
    # dirt on the pane, darker to its rim
    g=np.array(Image.fromarray((rng.random((18,18))*255).astype(np.uint8)).resize((N,N),Image.BICUBIC)).astype(float)/255; r=np.clip(np.minimum(np.minimum(x,1-x),np.minimum(y,1-y))*9,0,1); a*=((.62+.38*r)*(.74+.34*g))[...,None]
    return Image.fromarray(np.clip(a,0,255).astype(np.uint8)).resize((256,256),Image.LANCZOS)
for k in range(16): atlas.paste(room(k),(k%4*256,k//4*256))
atlas.save(R+'.tmp/dense/art/T_Env_DressWindow_BC.png'); atlas.save(R+'.tmp/dense/window.jpg',quality=88); open(R+'.tmp/dense/raw/DressWindow_1024_1024.rgba','wb').write(atlas.convert('RGBA').tobytes()); print('window done')
