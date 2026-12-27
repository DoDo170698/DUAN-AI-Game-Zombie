"""Leaflets, stencils, plates, leaves and litter, cut out. Every name and number is made up: the numbers begin with 0000 or 1234."""
import glob, math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops
R=Path(__file__).resolve().parents[2].as_posix()+'/'; O=R+'.tmp/dense/art/'; F=R+'.tmp/asset-staging/downloads/googlefonts/'
S=2048; rng=np.random.default_rng(5501); atlas=Image.new('RGBA',(S,S),(90,86,78,0))
def font(word,size): return ImageFont.truetype(sorted(f for f in glob.glob(F+'**/*.ttf',recursive=True) if word.lower() in f.lower().replace('\\','/').split('/')[-1])[0],size)
def fit(d,box,words,face,fill,top=900):
    x0,y0,x1,y1=box; size=top
    while size>6:
        f=font(face,size); b=d.textbbox((0,0),words,font=f)
        if b[2]-b[0]<=x1-x0 and b[3]-b[1]<=y1-y0: break
        size=int(size*.94)-1
    d.text(((x0+x1)/2-(b[0]+b[2])/2,(y0+y1)/2-(b[1]+b[3])/2),words,font=f,fill=fill)
def noise(h,w,c): return np.array(Image.fromarray((rng.random((max(2,h//c+2),max(2,w//c+2)))*255).astype(np.uint8)).resize((w,h),Image.BICUBIC)).astype(float)/255
def age(im,dirt=.35,torn=0.,wear=0.):
    a=np.array(im).astype(float); h,w=a.shape[:2]; n=noise(h,w,40)*.6+noise(h,w,9)*.4
    a[...,:3]*=(1-dirt*np.clip((n-.42)*2.6,0,1))[...,None]; a[...,:3]*=(.86+.14*noise(h,w,3))[...,None]
    if wear: a[...,3]*=(noise(h,w,14)*.55+noise(h,w,4)*.45)>wear
    if torn:
        y,x=np.mgrid[0:h,0:w]; m=np.minimum(np.minimum(x,w-1-x),np.minimum(y,h-1-y))+(noise(h,w,22)-.5)*torn*60-torn*6
        c=rng.integers(0,4); cx,cy=(0,w)[c&1],(0,h)[c>>1]; m=np.minimum(m,np.hypot(x-cx,y-cy)-torn*70*(noise(h,w,16)+.4)); a[...,3]*=m>0
    return Image.fromarray(np.clip(a,0,255).astype(np.uint8),'RGBA')
def put(im,x,y): atlas.paste(im,(x,y))
# --- leaflets, 256 x 340
L=[('KHOAN CẮT','BÊ TÔNG','0000 168 861','TƯ KHOAN',(196,190,172),(150,26,22)),('RÚT HẦM CẦU','GIÁ RẺ','0000 113 131','CÓ MẶT SAU 15 PHÚT',(186,178,96),(20,34,96)),
   ('CHO THUÊ','PHÒNG TRỌ','0000 247 247','CÓ GÁC - GIỜ TỰ DO',(190,186,176),(24,24,26)),('SỬA ĐIỆN','NƯỚC','0000 911 119','THỢ BA CẦN',(150,180,168),(18,42,30)),
   ('TÌM MÈO','ĐI LẠC','0000 505 050','TÊN: BÁNH BAO',(194,188,170),(30,28,28)),('TUYỂN','THỢ MAY','0000 636 363','BAO ĂN Ở',(196,166,170),(110,18,50)),
   ('CHỐNG THẤM','DỘT','0000 484 848','BẢO HÀNH 5 NĂM',(170,184,196),(16,34,84)),('DẠY KÈM','TOÁN LÝ HÓA','1234 000 000','LỚP 6 - LỚP 12',(192,190,180),(22,22,60))]
for i,(a,b,n,c,paper,ink) in enumerate(L):
    im=Image.new('RGBA',(256,340),paper+(255,)); d=ImageDraw.Draw(im)
    fit(d,(14,16,242,92),a,'Anton',ink); fit(d,(14,102,242,182),b,'Anton',ink); d.rectangle((14,194,242,200),fill=ink)
    fit(d,(14,208,242,268),n,'BarlowCondensed',ink); fit(d,(20,278,236,304),c,'BarlowCondensed',ink)
    if i in (2,4,7):
        for k in range(9): d.line((14+k*28,308,14+k*28,340),fill=(60,58,54,255)); 
    put(age(im,.45,.5 if i%3 else .9),(i%8)*256,0)
# --- stencils: only the paint, 512 x 224
for i,(a,b,ink) in enumerate((('KHOAN CẮT BÊ TÔNG','0000 168 861',(24,28,60)),('HẦM CẦU','0000 113 131',(110,20,18)),('KCBT','0000 484 848',(20,20,22)),('CẤM ĐỔ RÁC','PHẠT 200.000Đ',(126,22,18)))):
    im=Image.new('RGBA',(512,224),ink+(0,)); d=ImageDraw.Draw(im); fit(d,(10,10,502,126),a,'Anton',ink+(255,)); fit(d,(24,138,488,214),b,'Anton',ink+(255,)); put(age(im,.3,0,.30),i*512,344)
# --- plates: names of alleys (512 x 176), numbers of houses (256 x 160)
def plate(w,h,lines,back=(18,44,96),fore=(196,196,188),r=16):
    im=Image.new('RGBA',(w,h),(0,0,0,0)); d=ImageDraw.Draw(im); d.rounded_rectangle((3,3,w-4,h-4),r,fill=back+(255,)); d.rounded_rectangle((11,11,w-12,h-12),r-6,outline=fore+(255,),width=5)
    n=len(lines); y=20
    for k,(t,s) in enumerate(lines): hh=(h-40)*s; fit(d,(24,y,w-24,y+hh-4),t,'BarlowCondensed' if s<.5 else 'Anton',fore+(255,)); y+=hh
    a=np.array(age(im,.5)).astype(float); H,W=a.shape[:2]; rust=noise(H,W,26)*.7+noise(H,W,6)*.3; y,x=np.mgrid[0:H,0:W]; e=np.minimum(np.minimum(x,W-1-x),np.minimum(y,H-1-y)); k=(rust>.72)|((e<14)&(rust>.52)); a[k,:3]=(70,42,28); return Image.fromarray(a.astype(np.uint8),'RGBA')
for i,t in enumerate(((('PHƯỜNG BẾN SƯƠNG',.36),('HẺM 75',.64)),(('PHƯỜNG BẾN SƯƠNG',.36),('ĐƯỜNG BẾN ĐÒ CŨ',.64)),(('KHU PHỐ 4',.36),('HẺM 148',.64)),(('TỔ DÂN PHỐ 12',.4),('KHU PHỐ VĂN HÓA',.6)))): put(plate(512,176,t),i*512,572)
for i,t in enumerate(('75/3','75/9A','12B','148/6','7/15','27','75/21','33/4')): put(plate(256,160,((t,1.),)),i*256,752)
# --- posters and boards 384 x 512
def poster(back,rows,x,y,torn=.6,frame=None):
    im=Image.new('RGBA',(384,512),back+(255,)); d=ImageDraw.Draw(im); yy=18
    if frame: d.rectangle((0,0,383,511),outline=frame,width=14); yy=30
    for t,s,c,f in rows:
        hh=int(476*s)
        if t=='SUN': d.ellipse((82,yy+6,302,yy+226),fill=c)
        elif t=='WAVE':
            for k in range(4): d.polygon([(xx,yy+k*22+10*math.sin(xx/30+k)) for xx in range(0,385,8)]+[(384,yy+130),(0,yy+130)],fill=tuple(int(v*(1-.18*k)) for v in c))
        else: fit(d,(26,yy,358,yy+hh-8),t,f,c)
        yy+=hh
    put(age(im,.45,torn),x,y)
A,B='Anton','BarlowCondensed'
poster((116,34,26),(('SUN',.48,(196,140,54),A),('ĐÊM HỘI',.2,(206,196,170),A),('BẾN SÔNG',.2,(206,196,170),A),('CẢI LƯƠNG - 20 GIỜ',.1,(196,140,54),B)),0,916)
poster((30,62,72),(('CÀ PHÊ',.24,(204,186,140),A),('VÕNG',.24,(204,186,140),A),('ĐEN ĐÁ 15K',.13,(190,188,178),B),('SỮA ĐÁ 18K',.13,(190,188,178),B),('TRÀ ĐÁ 3K',.13,(190,188,178),B)),384,916,.2)
poster((20,24,22),(('HÔM NAY',.16,(176,170,150),A),('CƠM TẤM 35K',.15,(170,150,90),B),('BÚN BÒ 40K',.15,(176,172,160),B),('CANH CHUA 45K',.15,(176,172,160),B),('TRÀ ĐÁ 0Đ',.15,(150,90,70),B),('HẾT CƠM',.18,(150,50,44),A)),768,916,.0,(84,58,38,255))
poster((186,178,150),(('THÔNG BÁO',.2,(140,24,20),A),('CÚP ĐIỆN',.2,(30,30,32),A),('TỪ 18 GIỜ',.14,(30,30,32),B),('ĐẾN KHI CÓ',.14,(30,30,32),B),('LỆNH MỚI',.14,(30,30,32),B),('KHU PHỐ 4',.1,(30,30,32),B)),1152,916,.7)
poster((160,150,120),(('XỔ SỐ',.24,(150,26,22),A),('CHIỀU NAY',.18,(24,54,96),A),('27',.4,(150,26,22),A),('CHÚC MAY MẮN',.12,(24,54,96),B)),1536,916,.4)
# --- leaves and litter lying flat: two heaps of 512 at the foot of a wall, two drifts of 1024 x 256 that the rain left
def dull(c,s): m=.3*c[0]+.59*c[1]+.11*c[2]; return tuple(int(m+(v-m)*s) for v in c)
def shape(kind):
    s=96; im=Image.new('RGBA',(s,s),(0,0,0,0)); d=ImageDraw.Draw(im)
    if kind=='leaf':
        c=[(92,84,34),(120,92,38),(70,82,34),(104,66,30),(60,52,30)][rng.integers(5)]; c=dull(c,.72); w=rng.integers(9,17); p=[(48+w*math.sin(math.pi*t)**.8*(1 if k==0 else -1),8+80*t) for k,ts in ((0,np.linspace(0,1,14)),(1,np.linspace(1,0,14))) for t in ts]; d.polygon(p,fill=c+(255,)); d.line((48,6,48,94),fill=tuple(int(v*.6) for v in c)+(255,),width=2)
    elif kind=='bag':
        c=[(150,44,38),(150,148,140),(40,74,112),(52,90,62)][rng.integers(4)]; c=dull(c,.42); p=[(48+(24+rng.random()*20)*math.cos(t),48+(16+rng.random()*16)*math.sin(t)) for t in np.linspace(0,6.28,16)[:-1]]; d.polygon(p,fill=c+(255,)); 
        for _ in range(7): d.line([tuple(48+(rng.random(2)-.5)*56) for _ in range(3)],fill=tuple(int(v*(.62 if rng.random()<.5 else 1.2)) for v in c)+(255,),width=2)
    elif kind=='paper':
        c=[(170,164,146),(150,140,110),(164,150,150)][rng.integers(3)]; a,b=rng.integers(18,40),rng.integers(14,32); d.polygon([(48-a,48-b+rng.integers(0,8)),(48+a,48-b),(48+a-rng.integers(0,9),48+b),(48-a,48+b)],fill=c+(255,)); 
        for k in range(4): d.line((48-a+7,48-b+9+k*8,48+a-9,48-b+9+k*8),fill=tuple(int(v*.6) for v in c)+(255,),width=2)
    elif kind=='butt': d.rectangle((45,34,51,62),fill=(172,168,156,255)); d.rectangle((45,34,51,43),fill=(150,96,48,255))
    elif kind=='cup': d.ellipse((26,26,70,70),fill=(168,170,166,255)); d.ellipse((33,33,63,63),fill=(110,112,110,255)); d.line((44,40,86,10),fill=(122,74,68,255),width=4)
    elif kind=='stick': d.line((14,60,84,40),fill=(150,122,82,255),width=4)
    elif kind=='cap': d.ellipse((38,38,58,58),fill=[(108,64,58,255),(126,114,80,255),(116,118,118,255)][rng.integers(3)])
    return im
def one(kinds):
    t=shape(kinds[rng.integers(len(kinds))]); z=.42+rng.random()*.5; t=t.resize((int(96*z),)*2,Image.LANCZOS).rotate(rng.random()*360,resample=Image.BICUBIC,expand=False); t=Image.fromarray((np.array(t)*[1,1,1,1]).astype(np.uint8)); k=.55+rng.random()*.5; a=np.array(t).astype(float); a[...,:3]*=k; t=Image.fromarray(np.clip(a,0,255).astype(np.uint8),'RGBA')
    return t
for i in range(2):
    im=Image.new('RGBA',(512,512),(70,64,50,0)); kinds=['leaf']*(9,6)[i]+['bag']*i+['paper']*(0,2)[i]+['butt']*2+['cup']*i+['stick','cap']
    for _ in range((150,95)[i]):
        t=one(kinds)
        # thicker towards one side, where the wind and the rain left them
        x=int(256+rng.normal()*95-t.width/2); y=int(512-abs(rng.normal())*150-t.height*.75)
        if 0<x<512-t.width and 0<y<512-t.height: im.alpha_composite(t,(x,y))
    put(im,i*512,1440)
for i in range(2):
    im=Image.new('RGBA',(1024,256),(70,64,50,0)); kinds=['leaf']*(10,7)[i]+['bag']*i+['paper']*(1,2)[i]+['butt']*2+['cup']*i+['stick','stick','cap']; turn=rng.random()*6.28
    for _ in range((230,150)[i]):
        t=one(kinds)
        x=int(512+rng.normal()*245-t.width/2); y=int(128+26*math.sin(x/150+turn)+rng.normal()*(24+14*abs(math.sin(x/90)))-t.height/2)
        if 0<x<1024-t.width and 0<y<256-t.height: im.alpha_composite(t,(x,y))
    put(im,1024,1440+256*i)
# plain papers with a crease 2x; label of a water jug
im=Image.new('RGBA',(512,96),(28,74,120,255)); d=ImageDraw.Draw(im); 
for k in (0,1): fit(d,(12+k*256,12,244+k*256,58),'SUỐI BẠC',A,(180,188,190)); fit(d,(12+k*256,62,244+k*256,86),'NƯỚC UỐNG 20 LÍT',B,(180,188,190))
put(age(im,.3),0,1952)
a=np.array(atlas); al=a[...,3]>127
# colours run on under the cut edge, or the smaller mips would get a rim
rgb=a[...,:3].astype(float); m=al.astype(float); acc=rgb*m[...,None]; w=m.copy()
for r in (1,2,4,8,16):
    im=np.dstack([np.array(Image.fromarray((acc[...,c]/np.maximum(w,1e-6)*(w>1e-3)).astype(np.uint8)).filter(ImageFilter.BoxBlur(r))) for c in range(3)]).astype(float); ww=np.array(Image.fromarray(((w>1e-3)*255).astype(np.uint8)).filter(ImageFilter.BoxBlur(r))).astype(float)/255
    k=(w<=1e-3)&(ww>.004); acc[k]=im[k]/ww[k][:,None]; w[k]=1
rgb=np.where(w[...,None]>1e-3,np.clip(acc/np.maximum(w,1e-6)[...,None],0,255),80)
Image.fromarray(np.dstack((rgb,al*255)).astype(np.uint8),'RGBA').save(O+'T_Env_DressPaper_BC.png')
q=np.zeros((256,256,4),np.uint8); q[...,1]=255; q[...,3]=48; q[70:128,:,3]=100; Image.fromarray(q,'RGBA').save(O+'T_Env_DressPaper_MOS.png')
n=np.zeros((256,256,3),np.uint8); g=noise(256,256,10); gy,gx=np.gradient(g); v=np.dstack((-gx*1.6,gy*1.6,np.ones_like(g))); v/=np.linalg.norm(v,axis=2,keepdims=True); Image.fromarray(((v*.5+.5)*255).astype(np.uint8)).save(O+'T_Env_DressPaper_N.png')
print('paper done')
