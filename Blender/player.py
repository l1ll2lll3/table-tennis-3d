"""Builds the player (skin, clothes, skeleton), and bakes the movements of strokes.py so that they can be looked at in Blender.
The game reads the same movements from Strokes.txt and bends the same skeleton with the same sums (Figure.cs).
blender -b --factory-startup -P Blender/player.py -- Assets/Art [OUT.blend]   writes Player.fbx, PlayerLeft.fbx (left-handed, Chinese penhold) and both lists of movements there
Places are written the way the game has them: x = the player's own right, y = up, z = toward the net, metres, seconds from contact."""
import bpy, math, sys
from mathutils import Vector as Vec, Matrix

def V(x, y, z): return Vec((x, y, z))
def B(v): return Vec((-v[0], -v[2], v[1]))            # the game's axes to Blender's
rad = math.radians
def frame(y, hint):
    """Axes of a bone: y along it, z as near to hint as can be."""
    y = y.normalized(); z = (hint - y * hint.dot(y)).normalized(); x = y.cross(z)
    return Matrix((x, y, z)).transposed()
def turned(yaw, lean=0, tilt=0):
    """up and forward of a body part: turned to its right, leaning forward, tilted to its right."""
    y, l, t = rad(yaw), rad(lean), rad(tilt)
    fwd = V(math.sin(y), 0, math.cos(y)); right = V(math.cos(y), 0, -math.sin(y))
    up = V(0, 1, 0) * math.cos(l) + fwd * math.sin(l)
    f = fwd * math.cos(l) - V(0, 1, 0) * math.sin(l)
    return (up * math.cos(t) + right * math.sin(t)).normalized(), f, (right * math.cos(t) - up * math.sin(t)).normalized()

UPPER, FORE, THIGH, SHIN, ANKLE, GRIP = .29, .26, .44, .42, .08, .155
PEN = math.radians(55)                                   # penhold: how far the blade hangs down from the line of the hand
HIP, WAIST, CHEST, TOP = .94, .17, .36, .50               # heights: of the hips, then above them

# ---------------------------------------------------------------- shapes
def loft(rings, n=28):
    """rings: (centre, half width, half depth, across, depthwise)"""
    vs, fs = [], []
    for c, a, b, u, w in rings:
        for i in range(n):
            t = 2 * math.pi * i / n
            vs.append(B(c + u * (a * math.cos(t)) + w * (b * math.sin(t))))
    for r in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            fs.append((r * n + i, r * n + j, (r + 1) * n + j, (r + 1) * n + i))
    fs.append(tuple(range(n))[::-1]); fs.append(tuple((len(rings) - 1) * n + i for i in range(n)))
    return vs, fs
def tube(a, b, radii, hint=V(0, 0, 1)):
    """radii: (how far along, half width, half depth, shift toward hint)"""
    d = (b - a).normalized(); w = (hint - d * hint.dot(d)).normalized(); u = d.cross(w); L = (b - a).length
    return loft([(a + d * (L * t) + w * s, x, z, u, w) for t, x, z, s in radii])
def ball(c, r):
    N = 12
    return loft([(c + V(0, -math.cos(math.pi * i / N) * r[1], 0), max(.0008, math.sin(math.pi * i / N)) * r[0], max(.0008, math.sin(math.pi * i / N)) * r[2], V(1, 0, 0), V(0, 0, 1)) for i in range(N + 1)], 24)
def finger(path, r):
    out = []
    for i in range(len(path) - 1):
        out.append(tube(path[i], path[i + 1], [(-.12, r * .6, r * .6, 0), (0, r, r, 0), (1, r * .93, r * .93, 0), (1.12, r * .55, r * .55, 0)]))
    return out

