"""Draws the two atlases of the dressing, 2048 px, from noise and type only. python -X utf8 -I tex_dress.py -> .tmp/dense/art/T_Env_Dress{Ground,Paper}_{BC,N,MOS}.png"""
import glob, math, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
R=Path(__file__).resolve().parents[2].as_posix()+'/'; O=R+'.tmp/dense/art/'; F=R+'.tmp/asset-staging/downloads/googlefonts/'
S=2048; rng=np.random.default_rng(5500)
def font(word,size): return ImageFont.truetype(sorted(f for f in glob.glob(F+'**/*.ttf',recursive=True) if word.lower() in f.lower().replace('\\','/').split('/')[-1])[0],size)
def noise(h,w,cell,oct=4,wrap=False):
    out=np.zeros((h,w)); amp=1; tot=0
    for o in range(oct):
        gy,gx=max(2,int(math.ceil(h/cell))+1),max(2,int(math.ceil(w/cell))+1)
        g=rng.random((gy,gx))
        if wrap: g[:,-1]=g[:,0]
        im=np.array(Image.fromarray((g*65535).astype(np.uint16).astype(np.int32),mode='I').resize((w,h),Image.BICUBIC)).astype(float)/65535
        out+=im*amp; tot+=amp; amp*=.5; cell=max(2,cell/2)
    return np.clip(out/tot,0,1)
def blob(h,w,rough=.35,cell=130,aspect=1):
    y,x=np.mgrid[0:h,0:w]; d=np.hypot((x/w-.5)*2,(y/h-.5)*2)
    return 1-d+(noise(h,w,cell,5)-.5)*2*rough
