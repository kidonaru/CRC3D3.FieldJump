import bpy
import bmesh
import gzip
import struct
from math import cos, sin, pi, radians, sqrt
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT = Path(__file__).resolve().parents[1]
if not bpy.app.background:
    raise RuntimeError("車体の生成には Blender の --background オプションを指定してください。")
bpy.ops.wm.read_factory_settings(use_empty=True)

# 作図は mm、X は右、Y は前、Z は上。
black, tire, tread, carbon, slate, steel, silver, white, mint, deep, orange, red, led, glass = range(14)
colors = [0x1b2230, 0x252936, 0x3c4351, 0x344254, 0x586f85, 0x9cb5c6, 0xd4e4ec,
          0xeff9f6, 0x24e3bd, 0x107a75, 0xff9729, 0xff3152, 0xf4ffff, 0x103542]
materials = []
for i, color in enumerate(colors):
    mat = bpy.data.materials.new(f"{i:02d}")
    mat.diffuse_color = [((color >> bit & 255) / 255) ** 2.2 for bit in (16, 8, 0)] + [1]
    materials.append(mat)


class Part:
    def __init__(self, name, origin):
        self.name = name
        self.origin = Vector(origin)
        self.vertices, self.faces, self.indices = [], [], []

    def add(self, color, vertices, faces):
        offset = len(self.vertices)
        self.vertices.extend(Vector(v) for v in vertices)
        for face in faces:
            self.faces.append([i + offset for i in face])
            self.indices.append(color)

    def build(self):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata([(v - self.origin) * .001 for v in self.vertices], [], self.faces)
        for m in materials:
            mesh.materials.append(m)
        for f, c in zip(mesh.polygons, self.indices):
            f.material_index = c
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
        mesh.set_sharp_from_angle(angle=radians(42))
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(obj)
        obj.location = self.origin * .001
        return obj


def sweep(color, rows, loop=False):
    count = len(rows[0])
    faces = []
    for row in range(len(rows) if loop else len(rows) - 1):
        a, b = row * count, ((row + 1) % len(rows)) * count
        for i in range(count):
            j = (i + 1) % count
            faces.append((a+i, a+j, b+j, b+i))
    if not loop:
        faces.extend((range(count), range((len(rows)-1)*count, len(rows)*count)))
    part.add(color, [v for row in rows for v in row], faces)


def tube(color, radius, *path, n=12):
    path = list(map(Vector, path))
    rows = []
    normal = (path[1] - path[0]).orthogonal().normalized()
    for i, p in enumerate(path):
        axis = (path[min(i+1, len(path)-1)] - path[max(i-1, 0)]).normalized()
        tangent = axis.cross(normal).normalized()
        normal = tangent.cross(axis)
        rows.append([p + radius*(normal*cos(j*2*pi/n) + tangent*sin(j*2*pi/n)) for j in range(n)])
    sweep(color, rows)


def box(color, center, size, bevel=0, pitch=0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        v.co = Vector(a*b for a, b in zip(v.co, size))
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, profile=.5, segments=3, affect='EDGES')
    bm.verts.index_update()
    m = radians(pitch)
    part.add(color, [(center[0]+x, center[1]+y*cos(m)-z*sin(m), center[2]+z*cos(m)+y*sin(m))
                     for x, y, z in (v.co for v in bm.verts)],
             [[v.index for v in f.verts] for f in bm.faces])
    bm.free()


def arc(color, y, z, profile, start=0, stop=360, n=48):
    loop = stop-start == 360
    angles = (radians(start + (stop-start)*i/n) for i in range(n if loop else n+1))
    sweep(color, [[(x, y+r*sin(a), z+r*cos(a)) for x, r in profile] for a in angles], loop)


def ring(color, x, radius, width, depth):
    arc(color, 0, 0, [(x-width, radius), (x+width, radius),
                      (x+width, radius-depth), (x-width, radius-depth)])


def axle(color, x, y, z, radius, length, n=16):
    tube(color, radius, (x-length/2, y, z), (x+length/2, y, z), n=n)