def solid(name, parts, mat, voxel, smooth=6, faces=None):
    vs, fs = [], []
    for v, f in parts:
        k = len(vs); vs += v; fs += [tuple(i + k for i in p) for p in f]
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); me.update()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    for x in bpy.context.selected_objects: x.select_set(False)
    o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
    if voxel:
        m = o.modifiers.new('r', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = voxel
        bpy.ops.object.modifier_apply(modifier='r')
        if smooth:
            m = o.modifiers.new('s', 'CORRECTIVE_SMOOTH' if False else 'SMOOTH'); m.factor = .5; m.iterations = smooth
            bpy.ops.object.modifier_apply(modifier='s')
        if faces and len(o.data.polygons) > faces:
            m = o.modifiers.new('d', 'DECIMATE'); m.ratio = faces / (2 * len(o.data.polygons))
            bpy.ops.object.modifier_apply(modifier='d')
    o.data.materials.append(mat)
    for p in o.data.polygons: p.use_smooth = True
    return o
def paint(name, rgb, rough):
    m = bpy.data.materials.new(name); m.use_nodes = True
    s = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    s.inputs['Base Color'].default_value = (*rgb, 1); s.inputs['Roughness'].default_value = rough
    m.diffuse_color = (*rgb, 1)
    return m

# ---------------------------------------------------------------- at rest: arms out and down, feet under the hips
X, Y, Z = V(1, 0, 0), V(0, 1, 0), V(0, 0, 1)
REST = {}
def rest():
    r = REST
    hip = V(0, HIP, 0)
    r['Hips'] = (hip, hip + Y * .10, Z); r['Spine'] = (hip + Y * .10, hip + Y * .28, Z); r['Chest'] = (hip + Y * .28, hip + Y * (TOP - .03), Z)
    r['Neck'] = (hip + Y * (TOP - .03), hip + Y * (TOP + .045), Z); r['Head'] = (hip + Y * (TOP + .045), hip + Y * (TOP + .265), Z)
    for n, s in (('R', 1), ('L', -1)):
        sh = hip + V(s * .185, .415, 0); d = V(s * .72, -.69, 0).normalized(); e = sh + d * UPPER; w = e + d * FORE; m = e + d * (FORE * .5)
        r['Collar' + n] = (hip + V(s * .03, .43, .02), sh, Z)
        r['Upper' + n] = (sh, e, Z); r['Fore' + n] = (e, m, Z); r['Wrist' + n] = (m, w, Z); r['Hand' + n] = (w, w + d * .09, Z)
        h = hip + V(s * .095, -.03, 0); k = V(s * .105, .08 + SHIN, .012); a = V(s * .11, ANKLE, 0)
        r['Thigh' + n] = (h, k, Z); r['Shin' + n] = (k, a, Z); r['Foot' + n] = (a, V(s * .11, .025, .135), Y); r['Toe' + n] = (V(s * .11, .025, .135), V(s * .11, .025, .205), Y)
rest()
PARENT = {'Spine': 'Hips', 'Chest': 'Spine', 'Neck': 'Chest', 'Head': 'Neck'}
for n in 'RL':
    PARENT.update({'Collar' + n: 'Chest', 'Upper' + n: 'Collar' + n, 'Fore' + n: 'Upper' + n, 'Wrist' + n: 'Fore' + n, 'Hand' + n: 'Wrist' + n,
                   'Thigh' + n: 'Hips', 'Shin' + n: 'Thigh' + n, 'Foot' + n: 'Shin' + n, 'Toe' + n: 'Foot' + n})

def body(pen=False):
    skin, cloth, trim = paint('Skin', (.62, .36, .24), .55), paint('Shirt', (.62, .03, .03), .7), paint('Trim', (.85, .85, .85), .6)
    short, hair, shoe, sole, dark = paint('Shorts', (.018, .02, .03), .75), paint('Hair', (.012, .010, .010), .5), paint('Shoe', (.8, .8, .82), .45), paint('Sole', (.5, .05, .05), .6), paint('Eye', (.01, .01, .012), .3)
    hip = V(0, HIP, 0); parts = []
    def rings(rows, at=hip): return loft([(at + V(0, y, z), a, b, X, Z) for y, a, b, z in rows], 36)
    # head and neck
    hd = hip + Y * (TOP + .045)
    flesh = [rings([(.44, .080, .068, -.014), (.48, .068, .062, -.010), (.515, .061, .060, -.005), (.56, .059, .061, .003), (.595, .052, .056, .006)]),
             loft([(hd + V(0, y, z), a, b, X, Z) for y, a, b, z in ((-.030, .018, .016, .066), (-.024, .034, .036, .050), (-.006, .048, .058, .030), (.020, .059, .072, .018), (.055, .067, .084, .008),
                   (.090, .071, .091, .002), (.125, .072, .094, -.002), (.160, .067, .088, -.006), (.190, .050, .066, -.009), (.208, .024, .032, -.010))], 36),
             tube(hd + V(0, .096, .088), hd + V(0, .050, .104), [(-.1, .005, .005, 0), (.1, .0075, .009, 0), (.75, .012, .013, 0), (1.1, .009, .008, 0)])]
    for s in (1, -1): flesh.append(ball(hd + V(s * .071, .070, -.006), (.010, .030, .019)))
    flesh.append(ball(hd + V(0, .016, .088), (.021, .010, .011)))
    # arms
    for n, s in (('R', 1), ('L', -1)):
        sh, el = REST['Upper' + n][:2]; wr = REST['Wrist' + n][1]; d = (wr - el).normalized(); out = d.cross(Z) * s
        flesh.append(tube(sh, el, [(-.15, .030, .030, 0), (0, .052, .054, 0), (.25, .049, .053, .002), (.5, .043, .050, .005), (.75, .038, .043, .003), (1, .036, .037, 0), (1.06, .024, .026, 0)]))
        flesh.append(tube(el, wr, [(-.10, .026, .026, 0), (0, .037, .036, 0), (.18, .043, .040, .002), (.38, .041, .037, .002), (.65, .032, .028, 0), (.88, .027, .021, 0), (1, .027, .019, 0), (1.06, .024, .016, 0)]))
        flesh.append(tube(wr, wr + d * .088, [(-.1, .020, .014, 0), (.1, .027, .016, 0), (.5, .038, .016, 0), (.9, .040, .013, 0), (1.06, .032, .009, 0)]))
        side = d.cross(Z).normalized()                                    # across the palm; the thumb is on the front edge
        for i in range(4):
            k = wr + d * (.086 - abs(i - 1.4) * .004) + side * ((i - 1.5) * .0195); L = (.030, .034, .032, .025)[i]
            if n == 'R' and pen:   # the forefinger over the front of the blade, the others curled against its back
                T = side if side.y > 0 else -side; j = i if side.y < 0 else 3 - i          # j: 0 = forefinger
                if j == 0: path = [k, k + d * .020 + T * .014 + Z * .008, k + d * .022 + T * .024 + Z * .028, k + d * .010 + T * .025 + Z * .046]
                else:
                    o = .024 - (k - wr).dot(T); path = [k, k + d * L * .9 + Z * .012, k + d * L * 1.0 + Z * .038 + T * (o * .6), k + d * L * .75 + Z * .060 + T * o]
            elif n == 'R':   # closed round the handle
                p1 = k + d * L * .8 + Z * .020; p2 = p1 - d * .012 + Z * .020; path = [k, p1, p2, p2 - d * .020 - Z * .002]
            else: path = [k, k + d * L + Z * .004, k + d * L * 1.8 + Z * .013, k + d * L * 2.4 + Z * .025]
            flesh += finger(path, .0088)
        t = wr + d * .022 + side * (.030 if side.y > 0 else -.030)
        up = side if side.y > 0 else -side
        if n == 'R' and pen: flesh += finger([t, t + d * .012 + up * .022 + Z * .014, t + d * .026 + up * .021 + Z * .036], .0105); continue
        flesh += finger([t, t + d * .030 + up * .020 + Z * .008, t + d * .058 + up * (.016 if n == 'R' else .030) + Z * .016], .0105)
    # legs
    for n, s in (('R', 1), ('L', -1)):
        h, k = REST['Thigh' + n][:2]; a = REST['Shin' + n][1]
        flesh.append(tube(h, k, [(.0, .080, .090, 0), (.25, .080, .088, .004), (.5, .070, .077, .006), (.75, .058, .062, .004), (.92, .053, .056, .003), (1, .051, .055, .003), (1.06, .040, .044, 0)]))
        flesh.append(tube(k, a, [(-.08, .038, .042, 0), (0, .050, .053, 0), (.12, .050, .052, -.006), (.30, .055, .058, -.017), (.5, .047, .049, -.014), (.72, .034, .037, -.006), (.92, .030, .034, -.002), (1.06, .030, .034, 0)]))
    o = solid('Flesh', flesh, skin, .0055, 3, 9000)
    # what the clothes cover is taken away, so that it can never show through them
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data); gone = []
    for v in bm.verts:
        for n in 'RL':
            for a, b, upto, r in ((*REST['Upper' + n][:2], .56, .11), (*REST['Thigh' + n][:2], .52, .12)):
                a, b = B(a), B(b); d = b - a; t = (v.co - a).dot(d) / d.dot(d)
                if t < upto and (v.co - a - d * t).length < r and v.co.z < HIP + (.53 if abs(v.co.x) > .09 else .46) and v not in gone: gone.append(v)
    bmesh.ops.delete(bm, geom=gone, context='VERTS'); bm.to_mesh(o.data); bm.free(); parts.append(o)
    # hair: a cap over the skull, short at the sides
    parts.append(solid('Hair', [loft([(hd + V(0, y, z), a, b, X, Z) for y, a, b, z in ((.020, .040, .018, -.064), (.050, .066, .042, -.050), (.080, .0745, .056, -.040), (.105, .0760, .064, -.034), (.135, .0770, .088, -.012), (.160, .075, .098, -.004), (.190, .061, .082, -.007), (.214, .038, .050, -.010), (.224, .012, .016, -.012))], 36)], hair, .0055, 2, 900))
    for s in (1, -1):
        parts.append(solid('Eye', [ball(hd + V(s * .027, .082, .0835), (.0105, .0060, .0060))], dark, 0))
        parts.append(solid('Brow', [tube(hd + V(s * .014, .100, .090), hd + V(s * .044, .100, .078), [(0, .0026, .003, 0), (.5, .0034, .003, 0), (1, .002, .002, 0)])], hair, 0))
    # shirt: back, chest and sleeves in one
    top = [rings([(-.105, .188, .150, -.008), (-.09, .189, .151, -.008), (-.03, .180, .142, -.006), (.04, .166, .126, .002), (.12, .152, .112, .006), (.20, .160, .115, .006), (.28, .172, .121, .004), (.34, .180, .121, .0), (.39, .182, .111, -.006), (.43, .170, .097, -.010), (.462, .132, .085, -.012), (.490, .088, .074, -.010), (.500, .076, .069, -.008)])]
    for n, s in (('R', 1), ('L', -1)):
        sh, el = REST['Upper' + n][:2]
        top.append(tube(sh - V(s * .05, -.01, 0), el, [(0, .058, .070, 0), (.14, .068, .075, 0), (.30, .067, .070, 0), (.50, .065, .067, 0), (.70, .067, .068, 0), (.715, .056, .057, 0)]))
    parts.append(solid('Shirt', top, cloth, .0075, 7, 3600))
    parts.append(solid('Collar', [rings([(.480, .092, .080, -.010), (.492, .083, .075, -.009), (.506, .071, .068, -.007), (.508, .056, .056, -.006)])], trim, 0))
    # shorts
    low = [rings([(-.15, .10, .075, 0), (-.12, .150, .112, -.006), (-.06, .171, .132, -.012), (0, .168, .128, -.008), (.05, .156, .116, 0), (.06, .14, .10, 0)])]
    for n, s in (('R', 1), ('L', -1)):
        h, k = REST['Thigh' + n][:2]
        low.append(tube(h, k, [(-.06, .07, .08, 0), (.08, .090, .108, 0), (.25, .096, .108, 0), (.5, .097, .102, 0), (.70, .098, .100, 0), (.71, .085, .088, 0)]))
    o = solid('Shorts', low, short, .0075, 6, 3200); bm = bmesh.new(); bm.from_mesh(o.data)      # the shirt hangs over the waist
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z > HIP - .052], context='VERTS'); bm.to_mesh(o.data); bm.free(); parts.append(o)
    # socks and shoes
    for n, s in (('R', 1), ('L', -1)):
        a = REST['Shin' + n][1]; x = a.x
        parts.append(solid('Sock', [tube(a + Y * .14, a - Y * .02, [(0, .037, .041, 0), (.08, .040, .044, 0), (.5, .036, .040, 0), (1, .038, .044, 0)])], trim, 0))
        def sh_(rows): return loft([(V(x + dx * s, y, z), w, h, X, Y) for z, w, h, y, dx in rows], 28)
        parts.append(solid('Shoe', [sh_(((-.082, .018, .020, .034, 0), (-.074, .032, .034, .040, 0), (-.045, .039, .042, .048, 0), (0, .041, .044, .052, .001), (.05, .044, .034, .042, .003), (.10, .049, .027, .034, .005), (.145, .049, .023, .030, .004), (.18, .040, .019, .027, .001), (.203, .020, .013, .023, -.002)))], shoe, .006, 3, 900))
        parts.append(solid('Sole', [sh_(((-.088, .020, .009, .010, 0), (-.07, .036, .010, .010, 0), (0, .042, .010, .010, .001), (.10, .052, .010, .010, .005), (.16, .050, .010, .010, .003), (.198, .030, .009, .011, 0), (.210, .012, .007, .013, -.002)))], sole, 0))
    return parts

