"""Bake the pinned CC0 glTF assets in assets/studio/CREDITS.md. Python 3, numpy, scipy and Pillow."""
import argparse
import functools
import gzip
import io
import json
import struct
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.spatial.transform import Rotation

CHARACTERS = ("Mage", "Knight", "Rogue", "Barbarian", "Rogue_Hooded", "RobotExpressive")
FURNITURE = ("chair_A_wood", "lamp_table", "table_medium", "shelf_B_large_decorated", "cabinet_medium_decorated")


class Model:
    def __init__(self, path, captain=False):
        raw = path.read_bytes()
        if path.suffix == ".glb":
            length = struct.unpack_from("<I", raw, 12)[0]
            self.doc = json.loads(raw[20:20+length])
            self.binary = raw[28+length:]
        else:
            self.doc = json.loads(raw)
            self.binary = (path.parent/self.doc["buffers"][0]["uri"]).read_bytes()
        self.name = path.stem
        self.robot = self.name == "RobotExpressive"
        self.actor = self.name in CHARACTERS
        self.nodes = self.doc["nodes"]
        self.roots = self.doc["scenes"][self.doc.get("scene", 0)]["nodes"]
        self.bones = {n["name"]: i for i, n in enumerate(self.nodes) if "mesh" not in n}
        self.images = []
        for img in self.doc.get("images", []):
            src = io.BytesIO(self.view(img["bufferView"])) if "bufferView" in img else path.parent/img["uri"]
            self.images.append(Image.open(src).convert("RGB"))
        self.parts, self.uv, self.faces, self.colors = [], [], [], []
        offset = 0
        for i, node in enumerate(self.nodes):
            if "mesh" not in node:
                continue
            if self.actor and not self.robot:
                name = node["name"]
                if not name.startswith(self.name.split("_")[0]+"_") or any(t in name.lower() for t in ("sword","shield","axe","bow","knife")):
                    continue
            for p in self.doc["meshes"][node["mesh"]]["primitives"]:
                attr = p["attributes"]
                verts = self.access(attr["POSITION"])
                normals = self.access(attr["NORMAL"])
                weights = joints = None
                if "skin" in node:
                    weights = self.access(attr["WEIGHTS_0"])
                    weights = weights / np.maximum(weights.sum(axis=1,keepdims=True), 1e-9)
                    joints = self.access(attr["JOINTS_0"])
                self.parts.append((i, verts, normals, weights, joints))
                self.uv.append(self.access(attr["TEXCOORD_0"]) if "TEXCOORD_0" in attr else np.zeros((len(verts),2)))
                face = self.access(p["indices"]).reshape(-1,3)
                self.faces.append(face.astype(int)+offset)
                mat = self.doc["materials"][p["material"]]["pbrMetallicRoughness"]
                color = -1
                if "baseColorTexture" not in mat:
                    linear = np.array(mat.get("baseColorFactor",[1,1,1,1]))[:3]
                    rgb = np.round(255*np.where(linear<=.0031308,linear*12.92,1.055*linear**(1/2.4)-.055)).astype(int)
                    color = (rgb[0]<<16)|(rgb[1]<<8)|rgb[2]
                if captain:
                    pigment = self.doc["materials"][p["material"]]["name"]
                    if pigment=="Main":
                        color = 0xf3ecda if node["name"]=="Head" or node["name"].startswith("Shoulder") else 0x344e66
                    elif pigment=="Grey":
                        color = 0xb99b5b if node["name"] in ("Head","Torso") else 0x82939b
                    else:
                        color = 0x243544
                self.colors.extend([color]*len(face))
                offset += len(verts)
        self.faces = np.vstack(self.faces)
        self.uv = np.vstack(self.uv)
        self.anim = {a["name"]: a for a in self.doc.get("animations", [])}
        self.skins = [(s["joints"], self.access(s["inverseBindMatrices"]).reshape(-1,4,4).transpose(0,2,1)) for s in self.doc.get("skins",[])]
        self.factor = np.ones(3)
        self.shift = np.zeros(3)
        if self.actor:
            rest = self.pose("Idle",0)
            pts, _ = self.shape(rest)
            # Both rigs face +Z. Fit to the seat via the hip joint, preserving headgear and limb proportions.
            self.hip = self.bones["Hips" if self.robot else "hips"]
            scale = .38 if self.robot else .64
            self.factor[:] = scale
            self.shift = -np.array([rest[self.hip,0,3],pts[:,1].min(),rest[self.hip,2,3]])*scale
            if captain:
                self.captain_gear(rest)
        else:
            pts,_ = self.shape(self.pose(None,0))
            lo, hi = pts.min(axis=0), pts.max(axis=0)
            self.factor = 1/(hi-lo)
            self.shift = -np.array([(lo[0]+hi[0])/2,lo[1],(lo[2]+hi[2])/2])*self.factor

    def captain_gear(self, rest):
        # Construct the captain's cap and insignia in the standing coordinate system,
        # then attach them to the real animated head and torso bones in bone-local space.
        def accessory(bone, positions, faces, colors):
            node = self.bones[bone]
            m = rest[node]
            positions = np.asarray(positions)
            local = ((positions-self.shift)/self.factor-m[:3,3])@np.linalg.inv(m[:3,:3]).T
            faces = np.asarray(faces)
            raw = np.cross(positions[faces[:,1]]-positions[faces[:,0]],positions[faces[:,2]]-positions[faces[:,0]])
            normals = np.zeros_like(positions)
            for corner in range(3):
                np.add.at(normals,faces[:,corner],raw)
            normals /= np.maximum(1e-9,np.linalg.norm(normals,axis=1)[:,None])
            self.faces = np.vstack((self.faces,faces+len(self.uv)))
            self.uv = np.vstack((self.uv,np.zeros((len(local),2))))
            self.colors.extend(colors)
            self.parts.append((node,local,normals@m[:3,:3],None,None))
        steps = 40
        # Wide front visor, double brass piping, navy wool crown and an ivory top.
        rings = [(1.586,.32,.32,.01),(1.595,.451,.412,.13),(1.615,.454,.416,.13),
                 (1.630,.393,.377,.00),(1.655,.398,.381,.00),(1.684,.405,.384,.00),
                 (1.723,.452,.409,-.018),(1.787,.463,.414,-.024),(1.824,.420,.385,-.03),(1.849,.20,.19,-.025),(1.85,0,0,-.025)]
        strip_colors=[0x253443,0xaf8b50,0x304252,0xd8b573,0x283d55,0xd2ac68,0x304b61,0xf4ebcf,0xf3e9ce,0xf3e9ce]
        vertices, faces, colors = [], [], []
        for level,(height,rad_x,rad_z,visor) in enumerate(rings):
            for j in range(steps):
                angle = 2*np.pi*j/steps
                front = np.sin(angle)
                vertices.append([-.013+rad_x*np.cos(angle),height+.026*front,-.006+rad_z*front+visor*max(0,front)**2])
                if level:
                    a=(level-1)*steps+j; b=(level-1)*steps+(j+1)%steps
                    faces.extend(((a,a+steps,b+steps),(a,b+steps,b)))
                    colors.extend([strip_colors[level-1]]*2)
        accessory("Head",vertices,faces,colors)
        for bone,x,y,z,radius in [("Head",-.013,1.733,.399,.076),("Torso",.144,.889,.230,.068)]:
            points=[[x,y,z+.032]]
            for j in range(10):
                a=np.pi/2+j*np.pi/5
                r=radius if j%2==0 else radius*.51
                points.append([x+r*np.cos(a),y+r*np.sin(a),z])
            accessory(bone,points,[(0,j+1,(j+1)%10+1) for j in range(10)],
                      [0xf7d784 if i%2==0 else 0xc29a4a for i in range(10)])

    def view(self, index):
        view = self.doc["bufferViews"][index]
        pos = view.get("byteOffset",0)
        return self.binary[pos:pos+view["byteLength"]]

    @functools.lru_cache(maxsize=None)
    def access(self, index):
        a = self.doc["accessors"][index]
        types = {5120:"i1",5121:"u1",5122:"<i2",5123:"<u2",5125:"<u4",5126:"<f4"}
        t = np.dtype(types[a["componentType"]])
        n = {"SCALAR":1,"VEC2":2,"VEC3":3,"VEC4":4,"MAT4":16}[a["type"]]
        view = self.doc["bufferViews"][a["bufferView"]]
        data = np.ndarray((a["count"],n),dtype=t,buffer=self.binary,offset=view.get("byteOffset",0)+a.get("byteOffset",0),
                          strides=(view.get("byteStride",n*t.itemsize),t.itemsize))
        if a.get("normalized"):
            data = np.maximum(-1,data.astype(float)/np.iinfo(t).max)
        return data

    def pose(self, clip, fraction):
        values = {}
        if clip:
            anim = self.anim[clip]
            duration = max(self.access(s["input"])[-1,0] for s in anim["samplers"])
            for ch in anim["channels"]:
                track = ch["target"]["path"]
                if track=="weights":
                    continue
                sampler = anim["samplers"][ch["sampler"]]
                times = self.access(sampler["input"])[:,0]
                data = self.access(sampler["output"])
                t = fraction*duration
                k = max(0,min(len(times)-1,int(np.searchsorted(times,t,side="right"))-1))
                value = data[k]
                if k+1<len(times) and t>times[k]:
                    amount = (t-times[k])/(times[k+1]-times[k])
                    other = data[k+1]
                    if track=="rotation" and value@other<0:
                        other = -other
                    value = (1-amount)*value+amount*other
                values[(ch["target"]["node"],track)] = value
        world = np.zeros((len(self.nodes),4,4))
        def visit(i, parent):
            n = self.nodes[i]
            if "matrix" in n:
                m = np.array(n["matrix"]).reshape(4,4).T
            else:
                def val(prop, default):
                    return values.get((i,prop),n.get(prop,default))
                m = np.eye(4)
                m[:3,3] = val("translation",[0,0,0])
                m[:3,:3] = Rotation.from_quat(val("rotation",[0,0,0,1])).as_matrix()*val("scale",[1,1,1])
            world[i] = parent@m
            for child in n.get("children",[]):
                visit(child,world[i])
        for root in self.roots:
            visit(root,np.eye(4))
        return world

    def shape(self, world):
        pools = [world[joints]@inverse for joints,inverse in self.skins]
        positions, normals = [], []
        for i, pts, norm, weights, joints in self.parts:
            if weights is None:
                m = world[i]
                positions.append(pts@m[:3,:3].T+m[:3,3])
                normals.append(norm@np.linalg.inv(m[:3,:3]))
            else:
                mats = np.einsum("vw,vwij->vij",weights,pools[self.nodes[i]["skin"]][joints])[:,:3]
                positions.append(np.einsum("vij,vj->vi",mats[:,:,:3],pts)+mats[:,:,3])
                normals.append(np.einsum("vij,vj->vi",mats[:,:,:3],norm))
        normals = np.vstack(normals)
        return np.vstack(positions), normals/np.maximum(1e-10,np.linalg.norm(normals,axis=1)[:,None])

    def rotate(self, world, bone, start, end):
        a, b = start/np.linalg.norm(start), end/np.linalg.norm(end)
        cross = np.cross(a,b)
        length = np.linalg.norm(cross)
        if length < .00001:
            return
        mat = Rotation.from_rotvec(cross*np.arctan2(length,a@b)/length).as_matrix()
        center = world[bone,:3,3].copy()
        transform = np.eye(4)
        transform[:3,:3], transform[:3,3] = mat, center-mat@center
        stack = [bone]
        while stack:
            i = stack.pop()
            world[i] = transform@world[i]
            stack.extend(self.nodes[i].get("children",[]))

    def reach(self, world, side, target, offset):
        suffix = (".L" if side==1 else ".R") if self.robot else (".l" if side==1 else ".r")
        names = ("UpperArm","LowerArm","Palm2") if self.robot else ("upperarm","lowerarm","wrist")
        upper,lower,hand = (self.bones[n+suffix] for n in names)
        s,e,h = (world[j,:3,3].copy() for j in (upper,lower,hand))
        dest = (np.array(target)-offset)/self.factor
        v = dest-s
        a,b = np.linalg.norm(e-s),np.linalg.norm(h-e)
        d = max(abs(a-b)+1e-6,min(a+b-1e-6,np.linalg.norm(v)))
        axis = v/np.linalg.norm(v)
        pole = np.array([side*.70,-.85,-.32])
        pole -= axis*(axis@pole)
        proj = (a*a-b*b+d*d)/(2*d)
        elbow = s+axis*proj+pole*np.sqrt(max(0,a*a-proj*proj))/np.linalg.norm(pole)
        self.rotate(world,upper,e-s,elbow-s)
        e,h = (world[j,:3,3].copy() for j in (lower,hand))
        self.rotate(world,lower,h-e,s+axis*d-e)

    def frame(self, action, t):
        if not self.actor:
            pts, normals = self.shape(self.pose(None,0))
            return pts*self.factor+self.shift,normals
        robot = self.robot
        seated = action not in ("stand","walk","carry","file","rise")
        if seated:
            clip, fraction = ("Sitting",1) if robot else ("Sit_Chair_Idle",t)
        elif action=="rise":
            clip, fraction = ("Standing",t) if robot else ("Sit_Chair_StandUp",t)
        elif action in ("walk","carry"):
            clip, fraction = ("Walking" if robot else "Walking_A"),t
        else:
            clip, fraction = "Idle",t
        world = self.pose(clip,fraction)
        shift = self.shift.copy()
        hip = world[self.hip,:3,3]*self.factor+shift
        if seated or action=="rise":
            # Authored sit animations move backwards to a chair. Anchor the pelvis over our movable seat.
            blend = 1 if seated else 1-t*t*(3-2*t)
            shift[2] -= hip[2]*blend
            shift[1] += (.56-hip[1])*blend
        pulse = np.sin(2*np.pi*t)
        for side in (1,-1):
            target = None
            if action=="type":
                target = [side*.17,.807+side*.024*pulse,.40+side*.018]
            elif action in ("think","error") and side==1:
                target = [.12,hip[1]+(shift[1]-self.shift[1])+(.63 if action=="error" else .50),.20]
            elif action=="talk" and side==1:
                target = [.46+.04*pulse,1.09+.10*pulse,.29]
            elif action in ("read","pause"):
                target = [side*.17 if action=="read" else -side*.10,.98+.012*pulse,.33 if action=="read" else .22]
            elif action=="done" and side==1:
                target = [.41,1.19+.035*pulse,.24]
            elif action in ("carry","file"):
                if side==-1:
                    target = [-.14,1.01-.24*t if action=="file" else 1.01,.28+.27*t if action=="file" else .28]
                elif action=="file":
                    target = [.18,.77,.55]
            if target is not None:
                self.reach(world,side,target,shift)
        pts,normals = self.shape(world)
        return pts*self.factor+shift,normals