def wheel():
    arc(tire, 0, 0, [(-29, 83), (-35, 91), (-37, 102), (-33, 111), (-25, 117), (-13, 119),
                     (13, 119), (25, 117), (33, 111), (37, 102), (35, 91), (29, 83)])
    ring(slate, 0, 88, 29, 11)
    axle(carbon, 0, 0, 0, 32, 70, 32)
    axle(steel, 0, 0, 0, 21, 90, 24)
    for side in (-1, 1):
        ring(mint, side*30, 88, 2, 4)
        ring(silver, side*29, 80, 1, 2)
        ring(tread, side*36, 103, 1.4, 4)
        ring(steel, side*34, 30, 2, 5)
        ring(silver, side*32, 62, 1.4, 10)
        for k in range(24):
            a = k*pi/12
            axle(carbon, side*32, 57*sin(a), 57*cos(a), 2.9, 3.6, 6)
        for k in range(30):
            a = 12*k
            arc(tread, 0, 0, [(0, 117), (0, 120), (side*18, 119.6), (side*30, 114),
                               (side*33, 110), (side*25, 112)], a, a+8, 1)
    for k in range(6):
        a = k*pi/3
        def spoke(r, d):
            return (r*sin(a+d), r*cos(a+d))
        sweep(slate, [[(x, *spoke(r, d)) for r, d in [(24, -.36), (80, .03), (80, .22), (24, .23)]]
                      for x in (-20, 20)])
        for s in (-1, 1):
            tube(silver, 2.4, (s*20, *spoke(32, -.20)), (s*20, *spoke(78, .08)), n=6)
            axle(black, s*36, *spoke(26, 0), 2, 2, 6)


def fender(y, start, stop, color):
    arc(color, y, 120, [(-46, 125), (-46, 133), (-37, 140), (-22, 143),
                         (22, 143), (37, 140), (46, 133), (46, 125)], start, stop, 18)
    for s in (-1, 1):
        arc(mint, y, 120, [(s*45, 128), (s*47, 128), (s*47, 132), (s*45, 132)], start+2, stop-2, 18)


def hub(s, y):
    axle(slate, s*55, y, 120, 21, 24)
    axle(silver, s*68, y, 120, 14, 5)
    axle(carbon, s*72, y, 120, 9, 6, 6)
    axle(steel, s*75, y, 120, 4, 2, 6)