def racket(pen=False):
    """Its own object on the hand, so the game can swap it. At rest: blade along the hand, forehand rubber toward +z."""
    w, e, _ = REST['HandR']; d = (e - w).normalized(); u = d.cross(Z); c = w + d * GRIP + Z * .030; face = Z; out = []
    if pen:
        face = Z.cross(d); hand = d; d = hand * math.cos(PEN) + Z * math.sin(PEN); u = d.cross(face); c = w + hand * .060 + Z * .022 + face * .036 + d * .085
    def disc(r, t, at): return loft([(c + face * at - face * t / 2, r * .965, r, u, d), (c + face * at + face * t / 2, r * .965, r, u, d)], 44)
    wood, red, black = paint('Racket wood', (.5, .30, .13), .5), paint('Rubber red', (.55, .012, .012), .4), paint('Rubber black', (.012, .012, .014), .4)
    out.append(solid('Blade', [disc(.079, .007, 0)], wood, 0))
    out.append(solid('Forehand', [disc(.0765, .004, .0055)], red, 0)); out.append(solid('Backhand', [disc(.0765, .004, -.0055)], black, 0))
    out.append(solid('Handle', [tube(c - d * .062, c - d * (.148 if pen else .168), [(0, .024, .005, 0), (.16, .016, .010, 0), (.6, .0135, .011, 0), (1, .017, .0125, 0)])], wood, 0))
    for o in out:
        for p in o.data.polygons: p.use_smooth = False
    return out

