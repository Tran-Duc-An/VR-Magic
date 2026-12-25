using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using LHAN.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LHAN.EditorTools
{
    /// <summary>Measures outfits on the real animations: which skin shows, what can be seen through, and how much hanging cloth shakes.</summary>
    public static class OutfitLab
    {
        public static readonly string[] Parts = { "cloth", "head", "hand", "forearm", "upperarm", "torso", "thigh", "calf", "foot", "lining" };
        public static readonly string[] Poses = { "Guard_1H@0.2:0:0", "Guard_1H@0.1:0:3.6", "Guard_1H@0.35:0:3.6", "Guard_1H@0.6:0:3.6", "Guard_1H@0.85:0:3.6", "Guard_1H@0.3:2.5:0", "Guard_1H@0.3:0:-2.5", "Duck_1H@0.5", "Block_1H@0.5", "Jump@0.5" };

        public static string[] Prefabs(string filter = "") => new[] { "Heroes", "Enemies", "Bosses", "NPC", "Campaign" }.Select(f => "Assets/LHAN/Prefabs/" + f).Where(Directory.Exists)
            .SelectMany(f => Directory.GetFiles(f, "*.prefab")).Select(p => p.Replace('\\', '/')).Where(p => p.Contains(filter))
            .Where(p => { var a = AssetDatabase.LoadAssetAtPath<GameObject>(p); return a != null && a.GetComponentInChildren<SkinnedMeshRenderer>(true) != null && a.GetComponentInChildren<Animator>(true) != null; }).ToArray();

        // ---- skin
        private static int Part(string material, string bone)
        {
            if (material == "P_cloth_3A332E_0_1") return 9;
            if (!material.StartsWith("T_Body")) return 0;
            if (bone.StartsWith("Head") || bone.StartsWith("neck")) return 1;
            if (bone.StartsWith("lowerarm")) return 3;
            if (bone.StartsWith("upperarm") || bone.StartsWith("clavicle")) return 4;
            if (bone.StartsWith("spine") || bone.StartsWith("pelvis")) return 5;
            if (bone.StartsWith("thigh")) return 6;
            if (bone.StartsWith("calf")) return 7;
            if (bone.StartsWith("foot") || bone.StartsWith("ball")) return 8;
            return 2;
        }

        /// <summary>Per prefab and pose: percent of the figure per body part, then see-through percent (last), each the worst of six views.</summary>
        public static Dictionary<string, float[][]> Skin(string[] prefabs, string[] poses, int width = 220, string save = null)
        {
            var result = new Dictionary<string, float[][]>();
            var scene = EditorSceneManager.NewPreviewScene();
            var target = new RenderTexture(width, Mathf.RoundToInt(width * 1.3f), 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point };
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true);
            var check = new Material(Shader.Find("Hidden/LHAN/HoleCheck"));
            var solid = new Material(check);
            solid.SetFloat("_Solid", 1f);
            Color[] Shoot(Camera from, float cull)
            {
                check.SetFloat("_Cull", cull);
                from.Render();
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                return picture.GetPixels();
            }
            var paint = new[] { Color.grey, new Color(.95f, .8f, .7f), new Color(1f, .7f, .5f), Color.yellow, Color.red, Color.magenta, Color.blue, Color.cyan, Color.green, new Color(.2f, .15f, .1f), Color.white };
            try
            {
                var camera = new GameObject("Camera").AddComponent<Camera>();
                SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
                camera.scene = scene;
                camera.orthographic = true;
                camera.orthographicSize = 1.1f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.targetTexture = target;
                foreach (var path in prefabs)
                {
                    var instance = Spawn(path, scene, out var animator);
                    var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>();
                    foreach (var rigid in instance.GetComponentsInChildren<Renderer>()) if (!(rigid is SkinnedMeshRenderer)) rigid.enabled = false;
                    var ids = skins.Select(PartIds).ToArray();
                    var rows = new float[poses.Length][];
                    var sheet = save != null ? new Texture2D(target.width * 6, target.height * poses.Length, TextureFormat.RGB24, false) : null;
                    for (int q = 0; q < poses.Length; q++)
                    {
                        var row = rows[q] = new float[Parts.Length + 1];
                        Pose(instance, animator, poses[q]);
                        var copies = new List<GameObject>();
                        for (int s = 0; s < skins.Length; s++)
                        {
                            skins[s].enabled = false;
                            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                            skins[s].BakeMesh(mesh, true);
                            mesh.SetUVs(3, ids[s]);
                            var copy = new GameObject("Baked", typeof(MeshFilter), typeof(MeshRenderer));
                            SceneManager.MoveGameObjectToScene(copy, scene);
                            copy.transform.SetPositionAndRotation(skins[s].transform.position, skins[s].transform.rotation);
                            copy.transform.localScale = skins[s].transform.lossyScale;
                            copy.GetComponent<MeshFilter>().sharedMesh = mesh;
                            copy.GetComponent<MeshRenderer>().sharedMaterials = skins[s].sharedMaterials.Select(m => m != null && (m.name.StartsWith("T_Hair") || m.name.StartsWith("T_Eye")) ? solid : check).ToArray();
                            copies.Add(copy);
                        }
                        for (int view = 0; view < 6; view++)
                        {
                            camera.transform.rotation = Quaternion.Euler(view % 2 == 0 ? 28f : 10f, 180f + view * 60f, 0f);
                            camera.transform.position = Vector3.up * 0.95f - camera.transform.forward * 6f;
                            var any = Shoot(camera, 0f);
                            var outside = Shoot(camera, 2f);
                            var count = new int[Parts.Length + 1];
                            int all = 0;
                            var shown = sheet != null ? new Color[any.Length] : null;
                            for (int p = 0; p < any.Length; p++)
                            {
                                if (any[p].b < 0.5f) continue;
                                all++;
                                bool hole = any[p].r > 0.5f && (outside[p].b < 0.5f || outside[p].g - any[p].g > 0.003f);
                                int part = hole ? Parts.Length : Mathf.Clamp(Mathf.RoundToInt(any[p].a), 0, Parts.Length - 1);
                                count[part]++;
                                if (shown != null) shown[p] = paint[part] * Mathf.Lerp(1.15f, 0.55f, Mathf.InverseLerp(0.57f, 0.63f, any[p].g));
                            }
                            for (int k = 0; k < count.Length; k++) row[k] = Mathf.Max(row[k], 100f * count[k] / Mathf.Max(1, all));
                            if (sheet != null) sheet.SetPixels(view * target.width, (poses.Length - 1 - q) * target.height, target.width, target.height, shown);
                        }
                        foreach (var copy in copies) { UnityEngine.Object.DestroyImmediate(copy.GetComponent<MeshFilter>().sharedMesh); UnityEngine.Object.DestroyImmediate(copy); }
                    }
                    result[Path.GetFileNameWithoutExtension(path)] = rows;
                    if (sheet != null) { File.WriteAllBytes(save + "/skin_" + Path.GetFileNameWithoutExtension(path) + ".png", sheet.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(sheet); }
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }
            finally
            {
                RenderTexture.active = null;
                EditorSceneManager.ClosePreviewScene(scene);
                foreach (var o in new UnityEngine.Object[] { picture, check, solid }) UnityEngine.Object.DestroyImmediate(o);
                target.Release();
            }
            return result;
        }

        private static List<Vector2> PartIds(SkinnedMeshRenderer skin)
        {
            var mesh = skin.sharedMesh;
            var names = skin.bones.Select(b => b.name).ToArray();
            var weights = mesh.boneWeights;
            var id = new Vector2[mesh.vertexCount];
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                string material = s < skin.sharedMaterials.Length && skin.sharedMaterials[s] != null ? skin.sharedMaterials[s].name : "";
                foreach (int i in mesh.GetTriangles(s)) id[i] = new Vector2(Part(material, names[weights[i].boneIndex0]), 0f);
            }
            return id.ToList();
        }

        private static GameObject Spawn(string path, Scene scene, out Animator animator)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            animator = instance.GetComponentInChildren<Animator>();
            return instance;
        }

        private static void Pose(GameObject instance, Animator animator, string pose)
        {
            var parts = pose.Split('@');
            var numbers = parts[1].Split(':').Select(n => float.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            animator.Rebind();
            if (numbers.Length > 1) { animator.SetFloat("MoveX", numbers[1]); animator.SetFloat("MoveZ", numbers[2]); }
            CharacterSheet.MoveInto(instance, animator, parts[0], numbers[0]);
        }

        // ---- shake
        /// <summary>When set, Shake writes the front hem and both legs of every frame here, in centimetres from the hips.</summary>
        public static StringBuilder Trace;

        /// <summary>
        /// Plays a scenario and returns, in millimetres as seen from the body: the mean and the 99th percentile of how far a hem node is off the
        /// straight line between the frames before and after it (shake), the same for the knee as a yardstick, and the deepest node in a leg.
        /// </summary>
        public static float[] Shake(string path, string scenario, float fps, bool uneven)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var body = Spawn(path, scene, out var animator);
                var cloths = body.GetComponentsInChildren<ClothChains>();
                if (cloths.Length == 0) return null;
                animator.Rebind();
                animator.Play("Guard_1H", 0, 0f);
                animator.Update(0f);
                foreach (var c in cloths) c.HangFor(0);
                var random = new System.Random(7);
                var track = new List<Vector3[]>();
                var knees = new List<Vector3>();
                var feet = new List<Vector3>();
                float time = 0f, deep = 0f, moveX = 0f, moveZ = 0f, yaw = 0f;
                Vector3 at = Vector3.zero;
                bool struck = false;
                while (time < 4f)
                {
                    float dt = 1f / fps * (uneven ? 0.75f + 0.5f * (float)random.NextDouble() : 1f);
                    time += dt;
                    float wantX = 0f, wantZ = 0f, spin = 0f;
                    if (scenario == "run") wantZ = 3.6f;
                    if (scenario == "stopgo") wantZ = Mathf.Repeat(time, 1.2f) < 0.6f ? 3.6f : 0f;
                    if (scenario == "strafe") wantX = Mathf.Repeat(time, 1.4f) < 0.7f ? 2.5f : -2.5f;
                    if (scenario == "turn") { wantZ = 2f; spin = Mathf.Repeat(time, 1f) < 0.5f ? 360f : -360f; }
                    if (scenario == "attack" && time > 0.5f && Mathf.Repeat(time, 1.1f) < 0.55f != struck) { struck = !struck; if (struck) animator.CrossFadeInFixedTime(animator.HasState(0, Animator.StringToHash("Slash_1H")) ? "Slash_1H" : "Dash_L", 0.08f, 0); }
                    moveX = Mathf.MoveTowards(moveX, wantX, 16f * dt);
                    moveZ = Mathf.MoveTowards(moveZ, wantZ, 16f * dt);
                    animator.SetFloat("MoveX", moveX);
                    animator.SetFloat("MoveZ", moveZ);
                    yaw += spin * dt;
                    body.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    at += body.transform.rotation * new Vector3(moveX, 0f, moveZ) * dt;
                    body.transform.position = at;
                    animator.Update(dt);
                    foreach (var c in cloths) c.Advance(dt);
                    if (time < 0.5f) continue;
                    track.Add(cloths.SelectMany(c => Enumerable.Range(0, c.Nodes.Length).Where(i => i % (c.Segments + 1) == c.Segments - 1).Select(i => c.Anchor.InverseTransformPoint(c.Nodes[i].position + c.Nodes[i].rotation * Vector3.down * 0.09f) * c.Anchor.lossyScale.x)).ToArray());
                    if (Trace != null && time > 1.5f && time < 2.3f)
                    {
                        Vector3 In(Vector3 q) => Quaternion.Inverse(body.transform.rotation) * (q - cloths[0].Anchor.position) * 100f;
                        string Say(Vector3 q) => $"{q.x,5:0}{q.y,5:0}{q.z,5:0}";
                        var c = cloths[0];
                        Trace.AppendLine($"{time:0.000} | " + string.Join(" | ", new[] { 14, 15, 0, 1, 2 }.Select(k => Say(In(c.Nodes[k * (c.Segments + 1) + c.Segments].position)))) + " || " + string.Join(" | ", new[] { 0, 2 }.Select(l => Say(In(c.Limbs[l].B.position)))) + " || " + string.Join(" | ", new[] { 1, 3 }.Select(l => Say(In(c.Limbs[l].B.position)))));
                    }
                    knees.Add(cloths[0].Anchor.InverseTransformPoint(cloths[0].Limbs[0].B.position) * cloths[0].Anchor.lossyScale.x);
                    feet.Add(cloths[0].Anchor.InverseTransformPoint(cloths[0].Limbs[2].B.position) * cloths[0].Anchor.lossyScale.x);
                    deep = Mathf.Max(deep, cloths.Max(c => c.WorstDepthInLegs()));
                }
                var off = new List<float>();
                for (int f = 1; f + 1 < track.Count; f++) for (int n = 0; n < track[f].Length; n++) off.Add((track[f][n] - (track[f - 1][n] + track[f + 1][n]) * 0.5f).magnitude * 1000f);
                off.Sort();
                float knee = Enumerable.Range(1, knees.Count - 2).Average(f => (knees[f] - (knees[f - 1] + knees[f + 1]) * 0.5f).magnitude * 1000f);
                var foot = Enumerable.Range(1, feet.Count - 2).Select(f => (feet[f] - (feet[f - 1] + feet[f + 1]) * 0.5f).magnitude * 1000f).OrderBy(d => d).ToArray();
                return new[] { off.Average(), off[(int)(off.Count * 0.99f)], knee, foot[(int)(foot.Length * 0.99f)], deep * 1000f, Kick(track, cloths[0].Segments) };
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        /// <summary>
        /// How far the hem has ridden up, in centimetres above where it hangs at rest: mean of the front, sides and back every tenth of a
        /// second while the figure starts to run. A skirt lifts over a knee and must come down again.
        /// </summary>
        public static string Ride(string path) => string.Join("  ", RideUp(path).Select(r => $"{r.x:0}/{r.y:0}/{r.z:0}"));

        public static List<Vector3> RideUp(string path)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var body = Spawn(path, scene, out var animator);
                var cloth = body.GetComponentsInChildren<ClothChains>().FirstOrDefault(c => c.Ring);
                if (cloth == null) return new List<Vector3>();
                animator.Rebind();
                animator.Play("Guard_1H", 0, 0f);
                animator.Update(0f);
                cloth.HangFor(60);
                float[] Hem() => Enumerable.Range(0, cloth.Chains).Select(c => cloth.Nodes[c * (cloth.Segments + 1) + cloth.Segments].position.y - cloth.Anchor.position.y).ToArray();
                var rest = Hem();
                var result = new List<Vector3>();
                float speed = 0f;
                for (int f = 1; f <= 180; f++)
                {
                    speed = Mathf.MoveTowards(speed, 3.6f, 16f / 60f);
                    animator.SetFloat("MoveZ", speed);
                    body.transform.position += Vector3.forward * (speed / 60f);
                    animator.Update(1f / 60f);
                    cloth.Advance(1f / 60f);
                    if (f % 6 != 0) continue;
                    var up = Hem().Select((y, i) => (y - rest[i]) * 100f).ToArray();
                    float Mean(System.Func<float, bool> side) => up.Where((_, c) => side(Mathf.Cos(c * Mathf.PI * 2f / up.Length))).Average();
                    result.Add(new Vector3(Mean(k => k > 0.7f), Mean(k => Mathf.Abs(k) <= 0.7f), Mean(k => k < -0.7f)));
                }
                return result;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        /// <summary>Which row of the cloth the worst jump is in, and which chain, as chain + frame / 1000.</summary>
        private static float Kick(List<Vector3[]> track, int segments)
        {
            float worst = 0f, where = 0f;
            for (int f = 1; f + 1 < track.Count; f++) for (int n = 0; n < track[f].Length; n++)
            {
                float off = (track[f][n] - (track[f - 1][n] + track[f + 1][n]) * 0.5f).magnitude;
                if (off > worst) { worst = off; where = n + f / 1000f; }
            }
            return where;
        }

        /// <summary>Applies new models and rig code to every prefab that holds a character, as the build menus do.</summary>
        private static void Rebuild(string folder, string jobs)
        {
            var lines = new List<string>();
            Application.LogCallback hear = (message, _, type) => { if (type == LogType.Error || type == LogType.Exception || message.Contains("[LHAN] Clothes")) lines.Add(message); };
            Application.logMessageReceived += hear;
            if (jobs.Contains("import")) CharacterFactory.ImportAll();
            if (jobs.Contains("buildall")) PrefabFactory.RebuildAll(); else PrefabFactory.RebuildHeroes();
            AssetDatabase.SaveAssets();
            Application.logMessageReceived -= hear;
            File.WriteAllLines(folder + "/rebuild.txt", lines);
        }

        // ---- command line: -executeMethod LHAN.EditorTools.OutfitLab.Go, folder in OUTFIT_OUT, jobs in OUTFIT_JOBS
        public static void Go()
        {
            string folder = Environment.GetEnvironmentVariable("OUTFIT_OUT"), jobs = Environment.GetEnvironmentVariable("OUTFIT_JOBS") ?? "skin,shake,sheet", filter = Environment.GetEnvironmentVariable("OUTFIT_FILTER") ?? "";
            int code = 0;
            try
            {
                Directory.CreateDirectory(folder);
                if (jobs.Contains("build")) Rebuild(folder, jobs);
                var prefabs = Prefabs(filter);
                var text = new StringBuilder();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                if (jobs.Contains("skin"))
                {
                    var skin = Skin(prefabs, Poses, 160, folder);
                    text.AppendLine("SKIN max over poses, percent of figure\n" + "name".PadRight(18) + string.Join(" ", Parts.Skip(1).Append("SEETHRU").Select(p => p.PadLeft(8))));
                    foreach (var pair in skin) text.AppendLine(pair.Key.PadRight(18) + string.Join(" ", Enumerable.Range(1, Parts.Length).Select(k => pair.Value.Max(r => r[k]).ToString("0.00").PadLeft(8))));
                    text.AppendLine("took " + clock.Elapsed.TotalSeconds.ToString("0") + " s");
                }
                if (jobs.Contains("trace"))
                {
                    Trace = new StringBuilder();
                    foreach (var path in prefabs) { Trace.AppendLine(path + "  hem 14 15 0 1 2 || left knee foot || right knee foot"); Shake(path, "run", 60f, false); }
                    text.Append(Trace);
                    Trace = null;
                }
                if (jobs.Contains("hem")) foreach (var path in prefabs) text.AppendLine(Path.GetFileNameWithoutExtension(path).PadRight(18) + Ride(path));
                if (jobs.Contains("shake"))
                {
                    text.AppendLine("SHAKE mm: mean / p99 / knee mean / foot p99 / depth in leg / worst chain.frame");
                    foreach (var path in prefabs.Where(p => new[] { "h_knight", "v_ly.", "v_bau", "b_rattlebones", "v_trinh_lord", "v_le_guard" }.Any(p.Contains)))
                        foreach (var scenario in new[] { "idle", "run", "stopgo", "strafe", "turn", "attack" })
                            text.AppendLine(Path.GetFileNameWithoutExtension(path).PadRight(16) + scenario.PadRight(8) + string.Join("   ", new[] { (60f, false), (110f, true) }
                                .Select(m => { var r = Shake(path, scenario, m.Item1, m.Item2); return r == null ? "-" : $"{m.Item1}{(m.Item2 ? "~" : " ")}: {r[0]:0.00} {r[1]:0.0} {r[2]:0.00} {r[3]:0.0} {r[4]:0} {r[5]:0.000}"; })));
                    text.AppendLine("took " + clock.Elapsed.TotalSeconds.ToString("0") + " s");
                }
                if (jobs.Contains("sheet"))
                    for (int i = 0; i < prefabs.Length; i += 6)
                        foreach (var (name, yaw) in new[] { ("front", 205f), ("back", 25f) })
                            CharacterSheet.Render(prefabs.Skip(i).Take(6).ToArray(), new[] { "Guard_1H@0.2:0:0", "Guard_1H@0.1:0:3.6", "Guard_1H@0.6:0:3.6", "Duck_1H@0.5", "Block_1H@0.5" }, $"{folder}/sheet{i / 6}_{name}.png", 260, yaw, 1.05f);
                text.AppendLine("total " + clock.Elapsed.TotalSeconds.ToString("0") + " s");
                File.WriteAllText(folder + "/report_" + jobs.Replace(',', '_') + ".txt", text.ToString());
            }
            catch (Exception e) { Debug.LogException(e); File.WriteAllText(folder + "/error.txt", e.ToString()); code = 1; }
            EditorApplication.Exit(code);
        }
    }
}
