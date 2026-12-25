using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using LHAN.Player;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools
{
    /// <summary>
    /// Finishes a character model's clothes in the T-pose. The FBX is one mesh of many separate pieces, each grown from the body
    /// at a hand-typed distance, so neighbouring layers can cross. This sorts the pieces from the skin outwards around the torso
    /// and every limb, moves each one clear of what lies beneath, drops inner faces nobody can see, and hangs skirts, sashes
    /// and capes on <see cref="ClothChains"/>. The result is saved as a mesh asset next to the models.
    /// </summary>
    public static class ClothRigBuilder
    {
        public const string Folder = CharacterFactory.Root + "/ClothMeshes";
        private const float Gap = 0.006f;            // metres of air between two layers
        private const float MaxPush = 0.05f;
        private const float Thickness = 0.005f;      // of a garment; where a cell spans more than that, the body slopes there (the small of the back) and both layers slope along
        private const string LiningMaterial = "P_cloth_3A332E_0_1"; // make_vietnam.py, lining
        private const int Angles = 48, Rows = 40, ChainCount = 16;
        private const int PlateMargin = 7; // rows: a stiff plate lifts away from the clothes at its edges, so what lies there must stay

        private sealed class Piece
        {
            public int Id;
            public readonly List<int> Verts = new List<int>();
            public bool Skin, Rigid, Skirt, Cape, Lid, Lining, Fitted, Ornament;
            public ClothChains.Stuff Made;
            public Vector3 Min = Vector3.one * 99f, Max = Vector3.one * -99f;
        }

        /// <summary>A tube the layers are wrapped around: the torso and hips, or one bone of a limb.</summary>
        private sealed class Axis
        {
            public string Name;
            public Vector3 A, Dir, Side, Front;
            public float Length;
            public HashSet<int> Bones;

            public void Locate(Vector3 p, out int angle, out float along, out float radius, out Vector3 outward)
            {
                Vector3 d = p - A;
                along = Vector3.Dot(d, Dir) / Length;
                Vector3 flat = d - Dir * Vector3.Dot(d, Dir);
                radius = flat.magnitude;
                outward = radius > 0.0001f ? flat / radius : Front;
                angle = Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(Vector3.Dot(flat, Side), Vector3.Dot(flat, Front)) / (Mathf.PI * 2f), 1f) * Angles) % Angles;
            }
        }

        private sealed class Field
        {
            public readonly float[,] Min = new float[Angles, Rows], Max = new float[Angles, Rows];
            public readonly bool[,] Has = new bool[Angles, Rows];

            public void Add(int a, int r, float radius)
            {
                if (r < 0 || r >= Rows) return;
                if (!Has[a, r]) { Has[a, r] = true; Min[a, r] = Max[a, r] = radius; return; }
                Min[a, r] = Mathf.Min(Min[a, r], radius);
                Max[a, r] = Mathf.Max(Max[a, r], radius);
            }

            /// <summary>Whether this layer is also there all around the cell, so an edge of it is not near.</summary>
            public bool Covers(int a, int r, int margin)
            {
                for (int i = -margin; i <= margin; i++)
                    for (int j = -margin; j <= margin; j++)
                        if (r + j < 0 || r + j >= Rows || !Has[(a + i + Angles) % Angles, r + j]) return false;
                return true;
            }
        }

        public static string Report { get; private set; } = "";

        /// <summary>Reworks the instance in place. Safe on every model: one without hanging clothes only gets its layers sorted.</summary>
        public static void Apply(GameObject model, string key)
        {
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var source = skin.sharedMesh;
            var toWorld = skin.transform.localToWorldMatrix;
            var origin = model.transform.worldToLocalMatrix;
            var vertices = source.vertices.Select(v => origin.MultiplyPoint3x4(toWorld.MultiplyPoint3x4(v))).ToArray(); // metres, feet at 0, facing +Z
            var start = (Vector3[])vertices.Clone();
            var weights = source.boneWeights;
            var bones = skin.bones.ToList();
            var binds = source.bindposes.ToList();
            var triangles = Enumerable.Range(0, source.subMeshCount).Select(source.GetTriangles).ToArray();
            Vector3 Bone(string name) => origin.MultiplyPoint3x4(HeroRig.Find(model.transform, name).position);
            var names = bones.Select(b => b.name).ToArray();

            var welded = Weld(vertices, triangles, out int weldCount);
            var pieces = Split(vertices, welded, weldCount, triangles, source, skin.sharedMaterials);
            foreach (var piece in pieces) piece.Rigid = piece.Verts.All(v => names[weights[v].boneIndex0] == "Head");
            FindHanging(pieces, vertices, weights, names, Bone("pelvis"), new[] { Bone("thigh_l"), Bone("thigh_r") });
            foreach (var piece in pieces) piece.Lid = IsLid(piece, Bone("pelvis"));
            foreach (var piece in pieces) piece.Ornament = IsOrnament(piece, weights);

            var log = new StringBuilder(key + ": " + pieces.Count + " pieces, " + pieces.Count(p => p.Skirt) + " hanging, " + pieces.Count(p => p.Cape) + " cape");
            int before = 0, after = 0;
            var hidden = new HashSet<int>();
            var push = new Vector3[vertices.Length];
            foreach (var axis in Axes(Bone, names)) Layer(axis, pieces, vertices, weights, triangles, welded, weldCount, push, hidden, ref before, ref after);
            Follow(pieces, vertices, start);
            CloseWaists(pieces, vertices, Bone("pelvis"));
            log.Append($"; crossings {before} -> {after}, hidden {hidden.Count}, moved up to {vertices.Select((v, i) => Vector3.Distance(v, start[i])).Max() * 100f:0.0} cm");

            log.Append("; " + Harden(pieces, weights, names) + " rigid plates");
            Hang(model, pieces, vertices, weights, bones, binds, toWorld, Bone, names, log);

            var mesh = UnityEngine.Object.Instantiate(source);
            mesh.name = key + "_cloth";
            var back = toWorld.inverse * model.transform.localToWorldMatrix;
            mesh.vertices = vertices.Select(v => back.MultiplyPoint3x4(v)).ToArray();
            for (int s = 0; s < triangles.Length; s++)
            {
                var kept = new List<int>(triangles[s].Length);
                for (int i = 0; i < triangles[s].Length; i += 3)
                {
                    if (hidden.Contains(triangles[s][i]) && hidden.Contains(triangles[s][i + 1]) && hidden.Contains(triangles[s][i + 2])) continue;
                    kept.Add(triangles[s][i]);
                    kept.Add(triangles[s][i + 1]);
                    kept.Add(triangles[s][i + 2]);
                }
                mesh.SetTriangles(kept, s, false);
            }
            mesh.boneWeights = weights;
            mesh.bindposes = binds.ToArray();
            mesh.RecalculateBounds();
            Directory.CreateDirectory(Folder);
            string path = Folder + "/" + key + ".asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) { AssetDatabase.CreateAsset(mesh, path); saved = mesh; }
            else { EditorUtility.CopySerialized(mesh, saved); UnityEngine.Object.DestroyImmediate(mesh); }
            // A mesh written twice in one session (a boss model that a campaign commander also uses) keeps stale graphics data and is not drawn, so it is read back from disk.
            EditorUtility.SetDirty(saved);
            AssetDatabase.SaveAssetIfDirty(saved);
            Resources.UnloadAsset(saved);
            saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            skin.sharedMesh = saved;
            skin.bones = bones.ToArray();
            Report = log.ToString();
            Debug.Log("[LHAN] Clothes " + Report);
        }

        // ---- pieces
        /// <summary>One id per point in space and material. Greaves that touch the trousers are still greaves, and the trousers still bend.</summary>
        private static int[] Weld(Vector3[] vertices, int[][] triangles, out int count)
        {
            var material = new int[vertices.Length];
            for (int s = 0; s < triangles.Length; s++) foreach (int i in triangles[s]) material[i] = s;
            var seen = new Dictionary<(Vector3Int, int), int>();
            var id = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var cell = (Vector3Int.RoundToInt(vertices[i] * 5000f), material[i]);
                if (!seen.TryGetValue(cell, out id[i])) seen[cell] = id[i] = seen.Count;
            }
            count = seen.Count;
            return id;
        }

        private static List<Piece> Split(Vector3[] vertices, int[] welded, int count, int[][] triangles, Mesh mesh, Material[] materials)
        {
            var parent = Enumerable.Range(0, count).ToArray();
            int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
            var material = new int[vertices.Length];
            for (int s = 0; s < triangles.Length; s++)
                for (int i = 0; i < triangles[s].Length; i += 3)
                {
                    int a = Find(welded[triangles[s][i]]), b = Find(welded[triangles[s][i + 1]]);
                    parent[b] = a;
                    parent[Find(welded[triangles[s][i + 2]])] = a;
                    for (int k = 0; k < 3; k++) material[triangles[s][i + k]] = s;
                }
            var found = new Dictionary<int, Piece>();
            for (int i = 0; i < vertices.Length; i++)
            {
                int root = Find(welded[i]);
                if (!found.TryGetValue(root, out var piece)) found[root] = piece = new Piece { Id = found.Count };
                piece.Verts.Add(i);
                piece.Min = Vector3.Min(piece.Min, vertices[i]);
                piece.Max = Vector3.Max(piece.Max, vertices[i]);
                string look = materials[material[i]] != null ? materials[material[i]].name : "";
                piece.Made = StuffOf(look);
                piece.Lining |= look == LiningMaterial;
                piece.Fitted |= look.StartsWith("T_Ranger") || look.StartsWith("T_Peasant"); // outfit pack: its pieces already fit each other
                piece.Skin |= look.StartsWith("T_Body") || look.StartsWith("T_Eye") || look.StartsWith("T_Hair");
            }
            return found.Values.ToList();
        }

        /// <summary>The material names say what a piece is made of (charlib.py): P_pattern_colour_metal_smooth.</summary>
        private static ClothChains.Stuff StuffOf(string look)
        {
            var part = look.Split('_');
            switch (part[0] == "P" && part.Length > 1 ? part[1] : "")
            {
                case "metal": return ClothChains.Stuff.Plate;
                case "lamellar": return ClothChains.Stuff.Lamellar;
                case "scale": return ClothChains.Stuff.Scale;
                case "mail": return ClothChains.Stuff.Mail;
                case "leather": return ClothChains.Stuff.Leather;
                case "fur": return ClothChains.Stuff.Fur;
                default: return ClothChains.Stuff.Cloth;
            }
        }

        private static bool Same(BoneWeight a, BoneWeight b) =>
            a.boneIndex0 == b.boneIndex0 && a.boneIndex1 == b.boneIndex1 && Mathf.Abs(a.weight0 - b.weight0) < 0.01f && Mathf.Abs(a.weight1 - b.weight1) < 0.01f;

        /// <summary>
        /// Metal does not bend: a breastplate, shoulder plate, vambrace or greave moves as one with a single bone. Everything on the trunk
        /// goes with the chest, so that plates and the ornaments on them stay together.
        /// </summary>
        private static int Harden(List<Piece> pieces, BoneWeight[] weights, string[] names)
        {
            int chest = Array.IndexOf(names, "spine_03"), done = 0;
            foreach (var piece in pieces)
            {
                if (piece.Made != ClothChains.Stuff.Plate || piece.Skirt || piece.Cape || piece.Rigid) continue;
                var share = new Dictionary<int, float>();
                void Add(int bone, float weight) { share.TryGetValue(bone, out float have); share[bone] = have + weight; }
                foreach (int i in piece.Verts) { var w = weights[i]; Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3); }
                int main = share.OrderByDescending(p => p.Value).First().Key;
                if (names[main].StartsWith("foot") || names[main].StartsWith("ball") || names[main].StartsWith("hand") || names[main].Contains("_0") && !names[main].StartsWith("spine")) continue; // shoes and gloves are jointed
                float all = share.Values.Sum(), clavicle = share.Where(p => names[p.Key].StartsWith("clavicle")).Sum(p => p.Value);
                if (names[main].StartsWith("upperarm") && clavicle > all * 0.08f) continue; // a shoulder cap made stiff on the arm gapes when the arm hangs
                var first = weights[piece.Verts[0]];
                if (piece.Verts.All(i => Same(weights[i], first))) continue; // an ornament that already moves as one with the plate below it
                if (names[main].StartsWith("spine") && chest >= 0) main = chest;
                foreach (int i in piece.Verts) weights[i] = new BoneWeight { boneIndex0 = main, weight0 = 1f };
                done++;
            }
            return done;
        }

        /// <summary>Skirts, aprons and sashes cross the gap between the legs; a cape hangs from the shoulders behind.</summary>
        private static void FindHanging(List<Piece> pieces, Vector3[] v, BoneWeight[] weights, string[] names, Vector3 pelvis, Vector3[] thighs)
        {
            foreach (var piece in pieces)
            {
                if (piece.Skin || piece.Verts.Count < 12 || thighs.Any(t => IsLegTube(piece, v, t))) continue;
                string Main(int i) => names[weights[i].boneIndex0];
                if (piece.Verts.Any(i => Main(i).StartsWith("foot") || Main(i).StartsWith("upperarm") || Main(i) == "Head")) continue;
                bool middle = piece.Verts.Any(i => Mathf.Abs(v[i].x) < 0.045f && v[i].y < 0.95f && Mathf.Abs(v[i].z - pelvis.z) > 0.165f);
                // Panels open in front never cross the middle, but they stand further out than any leg.
                bool wide = piece.Verts.Any(i => v[i].y > 0.45f && v[i].y < 0.95f && new Vector2(v[i].x - pelvis.x, v[i].z - pelvis.z).magnitude > 0.26f);
                if (!middle && !wide || piece.Min.y > 0.9f) continue;
                if (piece.Max.y > 1.25f) piece.Cape = piece.Max.z < pelvis.z + 0.05f;
                else piece.Skirt = true;
            }
        }

        /// <summary>Thigh armour goes all the way round one leg and stays close to it, however strong the leg is.</summary>
        private static bool IsLegTube(Piece piece, Vector3[] v, Vector3 thigh)
        {
            var seen = new bool[12];
            foreach (int i in piece.Verts)
            {
                var d = new Vector2(v[i].x - thigh.x, v[i].z - thigh.z);
                if (d.magnitude > 0.24f) return false;
                seen[Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(d.y, d.x) / (Mathf.PI * 2f), 1f) * 12f) % 12] = true;
            }
            return seen.All(s => s);
        }

        /// <summary>The flat ring that closes the top of a skirt (charlib.py, skirt).</summary>
        private static bool IsLid(Piece p, Vector3 pelvis)
            => !p.Skin && !p.Skirt && p.Max.y - p.Min.y < 0.025f && p.Max.x - p.Min.x > 0.3f && Mathf.Abs(p.Min.y - pelvis.y) < 0.2f;

        /// <summary>The skirts may have been moved outwards, so each lid's rim goes back to the skirt around it.</summary>
        private static void CloseWaists(List<Piece> pieces, Vector3[] v, Vector3 pelvis)
        {
            Vector2 Flat(int i) => new Vector2(v[i].x - pelvis.x, v[i].z - pelvis.z);
            foreach (var lid in pieces.Where(p => p.Lid))
            {
                float middle = (lid.Min.y + lid.Max.y) * 0.5f;
                var rims = pieces.Where(p => p.Skirt && Mathf.Abs(p.Max.y - lid.Max.y) < 0.02f).SelectMany(p => p.Verts).Where(i => v[i].y > lid.Min.y - 0.03f).ToArray();
                if (rims.Length == 0) continue;
                foreach (int i in lid.Verts.Where(i => v[i].y < middle))
                {
                    var out2 = Flat(i);
                    var near = rims.OrderBy(r => Vector2.Angle(Flat(r), out2)).Take(6).ToArray();
                    if (Vector2.Angle(Flat(near[0]), out2) > 12f) continue;
                    var moved = out2.normalized * (near.Max(r => Flat(r).magnitude) - 0.002f);
                    v[i] = new Vector3(pelvis.x + moved.x, v[i].y, pelvis.z + moved.y);
                }
            }
        }

        // ---- layers
        private static IEnumerable<Axis> Axes(Func<string, Vector3> bone, string[] names)
        {
            HashSet<int> Of(params string[] starts) => new HashSet<int>(Enumerable.Range(0, names.Length).Where(i => starts.Any(s => names[i].StartsWith(s))));
            Vector3 hip = bone("pelvis");
            // From below the longest hem to the collar bones, around the middle of the body.
            yield return new Axis { Name = "body", A = new Vector3(hip.x, 0.35f, hip.z), Dir = Vector3.up, Length = 1.05f, Side = Vector3.right, Front = Vector3.forward, Bones = Of("pelvis", "spine", "thigh", "calf") };
            foreach (var side in new[] { "_l", "_r" })
                foreach (var (from, to) in new[] { ("upperarm", "lowerarm"), ("lowerarm", "hand"), ("thigh", "calf"), ("calf", "foot") })
                {
                    Vector3 a = bone(from + side), d = bone(to + side) - a, dir = d.normalized;
                    Vector3 front = Vector3.ProjectOnPlane(Vector3.forward, dir).normalized;
                    yield return new Axis { Name = from + side, A = a, Dir = dir, Length = d.magnitude, Front = front, Side = Vector3.Cross(dir, front), Bones = Of(from + side) };
                }
        }

        private static void Layer(Axis axis, List<Piece> pieces, Vector3[] v, BoneWeight[] weights, int[][] triangles, int[] welded, int weldCount,
            Vector3[] push, HashSet<int> hidden, ref int before, ref int after)
        {
            bool body = axis.Name == "body";
            var owner = new int[v.Length];
            foreach (var piece in pieces) foreach (int i in piece.Verts) owner[i] = piece.Id;
            // Legs are sorted around themselves; around the body only what wraps the body counts, plus the legs as something to stay clear of.
            bool Mine(Piece p) => !p.Rigid && !p.Ornament && !p.Cape && !p.Lid && (body || !p.Skirt);
            bool LegShell(Piece p) => !p.Skirt && (p.Max.y < 1.0f || p.Max.y < 1.12f && p.Min.y < 0.2f);
            var byId = pieces.ToDictionary(p => p.Id);

            Dictionary<int, Field> Measure()
            {
                var fields = new Dictionary<int, Field>();
                foreach (var list in triangles)
                    for (int i = 0; i < list.Length; i += 3)
                    {
                        var piece = byId[owner[list[i]]];
                        if (!Mine(piece) || !axis.Bones.Contains(weights[list[i]].boneIndex0) || !axis.Bones.Contains(weights[list[i + 1]].boneIndex0) || !axis.Bones.Contains(weights[list[i + 2]].boneIndex0)) continue;
                        if (!fields.TryGetValue(piece.Id, out var field)) fields[piece.Id] = field = new Field();
                        Vector3 a = v[list[i]], b = v[list[i + 1]], c = v[list[i + 2]];
                        float size = Mathf.Max((b - a).magnitude, (c - a).magnitude, (c - b).magnitude);
                        int n = Mathf.Clamp(Mathf.CeilToInt(size / 0.012f), 1, 10);
                        for (int p = 0; p <= n; p++)
                            for (int q = 0; q <= n - p; q++)
                            {
                                Vector3 at = a + (b - a) * ((float)p / n) + (c - a) * ((float)q / n);
                                axis.Locate(at, out int angle, out float along, out float radius, out _);
                                if (body && Mathf.Abs(at.x) > 0.36f) continue;
                                field.Add(angle, Mathf.FloorToInt(along * Rows), radius);
                            }
                    }
                return fields;
            }

            // How far out a piece lies on average, compared with everything else in the same places.
            List<int> Order(Dictionary<int, Field> fields)
            {
                var mean = new float[Angles, Rows];
                var count = new int[Angles, Rows];
                foreach (var f in fields.Values)
                    for (int a = 0; a < Angles; a++) for (int r = 0; r < Rows; r++) if (f.Has[a, r]) { mean[a, r] += f.Max[a, r]; count[a, r]++; }
                float Score(KeyValuePair<int, Field> pair)
                {
                    if (byId[pair.Key].Skin) return -10f;
                    if (byId[pair.Key].Lining) return -9f; // stands in for the skin: nothing moves it, and it moves nothing
                    if (body && LegShell(byId[pair.Key])) return -5f;
                    // On an arm or leg the long garment is underneath: cuffs, greaves and wraps go over sleeves and trousers.
                    if (!body) return -(byId[pair.Key].Max - byId[pair.Key].Min).magnitude;
                    float sum = 0f;
                    int cells = 0;
                    for (int a = 0; a < Angles; a++) for (int r = 0; r < Rows; r++) if (pair.Value.Has[a, r] && count[a, r] > 1) { sum += pair.Value.Max[a, r] - mean[a, r] / count[a, r]; cells++; }
                    float place = cells > 0 ? sum / cells : 0f;
                    if (Loose(byId[pair.Key])) return 1f + place;                              // a sash end hangs over everything
                    var size = byId[pair.Key].Max - byId[pair.Key].Min;
                    if (Band(byId[pair.Key])) return 0.5f + place;                             // a belt is tied over the skirts, however wide they are below
                    return byId[pair.Key].Skirt && size.y < 0.09f ? place + 0.035f : place;     // a hem trim sits on its own skirt
                }
                var order = fields.OrderBy(Score).Select(f => f.Key).ToList();
                if (!body) return order;
                // The average is misled by where a piece is long or wide elsewhere. Where two garments overlap, the one that was cut further out goes on later.
                bool Plain(int id) { var p = byId[id]; return !p.Skin && !p.Lining && !p.Fitted && !LegShell(p) && !Loose(p) && !Band(p); }
                bool Outside(int id, int other)
                {
                    float sum = 0f;
                    int cells = 0;
                    Field x = fields[id], y = fields[other];
                    for (int a = 0; a < Angles; a++) for (int r = 0; r < Rows; r++) if (x.Has[a, r] && y.Has[a, r]) { sum += x.Max[a, r] - y.Max[a, r]; cells++; }
                    return cells >= 12 && sum / cells > 0.001f;
                }
                for (int moves = 0; moves < 200; moves++)
                {
                    int from = -1, to = -1;
                    for (int i = 0; i < order.Count && from < 0; i++)
                        if (Plain(order[i]))
                            for (int j = order.Count - 1; j > i; j--)
                                if (Plain(order[j]) && Outside(order[i], order[j])) { from = i; to = j; break; }
                    if (from < 0) break;
                    int moved = order[from];
                    order.RemoveAt(from);
                    order.Insert(to, moved);
                }
                return order;
            }

            int Crossings(Dictionary<int, Field> fields, List<int> order)
            {
                int bad = 0;
                for (int o = 1; o < order.Count; o++)
                    for (int i = 0; i < o; i++)
                    {
                        Field outer = fields[order[o]], inner = fields[order[i]];
                        for (int a = 0; a < Angles; a++) for (int r = 0; r < Rows; r++)
                            if (outer.Has[a, r] && inner.Has[a, r] && inner.Max[a, r] > outer.Max[a, r] - 0.001f) bad++;
                    }
                return bad;
            }

            var measured = Measure();
            var sorted = Order(measured);
            before += Crossings(measured, sorted);
            var floor = new float[Angles, Rows];
            foreach (int id in sorted)
            {
                var piece = byId[id];
                var field = measured[id];
                if (piece.Lining || piece.Fitted) continue;
                if (!piece.Skin && !(body && LegShell(piece)))
                {
                    var need = new float[Angles, Rows];
                    for (int a = 0; a < Angles; a++) for (int r = 0; r < Rows; r++)
                        if (field.Has[a, r] && floor[a, r] > 0f) need[a, r] = Mathf.Clamp(floor[a, r] + Gap - (body ? Mathf.Max(field.Min[a, r], field.Max[a, r] - Thickness) : field.Min[a, r]), 0f, Loose(piece) ? 0.16f : MaxPush);
                    need = Widen(need);
                    // Per welded point, then evened out over the surface, so a piece bulges instead of tearing.
                    var wanted = new float[weldCount];
                    foreach (int i in piece.Verts)
                    {
                        if (!axis.Bones.Contains(weights[i].boneIndex0) || body && Mathf.Abs(v[i].x) > 0.36f) continue;
                        axis.Locate(v[i], out int a, out float along, out _, out _);
                        int r = Mathf.FloorToInt(along * Rows);
                        if (r >= 0 && r < Rows) wanted[welded[i]] = Mathf.Max(wanted[welded[i]], need[a, r]);
                    }
                    Even(wanted, piece, triangles, owner, welded);
                    foreach (int i in piece.Verts)
                    {
                        if (wanted[welded[i]] <= 0f) continue;
                        axis.Locate(v[i], out _, out _, out _, out var outward);
                        push[i] = outward * wanted[welded[i]];
                        v[i] += push[i];
                    }
                    field = Remeasure(axis, piece, v, weights, triangles, owner, body);
                    measured[id] = field;
                }
                for (int a = 0; a < Angles; a++) for (int r = 0; r < Rows; r++) if (field.Has[a, r]) floor[a, r] = Mathf.Max(floor[a, r], field.Max[a, r]);
            }
            after += Crossings(measured, sorted);

            // Inner faces well inside a closed outer layer never show, and cannot poke through when a joint bends.
            for (int s = 0; s < sorted.Count; s++)
            {
                var piece = byId[sorted[s]];
                if (piece.Skirt || piece.Fitted || piece.Skin && body) continue;
                foreach (int i in piece.Verts)
                {
                    if (!axis.Bones.Contains(weights[i].boneIndex0)) continue;
                    axis.Locate(v[i], out int a, out float along, out float radius, out _);
                    int r = Mathf.FloorToInt(along * Rows);
                    if (axis.Name.StartsWith("lowerarm") && along > 0.6f) continue; // you can look into a sleeve from the hand's end
                    for (int o = s + 1; o < sorted.Count; o++)
                    {
                        if (byId[sorted[o]].Skirt || !measured[sorted[o]].Covers(a, Mathf.Clamp(r, 0, Rows - 1), byId[sorted[o]].Made == ClothChains.Stuff.Plate ? PlateMargin : 2) || measured[sorted[o]].Min[a, Mathf.Clamp(r, 0, Rows - 1)] < radius) continue;
                        hidden.Add(i);
                        break;
                    }
                }
            }
        }

        /// <summary>A boss, a raised line or part of a face on a plate: small, and all of it moves as one.</summary>
        private static bool IsOrnament(Piece piece, BoneWeight[] weights)
        {
            var size = piece.Max - piece.Min;
            if (piece.Skin || piece.Rigid || piece.Skirt || piece.Cape || piece.Lid || piece.Lining || Mathf.Max(size.x, size.y, size.z) > 0.34f) return false;
            return piece.Verts.All(i => Same(weights[i], weights[piece.Verts[0]]));
        }

        /// <summary>An ornament is no layer of its own. It goes along, in one piece, with the surface it sits on.</summary>
        private static void Follow(List<Piece> pieces, Vector3[] v, Vector3[] start)
        {
            foreach (var piece in pieces.Where(p => p.Ornament))
            {
                Vector3 middle = (piece.Min + piece.Max) * 0.5f, moved = Vector3.zero;
                float nearest = 0.09f * 0.09f;
                foreach (var under in pieces.Where(p => !p.Ornament && !p.Skin && !p.Lining && !p.Rigid && p.Made != ClothChains.Stuff.Cloth))
                    foreach (int i in under.Verts)
                    {
                        float far = (start[i] - middle).sqrMagnitude;
                        if (far < nearest) { nearest = far; moved = v[i] - start[i]; }
                    }
                foreach (int i in piece.Verts) v[i] += moved;
            }
        }

        /// <summary>A hanging end of a sash: long, narrow, and in front of or behind the skirts.</summary>
        /// <summary>A belt or wide sash: low, all around the waist.</summary>
        private static bool Band(Piece piece)
        {
            var size = piece.Max - piece.Min;
            return !piece.Skirt && !piece.Skin && size.y < 0.17f && size.x > 0.24f && size.z > 0.18f && piece.Min.y > 0.9f && piece.Max.y < 1.22f;
        }

        private static bool Loose(Piece piece) => piece.Skirt && piece.Max.x - piece.Min.x < 0.12f && piece.Max.y - piece.Min.y > 0.15f;

        private static Field Remeasure(Axis axis, Piece piece, Vector3[] v, BoneWeight[] weights, int[][] triangles, int[] owner, bool body)
        {
            var field = new Field();
            foreach (var list in triangles)
                for (int i = 0; i < list.Length; i += 3)
                {
                    if (owner[list[i]] != piece.Id || !axis.Bones.Contains(weights[list[i]].boneIndex0) || !axis.Bones.Contains(weights[list[i + 1]].boneIndex0) || !axis.Bones.Contains(weights[list[i + 2]].boneIndex0)) continue;
                    Vector3 a = v[list[i]], b = v[list[i + 1]], c = v[list[i + 2]];
                    int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((b - a).magnitude, (c - a).magnitude, (c - b).magnitude) / 0.012f), 1, 10);
                    for (int p = 0; p <= n; p++)
                        for (int q = 0; q <= n - p; q++)
                        {
                            Vector3 at = a + (b - a) * ((float)p / n) + (c - a) * ((float)q / n);
                            if (body && Mathf.Abs(at.x) > 0.36f) continue;
                            axis.Locate(at, out int angle, out float along, out float radius, out _);
                            field.Add(angle, Mathf.FloorToInt(along * Rows), radius);
                        }
                }
            return field;
        }

        private static float[,] Widen(float[,] need)
        {
            var wide = new float[Angles, Rows];
            for (int a = 0; a < Angles; a++) for (int r = 0; r < Rows; r++)
                for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++)
                    if (r + j >= 0 && r + j < Rows) wide[a, r] = Mathf.Max(wide[a, r], need[(a + i + Angles) % Angles, r + j]);
            return wide;
        }

        private static void Even(float[] wanted, Piece piece, int[][] triangles, int[] owner, int[] welded)
        {
            var links = new HashSet<(int, int)>();
            foreach (var list in triangles)
                for (int i = 0; i < list.Length; i += 3)
                {
                    if (owner[list[i]] != piece.Id) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int a = welded[list[i + k]], b = welded[list[i + (k + 1) % 3]];
                        if (a != b) links.Add(a < b ? (a, b) : (b, a));
                    }
                }
            for (int pass = 0; pass < 6; pass++)
            {
                var sum = new Dictionary<int, (float total, int count)>();
                foreach (var (a, b) in links)
                {
                    sum.TryGetValue(a, out var x);
                    sum[a] = (x.total + wanted[b], x.count + 1);
                    sum.TryGetValue(b, out var y);
                    sum[b] = (y.total + wanted[a], y.count + 1);
                }
                foreach (var pair in sum) wanted[pair.Key] = Mathf.Max(wanted[pair.Key], pair.Value.total / pair.Value.count);
            }
        }

        // ---- hanging clothes
        private static void Hang(GameObject model, List<Piece> pieces, Vector3[] v, BoneWeight[] weights, List<Transform> bones, List<Matrix4x4> binds,
            Matrix4x4 toWorld, Func<string, Vector3> bone, string[] names, StringBuilder log)
        {
            foreach (var old in model.GetComponents<ClothChains>()) UnityEngine.Object.DestroyImmediate(old);
            var original = (BoneWeight[])weights.Clone();
            float LegRadius(string from, string to, float t0, float t1)
            {
                Vector3 a = bone(from), d = bone(to) - a;
                int index = Array.IndexOf(names, from);
                var found = pieces.Where(p => !p.Skirt && !p.Cape).SelectMany(p => p.Verts).Where(i => original[i].boneIndex0 == index).Select(i =>
                {
                    float t = Vector3.Dot(v[i] - a, d) / d.sqrMagnitude;
                    return t < t0 || t > t1 ? -1f : (v[i] - a - d * t).magnitude;
                }).Where(r => r > 0f).OrderBy(r => r).ToArray();
                return found.Length > 0 ? found[(int)(found.Length * 0.96f)] : 0.07f;
            }
            Transform Find(string name) => HeroRig.Find(model.transform, name);
            ClothChains.Limb Limb(string from, string to) => new ClothChains.Limb
            {
                A = Find(from), B = Find(to), RadiusA = Mathf.Min(0.125f, LegRadius(from, to, 0.15f, 0.5f)), RadiusB = Mathf.Min(0.11f, LegRadius(from, to, 0.55f, 0.98f))
            };
            var legs = new[] { Limb("thigh_l", "calf_l"), Limb("thigh_r", "calf_r"), Limb("calf_l", "foot_l"), Limb("calf_r", "foot_r") };

            var skirts = pieces.Where(p => p.Skirt).ToList();
            if (skirts.Count > 0) Chains(model, skirts, true, Find("pelvis"), bone("pelvis"), 1.0f, legs, v, weights, bones, binds, toWorld, log);
            var capes = pieces.Where(p => p.Cape).ToList();
            if (capes.Count == 0) return;
            var back = new ClothChains.Limb { A = Find("pelvis"), B = Find("spine_03"), RadiusA = 0.17f, RadiusB = 0.15f };
            Chains(model, capes, false, Find("spine_03"), bone("spine_03"), bone("spine_03").y + 0.02f, legs.Append(back).ToArray(), v, weights, bones, binds, toWorld, log);
        }

        private static void Chains(GameObject model, List<Piece> hanging, bool ring, Transform anchor, Vector3 centre, float top, ClothChains.Limb[] limbs,
            Vector3[] v, BoneWeight[] weights, List<Transform> bones, List<Matrix4x4> binds, Matrix4x4 toWorld, StringBuilder log)
        {
            var verts = hanging.SelectMany(p => p.Verts).ToArray();
            float hem = verts.Min(i => v[i].y);
            int chains = ring ? ChainCount : 5, segments = Mathf.Clamp(Mathf.RoundToInt((top - hem) / 0.09f), 3, 7);
            float width = ring ? 0f : verts.Max(i => Mathf.Abs(v[i].x));
            float Column(Vector3 p) => ring ? Mathf.Repeat(Mathf.Atan2(p.x, p.z - centre.z) / (Mathf.PI * 2f), 1f) * chains
                : Mathf.InverseLerp(-width, width, p.x) * (chains - 1);
            float Row(Vector3 p) => (top - p.y) / (top - hem) * segments;
            // Every chain runs through the middle of the cloth around it.
            var node = new Vector3[chains * (segments + 1)];
            var depth = new float[node.Length];
            for (int c = 0; c < chains; c++)
                for (int n = 0; n <= segments; n++)
                {
                    float y = Mathf.Lerp(top, hem, (float)n / segments);
                    float angle = c * Mathf.PI * 2f / chains;
                    var way = ring ? new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) : Vector3.back;
                    float x = ring ? 0f : Mathf.Lerp(-width, width, c / (chains - 1f)) * Mathf.Lerp(0.6f, 1f, (float)n / segments);
                    float Out(Vector3 p) => ring ? new Vector2(p.x - centre.x, p.z - centre.z).magnitude : centre.z - p.z;
                    float Far(Vector3 p)
                    {
                        float column = Mathf.Abs(Column(p) - c);
                        if (ring) column = Mathf.Min(column, chains - column);
                        return column * 0.08f + Mathf.Abs(p.y - y);
                    }
                    var near = verts.OrderBy(i => Far(v[i])).Take(24).Select(i => Out(v[i])).OrderBy(r => r).ToArray();
                    float middle = near.Average();
                    node[c * (segments + 1) + n] = new Vector3(ring ? centre.x : x, y, centre.z) + way * middle;
                    depth[c * (segments + 1) + n] = Mathf.Clamp(middle - near[0], 0f, 0.05f) + 0.022f;
                }

            var cloth = model.AddComponent<ClothChains>();
            cloth.Nodes = new Transform[node.Length];
            cloth.Rest = new Vector3[node.Length];
            cloth.Depth = depth;
            cloth.Segments = segments;
            cloth.Ring = ring;
            cloth.Anchor = anchor;
            cloth.Limbs = limbs;
            cloth.Down = Quaternion.Inverse(anchor.rotation) * -model.transform.up;
            cloth.Freedom = ring ? 1f : 1.7f;
            cloth.Made = new ClothChains.Stuff[node.Length];
            if (!ring) cloth.Under = model.GetComponents<ClothChains>().FirstOrDefault(c => c != cloth && c.Ring);
            cloth.RestSides = new Vector3[node.Length * limbs.Length];
            for (int i = 0; i < node.Length; i++)
                for (int l = 0; l < limbs.Length; l++)
                {
                    Vector3 a = limbs[l].A.position, axis = (limbs[l].B.position - a).normalized, away = model.transform.TransformPoint(node[i]) - a;
                    away -= axis * Vector3.Dot(away, axis);
                    // Mostly front or back: a leg lifts and swings that way, and cloth between the legs must not be pushed across.
                    away.x *= Mathf.Abs(away.z) > 0.06f ? 0.35f : 1f;
                    cloth.RestSides[i * limbs.Length + l] = Quaternion.Inverse(limbs[l].A.rotation) * away.normalized;
                }
            for (int i = 0; i < node.Length; i++)
            {
                // The hardest layer around a node leads. Tassels, trims and sash ends hang on it and do not count.
                foreach (var piece in hanging)
                {
                    if (piece.Made <= cloth.Made[i] || Loose(piece) || piece.Max.y - piece.Min.y < 0.09f) continue;
                    if (piece.Verts.Any(j => Mathf.Abs(v[j].y - node[i].y) < 0.05f && (v[j] - node[i]).sqrMagnitude < 0.0081f)) cloth.Made[i] = piece.Made;
                }
            }
            log.Append("; " + string.Join(" ", cloth.Made.GroupBy(m => m).Select(g => g.Key + ":" + g.Count())));
            int first = bones.Count;
            var index = new int[node.Length];
            for (int c = 0; c < chains; c++)
                for (int n = 0; n <= segments; n++)
                {
                    int i = c * (segments + 1) + n;
                    var t = new GameObject((ring ? "skirt_" : "cape_") + c.ToString("00") + "_" + n).transform;
                    t.SetParent(n == 0 ? anchor : cloth.Nodes[i - 1], false);
                    t.SetPositionAndRotation(model.transform.TransformPoint(node[i]), model.transform.rotation);
                    cloth.Nodes[i] = t;
                    cloth.Rest[i] = anchor.InverseTransformPoint(t.position);
                    if (n == segments) continue;
                    index[i] = bones.Count;
                    bones.Add(t);
                    binds.Add(t.worldToLocalMatrix * toWorld);
                }
            int fixedBone = bones.IndexOf(anchor);
            foreach (int i in verts)
            {
                float column = Column(v[i]), row = Row(v[i]) - 0.5f;
                int c0 = Mathf.FloorToInt(column), c1 = ring ? (c0 + 1) % chains : Mathf.Min(c0 + 1, chains - 1);
                float side = column - c0;
                c0 = ring ? c0 % chains : Mathf.Clamp(c0, 0, chains - 1);
                int n0 = Mathf.FloorToInt(row);
                float drop = row - n0;
                int Slot(int c, int n) => n < 0 ? fixedBone : index[c * (segments + 1) + Mathf.Min(n, segments - 1)];
                var parts = new Dictionary<int, float>();
                void Add(int b, float w) { parts.TryGetValue(b, out float have); parts[b] = have + w; }
                Add(Slot(c0, n0), (1f - side) * (1f - drop));
                Add(Slot(c1, n0), side * (1f - drop));
                Add(Slot(c0, n0 + 1), (1f - side) * drop);
                Add(Slot(c1, n0 + 1), side * drop);
                var best = parts.OrderByDescending(p => p.Value).Take(4).Concat(Enumerable.Repeat(new KeyValuePair<int, float>(0, 0f), 4)).ToArray();
                float total = best.Take(4).Sum(p => p.Value);
                weights[i] = new BoneWeight
                {
                    boneIndex0 = best[0].Key, weight0 = best[0].Value / total, boneIndex1 = best[1].Key, weight1 = best[1].Value / total,
                    boneIndex2 = best[2].Key, weight2 = best[2].Value / total, boneIndex3 = best[3].Key, weight3 = best[3].Value / total
                };
            }
            log.Append($"; {(ring ? "skirt" : "cape")} {chains}x{segments}, hem {hem:0.00} m, {bones.Count - first} bones");
        }
    }
}