def join(objs, name):
    for x in bpy.context.selected_objects: x.select_set(False)
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join(); objs[0].name = name; objs[0].data.name = name
    return objs[0]

def skeleton():
    a = bpy.data.objects.new('Player', bpy.data.armatures.new('Player')); bpy.context.collection.objects.link(a)
    bpy.context.view_layer.objects.active = a; bpy.ops.object.mode_set(mode='EDIT')
    for n, (p, q, h) in REST.items():
        b = a.data.edit_bones.new(n); b.head = B(p); b.tail = B(q); b.align_roll(B(h))
    for c, p in PARENT.items(): a.data.edit_bones[c].parent = a.data.edit_bones[p]
    bpy.ops.object.mode_set(mode='OBJECT')
    return a

def near(p, a, b):
    d = b - a; t = max(0, min(1, (p - a).dot(d) / d.dot(d))); return (p - a - d * t).length
def weigh(mesh, arm):
    """Each point follows the bones near it. Arms and legs never pull each other, and clothes follow the body under them."""
    bones = {n: (B(p), B(q)) for n, (p, q, _) in REST.items()}; groups = {n: mesh.vertex_groups.new(name=n) for n in bones}
    size = {'Hips': .10, 'Spine': .10, 'Chest': .10, 'Head': .07, 'Neck': .05}
    W = []
    for v in mesh.data.vertices:
        p = v.co; s = 'R' if p.x < 0 else 'L'; h = p.z; other = 'L' if s == 'R' else 'R'
        d = {}
        for n, (a, b) in bones.items():
            if n[-1] == other and n[:-1] in ('Thigh', 'Shin', 'Foot', 'Toe', 'Upper', 'Fore', 'Wrist', 'Hand', 'Collar'): continue
            r = size.get(n, .045 if n[:-1] in ('Thigh', 'Shin', 'Collar') else .03)
            d[n] = max(.004, near(p, a, b) - r * .55)
        m = min(d.values()); w = {n: (m / x) ** 4 for n, x in d.items()}
        # whole pieces
        if h > HIP + TOP + .03: w = {'Head': 1}
        elif h < .075: w = {n: x for n, x in w.items() if n[:-1] in ('Foot', 'Toe')}
        elif abs(p.x) < .19 and h > HIP + .02 and not (abs(p.x) > .17 and h < HIP + .30):
            t = (h - HIP)                                          # up the back, evenly
            row = [('Hips', .03), ('Spine', .17), ('Chest', .34), ('Neck', .52), ('Head', .575)]; w = {}
            for (n0, y0), (n1, y1) in zip(row, row[1:]):
                if y0 <= t <= y1:
                    k = (t - y0) / (y1 - y0); k = k * k * (3 - 2 * k); w = {n0: 1 - k, n1: k}
            if not w: w = {'Hips' if t < .03 else 'Head': 1}
            k = max(0, min(1, (abs(p.x) - .075) / .095)) * max(0, min(1, (t - .24) / .12))      # the shoulder carries the cloth over it
            if k:
                w = {n: x * (1 - k) for n, x in w.items()}; q = max(0, min(1, (abs(p.x) - .125) / .085)); q = q * q * (3 - 2 * q)
                w['Collar' + s] = k * (1 - q); w['Upper' + s] = k * q
        elif h > HIP - .25 and h < HIP + .06 and abs(p.x) < .30:
            k = max(0, min(1, (HIP + .01 - h) / .15)); k = k * k * (3 - 2 * k); w = {'Hips': 1 - k, 'Thigh' + s: k}
        t = sum(w.values()); W.append({n: x / t for n, x in w.items()})
    # evened out over the cloth and skin, so that nothing creases where one rule takes over from another
    near_ = [[] for _ in W]; co = [v.co for v in mesh.data.vertices]
    for e in mesh.data.edges: i, j = e.vertices; near_[i].append(j); near_[j].append(i)
    for _ in range(14):
        new = []
        for i, w in enumerate(W):
            if not near_[i] or not HIP + .06 < co[i].z < HIP + TOP + .02 or abs(co[i].x) > .42: new.append(w); continue
            q = {n: x * .4 for n, x in w.items()}; k = .6 / len(near_[i])
            for j in near_[i]:
                for n, x in W[j].items(): q[n] = q.get(n, 0) + x * k
            new.append(q)
        W = new
    for i, w in enumerate(W):
        top = sorted(w.items(), key=lambda x: -x[1])[:4]; t = sum(x for _, x in top)
        for n, x in top:
            if x / t > .01: groups[n].add([i], x / t, 'REPLACE')
    m = mesh.modifiers.new('Armature', 'ARMATURE'); m.object = arm; mesh.parent = arm

