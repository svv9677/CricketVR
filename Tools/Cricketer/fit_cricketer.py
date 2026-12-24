"""Fits the downloaded cricketer (Docs/Cricketer.md) onto David's skeleton, in David's own bind pose, so that every
animation, pad, glove and helmet made for David fits him. Writes Assets/Art/Cricketer/Cricketer.bytes, which
CricketerModel.cs puts in place of David's own meshes as David.fbx is imported.

  Blender -b -P Tools/Cricketer/fit_cricketer.py -- <folder with the unzipped download>
"""
import bpy, os, struct, sys
from mathutils import Vector, Matrix
S=sys.argv[sys.argv.index('--')+1]+'/'
ROOT=os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
bpy.ops.wm.read_factory_settings(use_empty=True)
def load(f):
    before=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=f); return [o for o in bpy.data.objects if o not in before]
A=load(S+'source/Kohli.fbx'); D=load(ROOT+'/Assets/Resources/Models/David.fbx')
arm=lambda L:next(o for o in L if o.type=='ARMATURE')
def joints(a): return {b.name.split(':')[-1]:a.matrix_world@b.head_local for b in a.data.bones},{b.name.split(':')[-1]:(b.parent.name.split(':')[-1] if b.parent else None) for b in a.data.bones}
ja,pa=joints(arm(A)); jd,pd=joints(arm(D))
GIRTH=0.95
aim={'Hips':'Spine','Spine':'Spine1','Spine1':'Spine2','Spine2':'Neck','Neck':'Head','Head':'HeadTop_End'}
for s in('Left','Right'):
    aim.update({s+'Shoulder':s+'Arm',s+'Arm':s+'ForeArm',s+'ForeArm':s+'Hand',s+'Hand':s+'HandMiddle1',s+'UpLeg':s+'Leg',s+'Leg':s+'Foot',s+'Foot':s+'ToeBase',s+'ToeBase':s+'Toe_End'})
    for f in('Thumb','Index','Middle','Ring','Pinky'):
        for i in(1,2,3): aim[f'{s}Hand{f}{i}']=f'{s}Hand{f}{i+1}'
def frame(y,x):
    y=y.normalized(); z=x.cross(y).normalized(); return Matrix((y.cross(z),y,z)).transposed()
M={}; R={}
def solve(b):
    if b in M: return
    p=pa.get(b)
    if p: solve(p)
    Rp=R[p] if p else Matrix.Identity(3)
    t=aim.get(b)
    if t is None or b not in jd: M[b]=M[p]; R[b]=Rp; return
    da,dd=ja[t]-ja[b],jd[t]-jd[b]
    if b.endswith('Hand'):
        s=b
        Rb=frame(dd,jd[s+'Pinky1']-jd[s+'Index1'])@frame(da,ja[s+'Pinky1']-ja[s+'Index1']).transposed()
    elif b in('Hips','Spine','Spine1','Spine2','Neck','Head'): Rb=frame(dd,Vector((1,0,0)))@frame(da,Vector((1,0,0))).transposed()
    elif 'Foot' in b or 'Toe' in b:      # flat on the ground: turned only, not tipped
        Rb=Vector((da.x,da.y,0)).rotation_difference(Vector((dd.x,dd.y,0))).to_matrix()
    else: Rb=(Rp@da).rotation_difference(dd).to_matrix()@Rp
    k=dd.length/da.length; g=GIRTH
    if b=='Head': k=g=0.97
    if 'Foot' in b or 'Toe' in b: k=g
    d=da.normalized(); St=Matrix([[g*(i==j)+(k-g)*d[i]*d[j] for j in range(3)] for i in range(3)])
    R[b]=Rb; M[b]=Matrix.Translation(jd[b])@(Rb@St).to_4x4()@Matrix.Translation(-ja[b])
for b in ja: solve(b)
def loose(p,side):
    # The trouser legs: fuller below the knee, and down to the shoes.
    t=min(1,max(0,(0.55-p.z)/0.38)); k,f=ja[side+'Leg'],ja[side+'Foot']
    a=k+(f-k)*((k.z-p.z)/(k.z-f.z))
    return Vector((a.x+(p.x-a.x)*(1+.2*t),a.y+(p.y-a.y)*(1+.2*t),p.z-.055*t))