def deck(extra=0):
    center = -15 - extra/2
    box(carbon, (0, center, 88), (206, 658+extra, 46), 20)
    box(white, (0, center, 107), (220, 670+extra, 55), 22)
    box(black, (0, center, 134), (200, 647+extra, 10), 4)
    for i in range(-15-extra//19, 16):
        for s in (-1, 1):
            tube(tread, 1.7, (0, i*19, 139), (s*87, i*19-14, 139), n=5)
    for s in (-1, 1):
        box(carbon, (s*109, -14-extra/2, 106), (5, 588+extra, 29), 2)
        box(mint, (s*112, 55-extra/2, 104), (3, 420+extra, 8), 1)
        for i in range(3):
            box(mint, (s*112, -191-extra-i*26, 106), (3, 15, 21), pitch=-28)
        for y in (-285-extra, 267):
            axle(steel, s*112, y, 106, 6, 4, 8)
            axle(black, s*114, y, 106, 3, 2, 6)
            tube(slate, 5, (s*83, y, 137), (s*83, y, 141), n=8)
        box(slate, (s*55, -395-extra, 113), (24, 201, 34), 9, -4)
        box(carbon, (s*55, -422-extra, 130), (26, 82, 14), 6, -4)
        hub(s, -490-extra)
        tube(steel, 5, (s*55, -490-extra, 127), (s*40, -559-extra, 232))
        box(orange, (s*43, -439-extra, 150), (18, 35, 30), 6, 27)
    fender(-490-extra, -56, 82, carbon)
    box(white, (0, -595-extra, 214), (82, 24, 36), 10, 42)
    box(black, (0, -603-extra, 223), (74, 13, 28), 6, 42)
    box(red, (0, -607-extra, 228), (63, 9, 18), 4, 42)
    box(white, (0, 319, 222), (74, 57, 270), 17, -38)
    box(carbon, (0, 339, 206), (50, 13, 237), 6, -38)
    box(white, (0, 399, 313), (72, 97, 59), 15)
    for s in (-1, 1):
        axle(slate, s*36, 297, 194, 24, 8)
        axle(mint, s*41, 297, 194, 18, 4)
        axle(black, s*44, 297, 194, 11, 5, 6)
    tube(slate, 43, (0, 442, 271), (0, 442, 346), n=24)
    tube(mint, 44, (0, 442, 329), (0, 442, 340), n=24)

def steering():
    fender(475, -58, 40, white)
    box(carbon, (0, 442, 275), (144, 57, 37), 13)
    for s in (-1, 1):
        hub(s, 475)
        x = 55*s
        tube(steel, 12, (x, 475, 120), (x, 442, 275))
        tube(carbon, 18, (x, 475, 120), (x, 458, 202))
        tube(mint, 19, (x, 460, 192), (x, 458, 202))
        tube(slate, 17, (x, 451, 233), (x, 441, 280))
        box(orange, (x, 476, 166), (19, 7, 34), 3, 12)
        box(deep, (42*s, 433, 156), (19, 36, 32), 7, -36)
    tube(carbon, 32, (0, 442, 344), (0, 440, 454), n=24)
    tube(white, 26, (0, 440, 436), (0, 437, 550), (0, 425, 1005), (0, 420, 1195), n=24)
    tube(slate, 33, (0, 440, 395), (0, 440, 433), n=24)
    tube(mint, 34, (0, 440, 432), (0, 440, 443), n=24)
    box(slate, (0, 404, 411), (31, 23, 94), 9, 6)
    axle(silver, 0, 409, 378, 10, 41)
    for i in range(3):
        tube(mint if i == 2 else deep, 27, (0, 438-i*.5, 503+19*i), (0, 437.8-i*.5, 511+19*i), n=24)
    for s in (-1, 1):
        box(carbon, (s*25, 430, 818), (4, 11, 337), 1.5, 1.51)
        box(mint, (s*27, 429, 847), (2, 5, 252), pitch=1.51)
    tube(carbon, 28, (0, 422, 1075), (0, 420, 1190), n=24)
    tube(mint, 29, (0, 422, 1070), (0, 422, 1083), n=24)
    box(white, (0, 420, 1205), (100, 95, 81), 23, -8)
    box(carbon, (0, 463, 1208), (91, 30, 61), 14)
    box(silver, (0, 476, 1208), (80, 11, 49), 5)
    box(glass, (0, 482, 1208), (72, 10, 41), 4)
    box(led, (0, 488, 1213), (61, 6, 15), 2)
    box(mint, (0, 488, 1199), (49, 6, 5), 1)
    box(black, (0, 397, 1245), (96, 85, 22), 9, 26)
    box(glass, (0, 392, 1256), (82, 71, 6), 2, 26)
    for i in range(5):
        box(mint, (0, 370+7*i, 1250+3.41*i), (54-5*i, 4, 2), pitch=26)
    box(led, (0, 406, 1267), (14, 4, 2), pitch=26)
    axle(slate, 112, 420, 1230, 21, 25)
    box(carbon, (112, 395, 1216), (19, 45, 10), 4, 28)
    box(mint, (112, 378, 1207), (29, 20, 8), 3, 28)
    axle(slate, 0, 420, 1230, 15, 540)
    for s in (-1, 1):
        axle(black, s*222, 420, 1230, 18, 122)
        for i in range(11):
            axle(tread, s*(171+10*i), 420, 1230, 19, 5)
        axle(slate, s*282, 420, 1230, 18.5, 10)
        axle(mint, s*288, 420, 1230, 13, 4)
        axle(black, s*291, 420, 1230, 9, 3)
        axle(mint, s*157, 420, 1230, 21, 12)
        axle(carbon, s*139, 420, 1230, 23, 24)
        box(slate, (s*138, 448, 1225), (20, 62, 26), 6)
        tube(silver, 5, (s*138, 476, 1225), (s*158, 487, 1223), (s*237, 478, 1221),
             (s*251, 480, 1222), n=8)
        axle(silver, s*251, 480, 1222, 8, 8)
        tube(black, 4, (s*139, 459, 1225), (s*113, 472, 1216), (s*94, 487, 1196),
             (s*71, 501, 1156), (s*38, 497, 1109), (s*21, 475, 1092), (s*13, 436, 1085), n=8)
    tube(black, 4, (18, 421, 1095), (36, 422, 965), (41, 415, 578), (53, 420, 450),
         (60, 439, 395), (57, 471, 355), (52, 488, 296), (52, 482, 243), n=8)


def palette():
    data = bytearray(256*64*3)
    for row, color in enumerate(colors):
        for i in range(256):
            for j, shift in enumerate((16, 8, 0)):
                base = color >> shift & 255
                data[768*row+3*i+j] = min(255, round(base * i / 164))
    return data


def shades(tree, point, normal, color):
    if color in (led, red):
        return 1.12
    if color in (mint, orange):
        return 1.0 + normal.z*.11
    up = normal.orthogonal().normalized()
    across = normal.cross(up)
    occlusion = 0
    for x, y, z in directions:
        distance = tree.ray_cast(point + normal*.0004, x*up+y*across+normal*z, .08)[3]
        if distance is not None:
            occlusion += (1-distance/.08)
    light = .87 + .20*normal.z + .09*normal.y + .06*normal.x
    if color in (slate, steel, silver, carbon, white):
        light += .26 * max(0, .86*normal.z+.51*abs(normal.x))**20
    return max(.38, light * (1-.34*occlusion/len(directions)))


def encode(obj, tree):
    mesh = obj.data
    mesh.calc_loop_triangles()
    vertices, indices = {}, []
    shading = {}
    for tri in mesh.loop_triangles:
        c = tri.material_index
        # Y と Z を交換するため、面の頂点順も反転する。
        for i in reversed(tri.loops):
            vi = mesh.loops[i].vertex_index
            v = mesh.vertices[vi].co
            normal = mesh.corner_normals[i].vector
            key = vi, c, normal.to_tuple(3)
            if key not in shading:
                shading[key] = round(164*shades(tree, v+obj.location, normal, c))
            vertex = v.x, v.z, v.y, (shading[key]+.5)/256, (c+.5)/64
            indices.append(vertices.setdefault(vertex, len(vertices)))
    assert len(vertices) <= 65535
    print(obj.name, len(vertices), len(indices)//3)
    return (struct.pack("<ii", len(vertices), len(indices)) +
            b"".join(struct.pack("<5f", *v) for v in vertices) +
            struct.pack(f"<{len(indices)}H", *indices))


def occlusion_tree(objects):
    points, faces = [], []
    for obj in objects:
        base = len(points)
        points.extend(v.co+obj.location for v in obj.data.vertices)
        faces.extend([[base+i for i in f.vertices] for f in obj.data.polygons])
    return BVHTree.FromPolygons(points, faces)


directions = []
for i in range(12):
    r = sqrt((i+.5)/12)
    directions.append((r*cos(i*2.4), r*sin(i*2.4), sqrt(1-r*r)))

objects = []
for build, origin in [(deck, (0, 0, 0)), (steering, (0, 420, 0)), (wheel, (0, 475, 120))]:
    part = Part(build.__name__, origin)
    build()
    if build == wheel:
        part.vertices = [v+part.origin for v in part.vertices]
    objects.append(part.build())
rear = objects[-1].copy()
rear.location.y = -.49
bpy.context.collection.objects.link(rear)
tree = occlusion_tree([*objects, rear])
model = palette() + b"".join(encode(obj, tree) for obj in objects)
(ROOT/"obj").mkdir(exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/"obj"/"Scooter.blend"), compress=True)

extra = 19*26
part = Part("tandem", (0, 0, 0))
deck(extra)
tandem = part.build()
rear.location.y -= extra*.001
model += encode(tandem, occlusion_tree([tandem, *objects[1:], rear]))
(ROOT/"Scooter.mesh.gz").write_bytes(gzip.compress(model, mtime=0))