# ---------------------------------------------------------------- movement
def curve(keys, t):
    """Smooth through (time, value...) without running past a turning point."""
    if t <= keys[0][0]: return list(keys[0][1:])
    if t >= keys[-1][0]: return list(keys[-1][1:])
    i = next(i for i in range(len(keys) - 1) if keys[i + 1][0] >= t); out = []
    for c in range(1, len(keys[0])):
        def sl(j): return (keys[j + 1][c] - keys[j][c]) / (keys[j + 1][0] - keys[j][0])
        def tan(j):
            if j == 0 or j == len(keys) - 1: return 0
            a, b = sl(j - 1), sl(j)
            return 0 if a * b <= 0 else 3 * (keys[j + 1][0] - keys[j - 1][0]) / ((2 * (keys[j + 1][0] - keys[j][0]) + keys[j][0] - keys[j - 1][0]) / a + (keys[j + 1][0] - keys[j][0] + 2 * (keys[j][0] - keys[j - 1][0])) / b)
        h = keys[i + 1][0] - keys[i][0]; s = (t - keys[i][0]) / h
        out.append((2 * s ** 3 - 3 * s * s + 1) * keys[i][c] + (s ** 3 - 2 * s * s + s) * h * tan(i) + (3 * s * s - 2 * s ** 3) * keys[i + 1][c] + (s ** 3 - s * s) * h * tan(i + 1))
    return out

