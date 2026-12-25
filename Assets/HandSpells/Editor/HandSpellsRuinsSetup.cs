using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CyclingToWalking.HandSpells.EditorTools
{
    /// <summary>
    /// The ruins scene: a collapsed gothic chapel at dusk with cold mist, wet ground, training
    /// dummies and armor, and the realistic spell look. Rebuilding replaces the scene; materials
    /// and the post profile are created once and then left to the Inspector.
    /// </summary>
    public static class HandSpellsRuinsSetup
    {
        public const string ScenePath = "Assets/HandSpells/Scenes/HandSpellRuins.unity";
        private const string Art = "Assets/HandSpells/Art";
        private const string Models = Art + "/Models";
        private const string Env = "Assets/Environment";
        private const string EnvMats = Env + "/Scenarios/Materials";
        private const string LibraryPath = "Assets/HandSpells/Data/VfxLibraryRealistic.asset";

        [MenuItem("Tools/Hand Spells/Build Ruins Scene")]
        public static void BuildRuinsScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[HandSpells] Stop play mode before building the ruins scene.");
                return;
            }
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogError("[HandSpells] Save or discard changes in the open scene(s) first; " +
                                   "building the ruins scene replaces the open scene.");
                    return;
                }

            ImportSettings();
            // New scene first: assets loaded before it would be unloaded again.
            HandSpellsSetup.EnsureFolder("Assets/HandSpells/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var lib = HandSpellsSetup.CreateDefaultAssets();
            var vfx = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            if (vfx == null)
            {
                Debug.LogError("[HandSpells] Missing " + LibraryPath);
                return;
            }

            var cam = Camera.main;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.Euler(3f, 0f, 0f));
            cam.fieldOfView = 70f;
            cam.allowHDR = true;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 250f;
            var camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            Lighting();
            var world = new GameObject("Ruins");
            Ground(world);
            Architecture(world);
            Scatter(world);
            Targets();
            Atmosphere();

            var volume = new GameObject("PostFX").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = PostProfile();

            HandSpellsSetup.BuildRig(lib, cam, vfx);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[HandSpells] Scene built: " + ScenePath);
        }

        // Cost notes: the camera draws the scene twice (SSAO depth-normals, then colour) and the key light
        // once per cascade, so triangles are cut with lighter meshes, mesh LODs and by letting only the
        // things whose shadow falls on the court cast one. The URP assets are shared and stay as they are.

        private const string FarCliffPath = Models + "/RockFace/RockFace_Far.fbx";

        private static void ImportSettings()
        {
            foreach (var path in new[]
                     {
                         Models + "/GothicChapel/GothicChapel.fbx", Models + "/StoneArches/StoneArches.fbx",
                         Models + "/DeadTree/DeadTree.fbx", Models + "/KingArmor/KingArmor.fbx"
                     })
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                if (importer.generateMeshLods) continue;
                importer.generateMeshLods = true;
                importer.SaveAndReimport();
            }

            var far = (ModelImporter)AssetImporter.GetAtPath(FarCliffPath);
            if (far.importNormals == ModelImporterNormals.Calculate) return;
            far.importNormals = ModelImporterNormals.Calculate; // the decimated mesh needs its edges smoothed
            far.normalSmoothingAngle = 80f;
            far.materialImportMode = ModelImporterMaterialImportMode.None;
            far.importAnimation = false;
            far.SaveAndReimport();
        }

        private static void NoShadows(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void Lod(Transform t, short level)
        {
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) r.forceMeshLod = level;
        }

        private static void Lighting()
        {
            var sun = Object.FindAnyObjectByType<Light>();
            sun.name = "Key Light";
            sun.transform.rotation = Quaternion.Euler(38f, 32f, 0f);
            sun.color = new Color(0.62f, 0.72f, 0.95f);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;

            // Ambient: the overcast sky's gradient, taken down to dusk.
            RenderSettings.skybox = Sky();
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.34f, 0.4f, 0.57f);
            RenderSettings.ambientEquatorColor = new Color(0.26f, 0.27f, 0.34f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.105f, 0.095f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.03f;
            RenderSettings.fogColor = new Color(0.17f, 0.2f, 0.275f);
        }

        private static Material Sky()
        {
            const string path = Art + "/HS_SkyDusk.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Skybox/Panoramic"));
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture>(Art + "/Sky/overcast_soil_puresky_4k.hdr"));
            m.SetColor("_Tint", new Color(0.36f, 0.42f, 0.58f));
            m.SetFloat("_Exposure", 0.62f);
            m.SetFloat("_Rotation", 40f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material GroundMaterial()
        {
            const string path = Art + "/HS_RuinsGround.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("HandSpells/Ruins Ground"));
            var earth = AssetDatabase.LoadAssetAtPath<Material>(EnvMats + "/Surface_forest_ground_04_8_12.mat");
            var stone = AssetDatabase.LoadAssetAtPath<Material>(EnvMats + "/Surface_grey_stone_path_1_1.mat");
            m.SetTexture("_EarthMap", earth.GetTexture("_BaseMap"));
            m.SetTexture("_EarthBump", earth.GetTexture("_BumpMap"));
            m.SetTexture("_StoneMap", stone.GetTexture("_BaseMap"));
            m.SetTexture("_StoneBump", stone.GetTexture("_BumpMap"));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static void Ground(GameObject world)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(world.transform, false);
            ground.transform.localScale = new Vector3(12f, 1f, 12f);
            var r = ground.GetComponent<MeshRenderer>();
            r.sharedMaterial = GroundMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            ground.isStatic = true;

            // Gameplay puddles: lightning conducts and ice freezes there.
            var puddles = new GameObject("Puddles");
            puddles.transform.SetParent(world.transform, false);
            HandSpellsSetup.PuddleAt(puddles, new Vector3(-2.6f, 0f, 9.4f), 1.2f);
            HandSpellsSetup.PuddleAt(puddles, new Vector3(2.8f, 0f, 10.6f), 1.3f);
        }

        /// <summary>A model prefab with its front turned by <paramref name="yaw"/>, sunk into the ground, solid.</summary>
        private static Transform Model(GameObject parent, string name, Vector3 pos, float yaw, float scale = 1f,
            float sink = 0.1f, bool solid = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{name}/{name}.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            var b = HandSpellsSetup.WorldBounds(go.transform);
            go.transform.position += Vector3.down * (b.min.y + sink);
            if (solid)
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            return go.transform;
        }

        private static void Architecture(GameObject world)
        {
            var group = new GameObject("Architecture");
            group.transform.SetParent(world.transform, false);
            // The chapel closes the cast line. The sun is behind the player, so its shadow falls out of sight.
            var chapel = Model(group, "GothicChapel", new Vector3(0.5f, 0f, 22f), 180f, 1.15f, 0.25f);
            Lod(chapel, 1);
            NoShadows(chapel);
            // Broken arcades down both sides. Only the left one throws its shadow across the court.
            Lod(Model(group, "StoneArches", new Vector3(-9f, 0f, 11f), 100f, 1.2f, 0.2f), 1);
            var right = Model(group, "StoneArches", new Vector3(9.5f, 0f, 14f), -95f, 1.1f, 0.35f);
            Lod(right, 1);
            NoShadows(right);

            // Cliffs enclose the site; fronts face the player so their open backs never show.
            // An overlapping ring, buried deep enough that no sky shows under the overhangs.
            const int pieces = 15;
            var middle = new Vector3(0f, 0f, 9f);
            var farCliff = AssetDatabase.LoadAssetAtPath<Mesh>(FarCliffPath);
            for (int i = 0; i < pieces; i++)
            {
                float a = i * Mathf.PI * 2f / pieces;
                var pos = middle + new Vector3(Mathf.Sin(a) * 17f, 0f, Mathf.Cos(a) * 23f);
                float scale = 3.2f + 0.5f * Mathf.Sin(i * 2.3f);
                float yaw = Quaternion.LookRotation(middle - pos).eulerAngles.y;
                var cliff = Model(group, "RockFace", pos, yaw, scale, 0.95f * scale, false);
                // Backdrop only: the 4k-triangle version of the scan, also used to stop spells.
                foreach (var mf in cliff.GetComponentsInChildren<MeshFilter>())
                {
                    mf.sharedMesh = farCliff;
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = farCliff;
                }
                // Their shadows would swallow the whole court, and cost draw calls.
                NoShadows(cliff);
            }

            // Dead trees: the fallen trunk and the stump are placed separately.
            Tree(group, "Trunk", new Vector3(5.6f, 0f, 8.2f), 70f, 1f);
            Tree(group, "Stump", new Vector3(-5.2f, 0f, 6.8f), 20f, 1.15f);
            Tree(group, "Stump", new Vector3(7f, 0f, 19f), 200f, 1.6f);
            Tree(group, "Trunk", new Vector3(-9f, 0f, 20f), 160f, 1.4f);
        }

        private static void Tree(GameObject parent, string part, Vector3 pos, float yaw, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/DeadTree/DeadTree.prefab");
            var source = prefab.transform.Find(part);
            var go = Object.Instantiate(source.gameObject, parent.transform);
            go.name = "Dead " + part;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f) * source.localRotation);
            go.transform.localScale = source.localScale * scale;
            var b = HandSpellsSetup.WorldBounds(go.transform);
            go.transform.position += new Vector3(pos.x - b.center.x, -b.min.y - 0.1f * scale, pos.z - b.center.z);
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            Lod(go.transform, 2);
            if (pos.x > 0f || pos.z > 15f) NoShadows(go.transform); // falls away from the court
        }

        /// <summary>Fallen masonry, boulders and dry scrub, all half buried.</summary>
        private static void Scatter(GameObject world)
        {
            var group = new GameObject("Scatter");
            group.transform.SetParent(world.transform, false);
            const string photo = Env + "/Photogrammetry/";
            string rocks = photo + "rock_moss_set_01/rock_moss_set_01_2k.fbx";
            var random = Random.state;
            Random.InitState(7);

            var boulders = new[]
            {
                new Vector4(-6.6f, 0f, 9f, 1.1f), new Vector4(6.8f, 0f, 12f, 1.3f), new Vector4(-5.6f, 0f, 16.5f, 1.2f),
                new Vector4(5.2f, 0f, 18f, 1f), new Vector4(-4.4f, 0f, 3.6f, 0.7f), new Vector4(4.6f, 0f, 4.4f, 0.8f),
                new Vector4(-8f, 0f, 17f, 1.6f), new Vector4(10f, 0f, 8f, 1.5f), new Vector4(-3f, 0f, 19f, 0.9f)
            };
            for (int i = 0; i < boulders.Length; i++)
            {
                // Only the three lightest scans of the set (5 to 11k triangles).
                var t = HandSpellsSetup.Place(group, rocks, $"rock_moss_set_01_rock0{new[] { 3, 4, 6 }[i % 3]}", (Vector3)boulders[i],
                    Random.Range(0f, 360f), boulders[i].w, sink: 0.3f);
                if (t == null) continue;
                foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                foreach (var c in t.GetComponentsInChildren<Transform>()) c.gameObject.isStatic = true;
                if (boulders[i].x > 0f || boulders[i].z > 13f) NoShadows(t);
            }

            // Small rubble: denser at the edges, sparse on the cast line. Low-poly stones (the scans are far
            // too heavy to repeat a hundred times), no colliders, no shadows.
            // The flagstone surface: the scanned rock atlas turns nearly black on these meshes' box UVs.
            var stone = AssetDatabase.LoadAssetAtPath<Material>(EnvMats + "/Surface_grey_stone_path_1_1.mat");
            var meshes = new Mesh[4];
            for (int i = 0; i < meshes.Length; i++) meshes[i] = VfxArt.RockMesh(i);
            var pieces = new System.Collections.Generic.List<CombineInstance>();
            for (int i = 0; i < 160; i++)
            {
                float x = Random.Range(-9f, 9f), z = Random.Range(-3f, 20f);
                if (Mathf.Abs(x) < 2f && Random.value < 0.7f) x += Mathf.Sign(x) * 2.5f;
                float s = Random.value < 0.85f ? Random.Range(0.04f, 0.16f) : Random.Range(0.18f, 0.34f);
                var t = VfxArt.MeshObject("Rubble", group.transform, meshes[Random.Range(0, 4)], stone,
                    new Vector3(s * Random.Range(1f, 1.6f), s * Random.Range(0.5f, 0.8f), s * Random.Range(1f, 1.4f)), false, false);
                t.position = new Vector3(x, s * 0.1f, z);
                t.rotation = Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), Random.Range(-15f, 15f));
                var piece = t.GetChild(0);
                pieces.Add(new CombineInstance { mesh = piece.GetComponent<MeshFilter>().sharedMesh, transform = piece.localToWorldMatrix });
                Object.DestroyImmediate(t.gameObject);
            }
            // One mesh, one draw: 160 separate stones cost more in draw calls than in triangles.
            var rubble = new Mesh { name = "HS_RuinsRubble", indexFormat = IndexFormat.UInt32 };
            rubble.CombineMeshes(pieces.ToArray(), true, true);
            var rubbleGo = new GameObject("Rubble") { isStatic = true };
            rubbleGo.transform.SetParent(group.transform, false);
            rubbleGo.AddComponent<MeshFilter>().sharedMesh = rubble;
            var rubbleRenderer = rubbleGo.AddComponent<MeshRenderer>();
            rubbleRenderer.sharedMaterial = stone;
            rubbleRenderer.shadowCastingMode = ShadowCastingMode.Off;

            string bush = photo + "wild_rooibos_bush/wild_rooibos_bush_1k.fbx";
            string[] parts = { "wild_rooibos_bush_a", "wild_rooibos_bush_b", "wild_rooibos_bush_c", "wild_rooibos_bush_d" };
            var bushes = new[]
            {
                new Vector3(-5.8f, 0f, 11.5f), new Vector3(6.2f, 0f, 6.4f), new Vector3(-7f, 0f, 14f), new Vector3(5.8f, 0f, 16f),
                new Vector3(-4.2f, 0f, 19.5f), new Vector3(3.6f, 0f, 19.8f), new Vector3(-6f, 0f, 4.8f), new Vector3(7.8f, 0f, 10f)
            };
            for (int i = 0; i < bushes.Length; i++)
            {
                var t = HandSpellsSetup.Place(group, bush, parts[i % parts.Length], bushes[i], Random.Range(0f, 360f),
                    Random.Range(1.2f, 1.9f), sink: 0.08f);
                if (t == null) continue;
                NoShadows(t); // dry twigs: hardly any shadow, three materials each
                var b = HandSpellsSetup.WorldBounds(t);
                var trigger = t.gameObject.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = Mathf.Max(b.extents.x, b.extents.z) / t.lossyScale.x;
                trigger.center = Vector3.up * b.extents.y / t.lossyScale.y;
                var burn = t.gameObject.AddComponent<Burnable>();
                HandSpellsSetup.SetFloat(burn, "fuel", 6f);
                HandSpellsSetup.SetFloat(burn, "ignition", 0.6f);
                HandSpellsSetup.SetFloat(burn, "spreadRadius", 2.2f);
            }
            Random.state = random;
        }

        private static void Targets()
        {
            var targets = new GameObject("Targets");
            Target(targets.transform, "CombatDummy", new Vector3(0f, 0f, 7.5f));
            Target(targets.transform, "KingArmor", new Vector3(-2.7f, 0f, 9.4f));
            Target(targets.transform, "CombatDummy", new Vector3(2.8f, 0f, 10.6f));
            Target(targets.transform, "KingArmor", new Vector3(1.4f, 0f, 13.6f));
            Target(targets.transform, "CombatDummy", new Vector3(-3.4f, 0f, 12.6f));
        }

        private static void Target(Transform parent, string name, Vector3 pos)
        {
            bool dummy = name == "CombatDummy";
            var root = new GameObject(dummy ? "Target Dummy" : "Target Armor");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(pos + Vector3.down * 0.03f, Quaternion.LookRotation(-pos));

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{name}/{name}.prefab");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            // The part that leans, chars and breaks: the straw body on its post, or the whole armor.
            Transform visual = dummy ? model.transform.Find("Body") : model.transform;
            Solid(visual);
            if (dummy) Solid(model.transform.Find("Stand"));
            if (!dummy) Lod(model.transform, 1);
            if (pos.z > 11f) NoShadows(model.transform); // too far off for a contact shadow to show

            var target = root.AddComponent<TargetDummy>();
            HandSpellsSetup.Set(target, "visual", visual);
            HandSpellsSetup.SetFloat(target, "centerHeight", dummy ? 0.62f : 1.15f);
            HandSpellsSetup.SetFloat(target, "knockScale", dummy ? 0f : 0.12f);
            HandSpellsSetup.SetFloat(target, "leanScale", dummy ? 20f : 8f);
        }

        /// <summary>A box around each mesh, so spells and aim hit what the player sees.</summary>
        private static void Solid(Transform part)
        {
            foreach (var mf in part.GetComponentsInChildren<MeshFilter>())
            {
                var box = mf.gameObject.AddComponent<BoxCollider>();
                box.center = mf.sharedMesh.bounds.center;
                box.size = Vector3.Scale(mf.sharedMesh.bounds.size, new Vector3(0.85f, 1f, 0.85f));
            }
        }

        private static void Atmosphere()
        {
            var mist = new GameObject("Mist");
            mist.transform.position = new Vector3(0f, 0.45f, 17f);
            mist.AddComponent<DriftingMist>();

            var probe = new GameObject("Reflection Probe").AddComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0f, 1.8f, 10f);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.size = new Vector3(40f, 14f, 40f);
            probe.resolution = 128;

            // A roofless stone hall: long, dark tail with few early reflections.
            var air = new GameObject("Ambience").AddComponent<AudioSource>();
            air.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/HandSpells/Audio/Ruins_Ambience_Loop.wav");
            air.loop = true;
            air.playOnAwake = true;
            air.spatialBlend = 0f;
            air.volume = 0.3f;
            air.bypassReverbZones = true; // recorded in real ruins already

            var reverb = new GameObject("Reverb").AddComponent<AudioReverbZone>();
            reverb.transform.position = new Vector3(0f, 2f, 10f);
            reverb.minDistance = 28f;
            reverb.maxDistance = 40f;
            reverb.reverbPreset = AudioReverbPreset.User;
            reverb.room = -1000;
            reverb.roomHF = -1400;
            reverb.roomLF = 0;
            reverb.decayTime = 2.6f;
            reverb.decayHFRatio = 0.6f;
            reverb.reflections = -900;
            reverb.reflectionsDelay = 0.03f;
            reverb.reverb = -250;
            reverb.reverbDelay = 0.045f;
            reverb.diffusion = 75f;
            reverb.density = 85f;
        }

        private static VolumeProfile PostProfile()
        {
            const string path = Art + "/HS_PostFX_Ruins.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.65f);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.5f);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.45f);
            color.contrast.Override(10f);
            color.saturation.Override(-12f);

            foreach (var c in profile.components)
            {
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            return profile;
        }
    }
}