def part(o,drop=None,legs=False):
    me=o.data; mw=o.matrix_world; gn=[g.name for g in o.vertex_groups]; me.calc_loop_triangles()
    P=[];W=[]
    for v in me.vertices:
        w=[(gn[g.group],g.weight) for g in v.groups if g.weight>1e-3]
        w=sorted(w,key=lambda x:-x[1])[:4]; t=sum(x[1] for x in w) or 1
        w=[(b,x/t) for b,x in w] or [('Head',1.0)]
        p=mw@v.co
        if legs: p=loose(p,'Left' if p.x>0 else 'Right')
        q=Vector((0,0,0))
        for b,x in w: q+=x*(M[b]@p)
        ww={}
        for b,x in w:
            while b not in jd: b=pa[b]
            ww[b]=ww.get(b,0)+x
        P.append(q); W.append(ww)
    T=[]; uv=me.uv_layers[0].data
    for t in me.loop_triangles:
        if drop and all(drop(max(W[i],key=W[i].get)) and (mw@me.vertices[i].co).z>.3 for i in t.vertices): continue
        T.append([(i,tuple(round(c,5) for c in uv[l].uv)) for i,l in zip(t.vertices,t.loops)])
    return P,W,T
low=lambda b:any(k in b for k in('Leg','Foot','Toe','Hips','Spine'))
def get(L,n): return next(o for o in L if o.name.startswith(n))
parts={'head':part(get(A,'Wolf3D_Head')),'arms':part(get(A,'Wolf3D_Body'),low),'eyeL':part(get(A,'EyeLeft')),'eyeR':part(get(A,'EyeRight')),'teeth':part(get(A,'Wolf3D_Teeth')),
 'top':part(get(A,'Wolf3D_Outfit_Top')),'bottom':part(get(A,'Wolf3D_Outfit_Bottom'),None,True),'shoes':part(get(A,'Wolf3D_Outfit_Footwear')),'hair':part(get(A,'Wolf3D_Hair'))}
# The eyes a little further in: the lids are few triangles, and from a distance the whites came through them.
for e in('eyeL','eyeR'):
    P,W,T=parts[e]; parts[e]=([p+Vector((0,.0025,0)) for p in P],W,T)