def bend(a, b, first, second, hint):
    line = b - a; d = max(abs(first - second) + .01, min(first + second - .004, line.length)); u = line.normalized()
    n = (d * d + first * first - second * second) / (2 * d); s = (hint - u * hint.dot(u)).normalized()
    return a + u * n + s * math.sqrt(max(0, first * first - n * n)), a + u * d

def pose(M, t):
    """Where every bone is at time t: {bone: (start, axes)} in the game's axes."""
    out = {}
    def put(n, at, along, hint): out[n] = (at, along, hint)
    hip = V(*curve(M['hips'], t)); pu, pf, pr = turned(*curve(M['pelvis'], t)); c = curve(M['chest'], t); cu, cf, cr = turned(*c)
    su, sf = (pu + cu).normalized(), (pf + cf).normalized()
    put('Hips', hip, pu, pf); p = hip + pu * .10; put('Spine', p, su, sf); p = p + su * .18; put('Chest', p, cu, cf)
    def on(x, y, z): return p + cr * x + cu * (y - .28) + cf * z
    q = on(0, TOP - .03, 0); nu, nf, _ = turned(c[0] * .35, c[1] * .55); put('Neck', q, nu, nf); q = q + nu * .075
    hu, hf, _ = turned(c[0] * .10, 6); put('Head', q, hu, hf)
    r = curve(M['racket'], t); blade, tip, face = V(*r[:3]), V(*r[3:6]).normalized(), V(*r[6:])
    face = (face - tip * face.dot(tip)).normalized(); miss = 0
    for n, s in (('R', 1), ('L', -1)):
        wrist = blade - tip * GRIP - face * .030 if n == 'R' else V(*curve(M['free'], t))
        root, sh = on(s * .03, .43, .02), on(s * .185, .415, 0)
        pull = (wrist - sh); k = max(0, pull.length - .36) * .22; sh2 = sh + pull.normalized() * k                     # the shoulder goes along with a long reach
        put('Collar' + n, root, sh2 - root, cf); sh2 = root + (sh2 - root).normalized() * (REST['Collar' + n][1] - REST['Collar' + n][0]).length
        pole = V(*curve(M['elbow'], t)) if n == 'R' else V(-.75, -.75, -.25)
        elbow, w = bend(sh2, wrist, UPPER, FORE, pole); miss = max(miss, (w - wrist).length)
        d = (w - elbow).normalized(); back = -((pole - d * pole.dot(d)).normalized())
        if n == 'R': along, palm = tip, face
        else: along = (d * .8 + cf * .5 - Y * .1).normalized(); palm = (cr * .9 - Y * .45 + cf * .1)
        flat = palm - along * palm.dot(along); flat = (flat - d * flat.dot(d)); flat = flat.normalized() if flat.length > .05 else back
        # the forearm turns with the hand, half of it near the elbow
        half = (back + flat); half = half.normalized() if half.length > .2 else back.cross(d) * s
        put('Upper' + n, sh2, elbow - sh2, (back + half * .5)); put('Fore' + n, elbow, d, half); put('Wrist' + n, elbow + d * FORE * .5, d, half * .35 + flat); put('Hand' + n, w, along, palm)
        x, z, lift, out_, heel = curve(M['right' if s > 0 else 'left'], t)
        yaw = rad(out_ * s); f = V(math.sin(yaw), 0, math.cos(yaw)); h = rad(heel); toe = V(x, .025 + lift, z)
        a0 = math.atan2(ANKLE - .025, .135); L = math.hypot(ANKLE - .025, .135); ankle = toe - f * (L * math.cos(a0 + h)) + Y * (L * math.sin(a0 + h))
        sock = hip + pr * (s * .095) - pu * .03; knee, an = bend(sock, ankle, (REST['Thigh' + n][1] - REST['Thigh' + n][0]).length, (REST['Shin' + n][1] - REST['Shin' + n][0]).length, f + pf * .5 + X * s * .15); miss = max(miss, (an - ankle).length)
        kf = (knee - (sock + an) / 2).normalized()
        put('Thigh' + n, sock, knee - sock, kf); put('Shin' + n, knee, an - knee, kf)
        put('Foot' + n, an, toe - an, Y * math.cos(h) + f * math.sin(h)); put('Toe' + n, toe, f, Y)
    return out, miss

