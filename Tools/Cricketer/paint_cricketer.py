"""Makes the cricketer's pictures from the download's (Docs/Cricketer.md), into Assets/Art/Cricketer:
  Top_Cloth, Bottom_Cloth   the cloth's folds in grey, for any colour to go on; the lettering and number painted out
  Top_Trim, Bottom_Trim     white where the trim is: collar, cuffs, hem and side stripes
  Shoes                     white and grey, to go with any kit
  Skin_Bearded, Skin_Clean  head, arms, eyes and teeth, laid out as SHEET in fit_cricketer.py has them
  Sheet_Cloth               the cloth and shoes in grey on one picture, for a kit of one plain colour
  Sheet                     all of it on one picture, in navy: what a player wears until he is given a kit
TeamKitsBuilder colours them for each team and skin tone.

  Blender -b -P Tools/Cricketer/paint_cricketer.py -- <folder with the unzipped download>
"""
import bpy, numpy as np, os, sys
S=sys.argv[sys.argv.index('--')+1]+'/textures/'
OUT=os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))+'/Assets/Art/Cricketer/'
# Pictures as arrays [row from the bottom, column, rgb], as saved (not linear).
def read(f):
    i=bpy.data.images.load(S+f); a=np.empty(i.size[0]*i.size[1]*4,np.float32); i.pixels.foreach_get(a); return a.reshape(i.size[1],i.size[0],4)[...,:3].copy()
def write(f,a):
    if a.ndim==2: a=np.repeat(a[...,None],3,2)
    h,w=a.shape[:2]; i=bpy.data.images.new(f,w,h); i.pixels.foreach_set(np.concatenate([np.clip(a,0,1),np.ones((h,w,1))],2).astype(np.float32).ravel()); i.filepath_raw=OUT+f+'.png'; i.file_format='PNG'; i.save()
def half(a): return (a[::2,::2]+a[1::2,::2]+a[::2,1::2]+a[1::2,1::2])/4
def blur(a,r):
    for ax in(0,1):
        p=[(0,0)]*a.ndim; p[ax]=(r+1,r); c=np.cumsum(np.pad(a,p,mode='edge'),ax); n=a.shape[ax]
        a=(np.take(c,range(2*r+1,2*r+1+n),ax)-np.take(c,range(n),ax))/(2*r+1)
    return a
def grow(m,r): return blur(m.astype(float),r)>1e-3
def fill(a,hole):
    """Paints the hole over from what is around it, coarse to fine."""
    good=(~hole).astype(float); out=a.copy(); left=hole.copy()
    g=good[...,None] if a.ndim==3 else good
    for r in(3,6,12,24,48,96):
        w=blur(blur(good,r),r); ok=left&(w>.05); v=blur(blur(a*g,r),r)
        out[ok]=(v[ok]/(w[ok][:,None] if a.ndim==3 else w[ok])); left&=~ok
    s=out.copy()
    for _ in range(3): s=blur(s,4); s[~hole]=out[~hole]
    return s
def box(shape,x0,y0,x1,y1):
    m=np.zeros(shape[:2],bool); h,w=shape[:2]; m[int((1-y1)*h):int((1-y0)*h),int(x0*w):int(x1*w)]=1; return m
def cloth(f,lettering):
    a=read(f); r,g,b=a[...,0],a[...,1],a[...,2]; lum=a.max(2)
    trim=(r>b+.04)&(lum>.25); letters=np.zeros_like(trim)
    for l in lettering:
        z=box(a.shape,*l); letters|=z&(grow((trim|((r>.35)&(b>.35)))&z,5))
    trim&=~letters
    # Folds: how light each spot is beside its surroundings of the same colour.
    shade=np.ones_like(lum)
    for m in(trim,~trim&~letters):
        w=m&(lum>.08); k=blur(w.astype(float),45); near=blur(lum*w,45)/np.maximum(k,1e-4); shade[m]=np.where(k>1e-3,lum/np.maximum(near,.05),1)[m]
    shade=fill(shade,letters|grow(trim,2)&grow(~trim,2)&(blur(trim.astype(float),2)<.5))
    return np.clip(.9*np.clip(shade,.35,1.2)**.85,0,1),blur(trim.astype(float),1)
top,topTrim=cloth('outfit-m-indiancricket-01-v2-top-D.jpg',[(.155,.17,.23,.27),(.16,.28,.42,.41),(.68,.14,.95,.48)])
bottom,bottomTrim=cloth('outfit-m-indiancricket-01-v2-bottom-D.jpg',[])
shoes=read('outfit-m-indiancricket-01-v2-footwear-D.jpg'); l=shoes.mean(2); sat=shoes.max(2)-shoes.min(2)
grey=np.where(sat>.25,.32+.35*l,.15+.8*l); shoes=np.repeat(grey[...,None],3,2)
write('Top_Cloth',half(top)); write('Top_Trim',half(topTrim)); write('Bottom_Cloth',half(bottom)); write('Bottom_Trim',half(bottomTrim)); write('Shoes',shoes)

head=read('baseColor.001.jpg'); H=head.shape[0]
lum=head.mean(2); skin=np.median(head[int(.5*H):int(.95*H),int(.05*H):int(.95*H)].reshape(-1,3),0)
# The beard, moustache and sideburns: the dark, colourless paint around the mouth and jaw.
grey=(head.max(2)-head.min(2))<.20*np.ones_like(lum)
face=box(head.shape,.22,.35,.80,.63)|box(head.shape,.22,.24,.31,.63)|box(head.shape,.70,.24,.80,.63)
nose,lips=box(head.shape,.42,.34,.60,.432),box(head.shape,.425,.48,.578,.512)|box(head.shape,.46,.462,.54,.48)
beard=grow(face&grey&(lum<.45)&~nose,6)&~nose&~lips
clean=fill(head,beard)
soft=blur(beard.astype(float),3)[...,None]; clean=head*(1-soft)+clean*soft
def sheet(h):
    a=np.empty((1024,1024,3)); a[:]=skin
    n=768; ix=(np.arange(n)*H/n).astype(int); a[256:,:n]=blur(h,1)[ix][:,ix]
    # An eye on a 256 square, and the teeth.
    y,x=np.mgrid[0:256,0:256]; d=np.hypot(x-128.5,y-129); e=np.empty((256,256,3)); e[:]=(.86,.84,.82)
    ring=lambda r,c:e.__setitem__(d<r,c)
    ring(40,(.10,.06,.04)); ring(36,(.26,.15,.08)); ring(17,(.02,.02,.02)); e[np.hypot(x-140,y-143)<6]=(.95,.95,.95)
    a[0:256,256:512]=blur(e,1); a[0:200,522:700]=(.80,.78,.72)
    return a
sb,sc=sheet(head),sheet(clean); write('Skin_Bearded',sb); write('Skin_Clean',sc)
def coloured(c,t,main,trim): return c[...,None]*(np.array(main)*(1-t[...,None])+np.array(trim)*t[...,None])
navy,white=(.10,.14,.27),(.85,.85,.85); full=np.zeros((2048,2048,3))
full[1024:,:1024]=sb; full[1024:,1024:]=coloured(top,topTrim,navy,white); full[:1024,:1024]=coloured(bottom,bottomTrim,navy,white)
full[:1024,1024:]=np.repeat(np.repeat(shoes,2,0),2,1); write('Sheet',half(full))
full[1024:,:1024]=1; full[1024:,1024:]=top[...,None]; full[:1024,:1024]=bottom[...,None]; write('Sheet_Cloth',half(full))
