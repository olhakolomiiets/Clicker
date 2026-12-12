# Island Final -> FBX (Unity). Run inside Blender with Final .blend open.
# export(): triangulates temporary copies exactly as Blender displays (loop_triangles), exports with the series
# profile, then reverts the file (the .blend on disk is never modified by export).
import bpy, json, os, pickle
import numpy as np

F = r"C:\BlenderProjects\NewIslandSteamPunk\Final_Unity"
BLEND = os.path.join(F, "PurpleCanyonPlateauIsland_Final.blend")
FBX = os.path.join(F, "PurpleCanyonPlateauIsland_Final.fbx")
MESHES = ("Ground", "Rocks", "Bottom", "Mountain")
ROOT = "PurpleCanyonPlateauIsland"


def reference():
    ref = {}
    for n in MESHES:
        o = bpy.data.objects[n]; me = o.data; me.calc_loop_triangles(); W = o.matrix_world
        LT = me.loop_triangles
        uvl = me.uv_layers[0].data; ca = me.color_attributes["Col"]
        ref[n] = dict(
            P=np.array([[tuple(W @ me.vertices[i].co) for i in t.vertices] for t in LT]),
            UV=np.array([[tuple(uvl[l].uv) for l in t.loops] for t in LT]),
            COL=np.array([[tuple(ca.data[l].color) for l in t.loops] for t in LT]),
            N=np.array([tuple((W.to_3x3() @ t.normal).normalized()) for t in LT]),
            mats=[m.name for m in me.materials])
    pickle.dump(ref, open(os.path.join(F, "Work", "ref.pkl"), "wb"))
    return ref


def tri_copy(o):
    me = o.data; me.calc_loop_triangles(); LT = me.loop_triangles
    base = o.name; me.name = base + "_src"
    nm = bpy.data.meshes.new(base)
    nm.from_pydata([tuple(v.co) for v in me.vertices], [], [tuple(t.vertices) for t in LT])
    loops = [l for t in LT for l in t.loops]
    uv = nm.uv_layers.new(name=me.uv_layers[0].name); src = me.uv_layers[0].data
    uv.data.foreach_set("uv", np.array([tuple(src[l].uv) for l in loops]).ravel())
    ca = me.color_attributes["Col"]; nc = nm.color_attributes.new("Col", ca.data_type, ca.domain)
    nc.data.foreach_set("color", np.array([tuple(ca.data[l].color) for l in loops]).ravel())
    nm.polygons.foreach_set("material_index", [me.polygons[t.polygon_index].material_index for t in LT])
    a = nm.attributes.new("sharp_face", "BOOLEAN", "FACE")
    sf = me.attributes.get("sharp_face")
    a.data.foreach_set("value", [bool(sf.data[t.polygon_index].value) if sf else False for t in LT])
    for m in me.materials: nm.materials.append(m)
    nm.update(); o.data = nm


def export():
    for n in MESHES: tri_copy(bpy.data.objects[n])
    kw = json.load(open(os.path.join(F, "Work", "fbx_kw.json"))); kw["object_types"] = set(kw["object_types"])
    for o in bpy.context.view_layer.objects: o.select_set(o.name in MESHES + (ROOT,))
    bpy.context.view_layer.objects.active = bpy.data.objects[ROOT]
    bpy.ops.export_scene.fbx(filepath=FBX, **kw)
    return kw


def verify(ref):
    """Call in an EMPTY file after importing FBX with colors_type='LINEAR'."""
    out = {}
    for n, r in ref.items():
        o = bpy.data.objects[n]; me = o.data; W = o.matrix_world
        P = np.array([[tuple(W @ me.vertices[i].co) for i in p.vertices] for p in me.polygons])
        uvl = me.uv_layers[0].data; ca = me.color_attributes[0]
        UV = np.array([[tuple(uvl[l].uv) for l in p.loop_indices] for p in me.polygons])
        C = np.array([[tuple(ca.data[l].color) for l in p.loop_indices] for p in me.polygons])
        cn = np.array([tuple(c.vector) for c in me.corner_normals])
        from mathutils import Vector
        N = [[(W.to_3x3() @ Vector(cn[l])).normalized() for l in p.loop_indices] for p in me.polygons]
        A = r["P"]
        from mathutils.kdtree import KDTree
        kd = KDTree(len(P))
        for i, t in enumerate(P): kd.insert(t.mean(0), i)
        kd.balance(); used = set(); dP = dU = dC = 0.0; nmin = 1.0; miss = []
        for i, t in enumerate(A):
            h = [x for x in kd.find_range(t.mean(0), 1e-7) if x[1] not in used]
            h = [x for x in h if np.dot(np.cross(P[x[1]][1]-P[x[1]][0], P[x[1]][2]-P[x[1]][0]), r["N"][i]) > 0] or h
            if not h: miss.append(i); continue
            j = h[0][1]; used.add(j)
            s = min(range(3), key=lambda s: np.abs(np.roll(P[j], s, 0) - A[i]).max())
            dP = max(dP, np.abs(np.roll(P[j], s, 0) - A[i]).max())
            dU = max(dU, np.abs(np.roll(UV[j], s, 0) - r["UV"][i]).max())
            dC = max(dC, np.abs(np.roll(C[j], s, 0) - r["COL"][i]).max())
            nmin = min(nmin, min(float(np.dot(tuple(x), r["N"][i])) for x in N[j]))
        out[n] = dict(tris_blend=len(A), tris_fbx=len(P), unmatched=len(miss), max_pos=float(dP), max_uv=float(dU),
                      max_col=round(float(dC), 4), normal_min_dot=round(nmin, 5),
                      mats=[m.name for m in me.materials], parent=o.parent.name if o.parent else None,
                      loc=[round(x, 6) for x in o.location], rot=[round(x, 6) for x in o.rotation_euler],
                      scale=[round(x, 6) for x in o.scale], uv=me.uv_layers[0].name)
    root = bpy.data.objects[ROOT]
    out[ROOT] = dict(type=root.type, loc=list(root.location), rot=list(root.rotation_euler), scale=list(root.scale))
    out["objects"] = sorted((o.name, o.type) for o in bpy.data.objects)
    return out