def bake(arm, M, name, fps=60):
    act = bpy.data.actions.new(name); arm.animation_data_create(); arm.animation_data.action = act
    R0 = {n: frame(B(q) - B(p), B(h)) for n, (p, q, h) in REST.items()}; a, b = M['span']; N = round((b - a) * fps); worst = 0; prev = {}
    rest_m = {n: arm.data.bones[n].matrix_local.copy() for n in REST}
    for n in REST: arm.pose.bones[n].rotation_mode = 'QUATERNION'
    for i in range(N + 1):
        P, miss = pose(M, a + i / fps); worst = max(worst, miss); W = {}
        for n in REST:
            at, al, h = P[n]; rot = frame(B(al), B(h)) @ R0[n].inverted()
            m = rot.to_4x4() @ rest_m[n].to_3x3().to_4x4(); m.translation = B(at); W[n] = m
        for n in REST:
            pa = PARENT.get(n); base = (rest_m[pa].inverted() @ rest_m[n]) if pa else rest_m[n]
            loc = base.inverted() @ ((W[pa].inverted() @ W[n]) if pa else W[n]); pb = arm.pose.bones[n]; q = loc.to_quaternion()
            if n in prev and prev[n].dot(q) < 0: q.negate()
            prev[n] = q; pb.rotation_quaternion = q; pb.keyframe_insert('rotation_quaternion', frame=i)
            if n in ('Hips', 'UpperR', 'UpperL'): pb.location = loc.translation; pb.keyframe_insert('location', frame=i)
    print('stroke', name, 'frames', N + 1, 'farthest a hand or foot falls short (m): %.3f' % worst)
    return act, N