def write(path, source):
    model = Model(source, captain=path.stem=="StudioCaptain")
    clips = {"sit":4,"type":6,"think":4,"read":4,"talk":6,"pause":1,"error":1,"done":4,
             "stand":4,"walk":12,"carry":12,"rise":8,"file":5} if model.actor else {"still":1}
    tex = io.BytesIO()
    if model.images:
        model.images[0].resize((256,256),Image.Resampling.BOX).save(tex,format="PNG")
    def ints(*values):
        return struct.pack("<"+"i"*len(values),*values)
    buf = io.BytesIO()
    buf.write(b"QSM1"+ints(len(model.uv),len(model.faces),len(tex.getvalue())))
    buf.write(tex.getvalue())
    buf.write((np.clip(model.uv,0,1)*65535).round().astype("<u2").tobytes())
    buf.write(model.faces.astype("<u2").tobytes())
    buf.write(np.array(model.colors,dtype="<i4").tobytes())
    buf.write(ints(len(clips)))
    for name,count in clips.items():
        frames = bytearray()
        for i in range(count):
            t = i/(count-1 if name in ("rise","file") else count)
            pts, normals = model.frame(name,t)
            scaled = (pts*8000).round()
            assert np.all(np.abs(scaled)<32767), (source,name,pts.min(axis=0),pts.max(axis=0))
            frames.extend(scaled.astype("<i2").tobytes())
            frames.extend((np.clip(normals,-1,1)*120).round().astype("i1").tobytes())
        compressed = gzip.compress(bytes(frames),compresslevel=7,mtime=0)
        key = name.encode("ascii")
        buf.write(bytes([len(key)])+key+ints(count,len(compressed))+compressed)
    path.write_bytes(buf.getvalue())
    print(source.stem,len(model.uv),"vertices",len(model.faces),"triangles",path.stat().st_size,"bytes",flush=True)
    model.access.cache_clear()


if __name__=="__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source",type=Path)
    parser.add_argument("output",type=Path)
    parser.add_argument("--only",nargs="+",choices=CHARACTERS+FURNITURE+("StudioCaptain",))
    args = parser.parse_args()
    args.output.mkdir(parents=True,exist_ok=True)
    for name in args.only or CHARACTERS+FURNITURE+("StudioCaptain",):
        original = "RobotExpressive" if name=="StudioCaptain" else name
        write(args.output/(name+".studio"),args.source/(original+(".glb" if original in CHARACTERS else ".gltf")))