def smooth(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
C=np.zeros((S,S,3)); A=np.zeros((S,S)); M=np.zeros((S,S,3)); M[...,1]=1   # metal, occlusion, smoothness
NX=np.zeros((S,S)); 
def put(x,y,rgb,alpha,gloss,height=None):
    h,w=alpha.shape; C[y:y+h,x:x+w]=rgb; A[y:y+h,x:x+w]=np.clip(alpha,0,1); M[y:y+h,x:x+w,2]=gloss
    if height is not None: NX[y:y+h,x:x+w]=height
def col(h,w,*c): return np.ones((h,w,1))*np.array(c,float)
def edge(h,w,m=10):
    y,x=np.mgrid[0:h,0:w]; return smooth(0,m,np.minimum(np.minimum(x,w-1-x),np.minimum(y,h-1-y)))
# four puddles: black water, a damp rim that darkens the ground round it
for i,(rough,cell) in enumerate(((.42,170),(.5,120),(.38,210),(.55,90))):
    f=blob(512,512,rough,cell); water=smooth(.30,.36,f); damp=smooth(.10,.30,f)
    g=col(512,512,20,19,17)*(1-water[...,None])+col(512,512,7,8,9)*water[...,None]
    put(i*512,0,g,np.maximum(damp*.5,water*.93)*edge(512,512),.55+.40*water)
# two repairs of tarmac with a glossy seam
for i in range(2):
    h=w=512; y,x=np.mgrid[0:h,0:w]; n=(noise(h,w,60,4)-.5)*46; m=np.minimum(np.minimum(x,w-1-x),np.minimum(y,h-1-y))-24+n*(.5 if i==0 else 1)
    inside=smooth(0,5,m); seam=smooth(0,5,m)*(1-smooth(12,22,m)); grain=(rng.random((h,w))-.5)*16+(noise(h,w,30,3)-.5)*14
    g=col(h,w,34,33,32)+grain[...,None]; g=g*(1-seam[...,None])+col(h,w,10,10,11)*seam[...,None]
    put(i*512,512,np.clip(g,0,255),inside*.88,.2+.42*seam,grain*.03)
# oil: one large, two small
def oil(h,w,r):
    f=blob(h,w,.5,h/4); d=np.zeros((h,w)); y,x=np.mgrid[0:h,0:w]
    for _ in range(26): a,b,c=rng.random(3); d=np.maximum(d,smooth(1.0,.6,np.hypot(x-a*w,y-b*h)/(2+c*c*h*.045)))
    return np.maximum(smooth(.25,.6,f)*r,d*.7)*edge(h,w)
for x,y,s in ((1024,512,512),(1536,512,256),(1792,512,256)): o=oil(s,s,.85); put(x,y,col(s,s,9,9,10),o*.82,.35+.4*o)
# water from an air conditioner: it runs from the wall (upper edge) to the gutter
h,w=256,512; y,x=np.mgrid[0:h,0:w]; path=w*.5+np.cumsum((rng.random(h)-.5)*7)+np.sin(np.arange(h)/33)*16; wid=np.linspace(30,62,h)+(noise(h,w,60)[:,0]-.5)*30
f=1-np.abs(x-path[:,None])/wid[:,None]; f+=(noise(h,w,40)-.5)*.6; f*=smooth(0,14,y)*smooth(h,h-40,y); water=smooth(.35,.5,f); damp=smooth(-.05,.35,f)
put(1536,768,col(h,w,18,17,15)*(1-water[...,None])+col(h,w,7,8,9)*water[...,None],np.maximum(damp*.5,water*.88)*edge(h,w,6),.5+.43*water)
# strips along the foot of a wall, endless to the sides: dirt, and seeping water
for y0,c,a,g0 in ((1024,(26,23,18),.8,.2),(1280,(12,12,12),.8,.86)):
    h,w=256,1024; y=np.linspace(0,1,h)[:,None]; n=noise(h,w,128,5,True); f=smooth(1,0,y+(n-.5)*.9)*smooth(1.0,.8,y); put(0,y0,col(h,w,*c)+((n-.5)*14)[...,None],f*a,g0)
# soft shadow under a thing, round and long
y,x=np.mgrid[0:256,0:256]/255.; put(1024,1024,col(256,256,4,4,4),smooth(1,.15,np.hypot(x-.5,y-.5)*2)*.8,.1)
put(1280,1024,col(256,256,4,4,4),smooth(0,.28,np.minimum(x,1-x))*smooth(1,0,y)*.85,.1)
# dust and sand blown into a corner
h=w=512; f=blob(h,w,.7,100); put(1536,1024,col(h,w,86,74,56)+((rng.random((h,w))-.5)*30)[...,None],smooth(.05,.8,f)*edge(h,w)*.62,.08)
# worn paint: two lines, one bar of a crossing, one word
def worn(h,w,mask,k=.52): n=noise(h,w,90,5)*.65+noise(h,w,9,2)*.35; return mask*smooth(k+.12,k-.06,n)
for i in range(2): m=np.zeros((128,1024)); m[26:102]=1; put(1024,1280+128*i,col(128,1024,158,152,136)-((noise(128,1024,50)*50)[...,None]),worn(128,1024,m,.50+.05*i)*.85,.3)
im=Image.new('L',(1024,512)); d=ImageDraw.Draw(im); ft=font('Anton',330); b=d.textbbox((0,0),'CHẬM',font=ft); d.text((512-(b[0]+b[2])/2,256-(b[1]+b[3])/2),'CHẬM',font=ft,fill=255); put(0,1536,col(512,1024,140,135,121)-((noise(512,1024,60)*44)[...,None]),worn(512,1024,np.array(im)/255.,.455)*.62,.3)
# tyres: a pair of thin lines from motorbikes, a braking mark
for i in range(2):
    h,w=128,1024; y,x=np.mgrid[0:h,0:w]; a=np.zeros((h,w))
    for c in ((40,88) if i==0 else (64,)): q=c+np.sin(x/190+c)*9; a=np.maximum(a,smooth(15 if i else 9,6 if i else 4,np.abs(y-q))*(.55+.45*((x+np.abs(y-q)*1.5)%14<8)))
    put(1024,1536+128*i,col(h,w,10,10,10),a*(.35+.65*noise(h,w,200))*smooth(0,90,np.minimum(x,w-1-x))*.75,.3)
# crumbled plaster and stones
h,w=256,512; a=np.zeros((h,w)); g=np.zeros((h,w,3)); ht=np.zeros((h,w)); y,x=np.mgrid[0:h,0:w]
for _ in range(330):
    px=w*.5+rng.normal()*w*.17; py=h*.5+rng.normal()*h*.16; r=1.2+rng.random()**3*9; an=rng.random()*3; dx,dy=x-px,y-py; q=np.maximum(abs(dx*math.cos(an)+dy*math.sin(an)),abs(-dx*math.sin(an)+dy*math.cos(an))*1.5)
    k=q<r; t=60+rng.random()*85; g[k]=(t,t*.93,t*.82); a[k]=1; ht[k]=(r-q[k])/8
put(1024,1792,g,a*.97,.12,ht)
# rust that has run down from a grating
h,w=256,512; f=blob(h,w,.6,90); put(1536,1792,col(h,w,70,40,24),smooth(.1,.9,f)*.55*edge(h,w),.2)
gy,gx=np.gradient(NX); nrm=np.dstack((-gx*3,gy*3,np.ones((S,S)))); nrm/=np.linalg.norm(nrm,axis=2,keepdims=True)
fine=(rng.random((S,S,1))-.5)*5
Image.fromarray(np.dstack((np.clip(C+fine,0,255),A*255)).astype(np.uint8),'RGBA').save(O+'T_Env_DressGround_BC.png')
Image.fromarray(((nrm*.5+.5)*255).astype(np.uint8)).resize((1024,1024),Image.BOX).save(O+'T_Env_DressGround_N.png')
q=np.dstack((M[...,0],M[...,1],np.zeros((S,S)),M[...,2]))*255; Image.fromarray(q.astype(np.uint8),'RGBA').resize((1024,1024),Image.BOX).save(O+'T_Env_DressGround_MOS.png')
print('ground done')