def mirrored(o):
    """Left becomes right, so that the racket is in the left hand."""
    for v in o.data.vertices: v.co.x = -v.co.x
    o.data.flip_normals()
    for g in o.vertex_groups:
        if g.name[-1] in 'RL' and g.name[:-1] in ('Collar', 'Upper', 'Fore', 'Wrist', 'Hand', 'Thigh', 'Shin', 'Foot', 'Toe'): g.name = '_' + g.name
    for g in o.vertex_groups:
        if g.name[0] == '_': g.name = g.name[1:-1] + ('L' if g.name[-1] == 'R' else 'R')

def build(pen=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts = body(pen); mesh = join(parts, 'Body'); r = join(racket(pen), 'Racket')
    arm = skeleton(); weigh(mesh, arm)
    m = r.modifiers.new('Armature', 'ARMATURE'); m.object = arm; r.parent = arm
    r.vertex_groups.new(name='HandR').add(range(len(r.data.vertices)), 1, 'REPLACE')
    if pen: mirrored(mesh); mirrored(r)
    print('faces', len(mesh.data.polygons), len(r.data.polygons))
    return arm, mesh, r

if __name__ == '__main__':
    args = sys.argv[sys.argv.index('--') + 1:]
    import os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from strokes import ALL, PENHOLD, text
    def export(name): bpy.ops.export_scene.fbx(filepath=args[0] + '/' + name, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=False, mesh_smooth_type='OFF', use_mesh_modifiers=False, apply_scale_options='FBX_SCALE_ALL')
    arm, mesh, r = build(True); arm.data.pose_position = 'REST'; export('PlayerLeft.fbx')
    arm, mesh, r = build(); arm.data.pose_position = 'REST'; export('Player.fbx')
    arm.data.pose_position = 'POSE'
    open(args[0] + '/Strokes.txt', 'w').write(text(ALL)); open(args[0] + '/StrokesPenhold.txt', 'w').write(text(PENHOLD))
    for name, M in ALL.items(): act, N = bake(arm, M, name); act.use_fake_user = True
    s = bpy.context.scene; s.render.fps = 60; s.frame_start = 0; s.frame_end = N
    if len(args) > 1: bpy.ops.wm.save_as_mainfile(filepath=args[1])