# Where each piece's picture is on the one sheet (x, y, size, from the bottom left): paint_cricketer.py lays it out.
SHEET={'top':(.5,.5,.5),'bottom':(0,0,.5),'shoes':(.5,0,.5),'head':(0,.625,.375),'arms':(.02,.52,.06),'eyeL':(.125,.5,.125),'eyeR':(.125,.5,.125),'teeth':(.27,.52,.06),'hair':(.395,.52,.06)}
MESHES={'Ch28_Body':['head','arms','eyeL','eyeR','teeth'],'Ch28_Hoody':['top'],'Ch28_Pants':['bottom'],'Ch28_Sneakers':['shoes'],'Ch28_Hair':['hair']}
def text(f,t): b=t.encode(); f.write(struct.pack('<i',len(b))+b)
with open(ROOT+'/Assets/Art/Cricketer/Cricketer.bytes','wb') as f:
    f.write(struct.pack('<i',len(MESHES)))
    for name,pieces in MESHES.items():
        V=[];N=[];U=[];BW=[];I=[];bones=[]
        for n in pieces:
            P,W,T=parts[n]
            # One normal for all the vertices at a place, so the seams do not show.
            key=lambda i:tuple(round(c,4) for c in P[i]); nm={}
            for t in T:
                a,b,c=(P[i] for i,_ in t); fn=(b-a).cross(c-a)
                for i,_ in t: nm[key(i)]=nm.get(key(i),Vector((0,0,0)))+fn
            sx,sy,ss=SHEET[n]; at={}
            for t in T:
                for i,c in t:
                    if (i,c) not in at:
                        at[(i,c)]=len(V); V.append(P[i]); N.append(nm[key(i)].normalized()); U.append((sx+c[0]*ss,sy+c[1]*ss))
                        w=sorted(W[i].items(),key=lambda x:-x[1])[:4]
                        for b,_ in w:
                            if b not in bones: bones.append(b)
                        BW.append([(bones.index(b),x) for b,x in w]+[(0,0.0)]*(4-len(w)))
                I+=[at[t[0]],at[t[2]],at[t[1]]]      # Unity's x is the other way, so the triangles turn round
        text(f,name); f.write(struct.pack('<i',len(bones)))
        for b in bones: text(f,b)
        f.write(struct.pack('<ii',len(V),len(I)))
        for p,n,u,w in zip(V,N,U,BW):
            f.write(struct.pack('<8f',-p.x,p.z,-p.y,-n.x,n.z,-n.y,*u)+struct.pack('<4i4f',*[x[0] for x in w],*[x[1] for x in w]))
        f.write(struct.pack('<%di'%len(I),*I)); print(name,len(V),len(I)//3,len(bones),'bones')
# which way the pupil is on an eye's picture: its foremost point
P,_,T=parts['eyeL']; uv={i:c for t in T for i,c in t}; print('pupil',uv[min(uv,key=lambda i:P[i].y)])
if '--preview' not in sys.argv: sys.exit()
# preview, beside David
def show(n,P,T,x,col,img=None):
    me=bpy.data.meshes.new(n); me.from_pydata([tuple(p) for p in P],[],[[i for i,_ in t] for t in T]); u=me.uv_layers.new()
    for k,t in enumerate(T):
        for j,(_,c) in enumerate(t): u.data[k*3+j].uv=c
    me.shade_smooth(); o=bpy.data.objects.new(n,me); o.location.x=x; bpy.context.scene.collection.objects.link(o)
    m=bpy.data.materials.new(n); m.use_nodes=True; bs=next(k for k in m.node_tree.nodes if k.type=='BSDF_PRINCIPLED'); m.diffuse_color=col; bs.inputs['Base Color'].default_value=col; bs.inputs['Roughness'].default_value=.8
    if img:
        t=m.node_tree.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(S+img); m.node_tree.links.new(t.outputs[0],bs.inputs['Base Color'])
    me.materials.append(m)
Tt='textures/outfit-m-indiancricket-01-v2-'
skin=(.55,.27,.17,1)
for n,c,i in(('head',skin,'textures/baseColor.001.jpg'),('arms',skin,None),('eyeL',(.8,.8,.8,1),None),('eyeR',(.8,.8,.8,1),None),('teeth',(.8,.8,.8,1),None),('top',skin,Tt+'top-D.jpg'),('bottom',skin,Tt+'bottom-D.jpg'),('shoes',skin,Tt+'footwear-D.jpg'),('hair',(.02,.015,.01,1),None)):
    show('n_'+n,parts[n][0],parts[n][2],0,c,i)
for o in A: o.hide_render=True
for o in D:
    if o.type=='ARMATURE': o.location.x=1.7
sc=bpy.context.scene; cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam
sun=bpy.data.objects.new('s',bpy.data.lights.new('s','SUN')); sun.data.energy=3.5; sun.rotation_euler=(.9,.2,.5); sc.collection.objects.link(sun)
w=bpy.data.worlds.new('w'); w.use_nodes=True; w.node_tree.nodes[0].inputs[0].default_value=(.6,.7,.8,1); sc.world=w; sc.view_settings.view_transform='Standard'
sc.render.engine='BLENDER_EEVEE_NEXT'; sc.eevee.taa_render_samples=16
def shot(f,loc,at,lens,rx=1000,ry=800):
    cam.location=loc; cam.rotation_euler=(Vector(at)-Vector(loc)).to_track_quat('-Z','Y').to_euler(); cam.data.lens=lens; sc.render.resolution_x=rx; sc.render.resolution_y=ry; sc.render.filepath=S+f; bpy.ops.render.render(write_still=True)
shot('p1.png',(.85,-5,1.2),(.85,0,.95),50,1400,800); shot('p2.png',(.7,-2.6,1.5),(0,0,1.2),50,700,800); shot('p3.png',(0.1,-.8,1.68),(0,0,1.62),50,700,800); shot('p4.png',(-1,2.8,1.4),(0,0,1),40,700,800)
