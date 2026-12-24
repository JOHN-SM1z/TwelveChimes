using System.Collections.Generic;
using System.Linq;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TwelveChimes.EditorTools
{
    // Phase 9, light and lens: the room is closed (walls, ceiling, window, kitchen), lit by lamps, and seen through a lens.
    // Nothing here has a collider: people see, walk and climb exactly as before.
    public static partial class Stage1GreyboxBuilder
    {
        // Two groups of light: the main light shines on everything except the walls and the ceiling. They have a lamp of
        // their own, because a light that comes from one side would leave half of the walls black.
        private const uint LitByKey = 1u << 0, LitByRoom = 1u << 1;
        private const float RoomTop = 164f, RoomMinX = -150f, RoomMaxX = 150f, RoomMinZ = -180f, RoomMaxZ = 180f;
        private const float NicheZ = 30f, InnerWallX = -93f; // the wall with the carpet stands out into the room; north of it is the table's corner
        private static readonly Vector3 WindowAt = new Vector3(12f, 88f, RoomMaxZ), WindowSize = new Vector3(112f, 86f, 0f);
        private static readonly Vector3 LampAt = new Vector3(52f, 146f, 60f);

        private static RoomLight BuildLight(GameObject camera, Transform momiq)
        {
            var root = new GameObject("RoomShell").transform;
            var tuning = LoadOrCreate<RoomLightTuning>(SettingsDir + "/RoomLightTuning.asset");
            Material wall = Finish("RM_Wallpaper", new Color(0.72f, 0.68f, 0.55f), 0.16f), ceiling = Finish("RM_Ceiling", new Color(0.82f, 0.79f, 0.73f), 0.08f);
            Material paint = Finish("RM_WhitePaint", new Color(0.86f, 0.84f, 0.79f), 0.45f), brass = Finish("RM_Brass", new Color(0.83f, 0.62f, 0.3f), 0.72f, 1f);
            BuildWalls(root, wall, ceiling, paint);
            Renderer view = BuildWindow(root, paint);
            Renderer[] shades = BuildCeilingLamp(root, brass);
            BuildFloorLamp(root, brass);

            Light key = GameObject.Find("Directional Light").GetComponent<Light>();
            // From where the ceiling lamp hangs, seen from the middle of the tree.
            key.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 78f, 0f) - LampAt);
            key.shadowStrength = 0.92f;
            ShineOn(key, LitByKey);
            Light walls = Lamp("WallLight", root, new Vector3(26f, 84f, 6f), 3900f, tuning.evening.walls, 420f, LitByRoom);
            Light people = Lamp("PeopleLight", root, new Vector3(10f, 172f, 0f), 3700f, tuning.evening.walls, 520f, RoomLight.HighLight);
            Light window = Lamp("WindowLight", root, WindowAt + new Vector3(0f, -4f, -26f), 9000f, tuning.evening.window, 190f, LitByKey | LitByRoom);
            Lamp("KitchenLight", root, new Vector3(206f, 128f, 110f), 3900f, 3600f, 135f, LitByKey | LitByRoom);

            var probe = new GameObject("Reflections").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(root, false);
            probe.transform.position = new Vector3(20f, 82f, -20f);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = 128;
            probe.hdr = true;
            probe.boxProjection = true;
            probe.size = new Vector3(340f, 200f, 400f);
            probe.shadowDistance = 0f;
            probe.nearClipPlane = 6f; // not the needles right in front of it
            probe.farClipPlane = 500f;
            probe.cullingMask = ~((1 << LayerMomiq) | (1 << LayerWatcher) | (1 << LayerUI));
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = Color.black;

            var light = root.gameObject.AddComponent<RoomLight>();
            SetRef(light, "tuning", tuning);
            SetRef(light, "key", key);
            SetRef(light, "people", people);
            SetRef(light, "walls", walls);
            SetRef(light, "window", window);
            SetRefs(light, "shades", shades);
            SetRef(light, "view", view);
            SetRef(light, "momiqLight", Lamp("MomiqLight", root, momiq.position + Vector3.up * 3f, 5200f, 0f, 9f, RoomLight.OnlyMomiq));
            SetRef(light, "momiq", momiq);
            SetRef(light, "reflections", probe);

            // What the Scene view shows, and the start of the game.
            RoomLightTuning.Mood mood = tuning.evening;
            key.useColorTemperature = true;
            key.colorTemperature = mood.keyKelvin;
            key.intensity = mood.key;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = mood.above;
            RenderSettings.ambientEquatorColor = mood.beside;
            RenderSettings.ambientGroundColor = mood.below;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = mood.haze;
            RenderSettings.fogDensity = tuning.hazeDensity;

            // Big things that also stand in the walls' light: without it, their side away from the lamp is black.
            foreach (string name in new[] { "Room", "Armchair", "GuestPoints", "Grandma", "Mom", "Guest", "Laylo", "Mosh", "StoryScenes", "Gifts" })
                foreach (GameObject thing in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().Where(g => g.name == name))
                    foreach (Renderer r in thing.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = LitByKey | LitByRoom;
            foreach (string name in new[] { "EastWall_South", "EastWall_North", "KitchenDoor_Top", "WestWall" })
            {
                Renderer r = GameObject.Find(name).GetComponent<Renderer>();
                r.sharedMaterial = wall;
                r.renderingLayerMask = LitByRoom;
                r.shadowCastingMode = ShadowCastingMode.Off; // the lamp hangs inside the room
            }

            // The TV, the hall behind the door and the star also light the walls.
            foreach (Light other in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (other.type == LightType.Point && !other.transform.IsChildOf(root) && other.GetComponentInParent<GarlandBulb>(true) == null) ShineOn(other, LitByKey | LitByRoom);

            BuildLens(camera, momiq);
            SetUpPipeline();
            return light;
        }

        // ---------------- The room ----------------

        private static void BuildWalls(Transform root, Material wall, Material ceiling, Material paint)
        {
            var walls = new MeshLab();
            void Wall(float x1, float z1, float x2, float z2, float bottom = 0f) // seen from its right side, walking from 1 to 2
            {
                Vector3 a = new Vector3(x1, 0f, z1), b = new Vector3(x2, 0f, z2), mid = (a + b) / 2f;
                walls.Quad(mid + Vector3.up * (bottom + RoomTop) / 2f, b - a, Vector3.up, Vector3.Distance(a, b), RoomTop - bottom);
            }
            Vector3 w = WindowAt, s = WindowSize / 2f;
            // North, around the window.
            Wall(w.x + s.x, RoomMaxZ, RoomMaxX, RoomMaxZ);
            Wall(RoomMinX, RoomMaxZ, w.x - s.x, RoomMaxZ);
            Wall(w.x - s.x, RoomMaxZ, w.x + s.x, RoomMaxZ, w.y + s.y);
            walls.Quad(new Vector3(w.x, (w.y - s.y) / 2f, RoomMaxZ), Vector3.right, Vector3.up, WindowSize.x, w.y - s.y);
            // East, above the walls that end at 160 u.
            walls.Quad(new Vector3(RoomMaxX, (WallHeight + RoomTop) / 2f, 0f), Vector3.back, Vector3.up, RoomMaxZ - RoomMinZ, RoomTop - WallHeight);
            // South, then along the west side: past the wall with the carpet, and round the table's corner.
            Wall(RoomMaxX, RoomMinZ, InnerWallX + 6f, RoomMinZ);
            Wall(InnerWallX + 6f, RoomMinZ, InnerWallX + 6f, DetourWallMinZ);
            Wall(InnerWallX + 6f, DetourWallMinZ, InnerWallX + 6f, NicheZ, WallHeight);
            Wall(InnerWallX + 6f, NicheZ, RoomMinX, NicheZ);
            Wall(RoomMinX, NicheZ, RoomMinX, RoomMaxZ);
            // The kitchen behind the door.
            Wall(272f, 190f, 272f, 30f);
            Wall(RoomMaxX + 6f, 190f, 272f, 190f);
            Wall(272f, 30f, RoomMaxX + 6f, 30f);
            Shell("Walls", root, walls, wall);

            var top = new MeshLab();
            top.Quad(new Vector3(0f, RoomTop, 0f), Vector3.right, Vector3.back, RoomMaxX - RoomMinX, RoomMaxZ - RoomMinZ);
            top.Quad(new Vector3(214f, RoomTop, 110f), Vector3.right, Vector3.back, 120f, 160f);
            Shell("Ceiling", root, top, ceiling);

            // Skirting boards, a moulding under the ceiling and the door's frame.
            var trim = new MeshLab();
            void Trim(float x1, float z1, float x2, float z2, bool foot = true, bool top = true)
            {
                Vector3 a = new Vector3(x1, 0f, z1), b = new Vector3(x2, 0f, z2);
                float length = Vector3.Distance(a, b);
                trim.At((a + b) / 2f, Quaternion.LookRotation(Vector3.Cross(Vector3.up, b - a)));
                if (foot) trim.Box(new Vector3(0f, 3f, 0f), new Vector3(length, 6f, 2f), 0.5f);
                if (!top) return;
                trim.Box(new Vector3(0f, RoomTop - 2f, 0f), new Vector3(length, 4f, 7f), 1.4f);
                trim.Box(new Vector3(0f, RoomTop - 5.5f, 0f), new Vector3(length, 3f, 3f), 1f);
            }
            Trim(RoomMinX, RoomMaxZ, RoomMaxX, RoomMaxZ);
            Trim(RoomMaxX, RoomMinZ, RoomMaxX, DoorZ - DoorWidth / 2f - 5f);
            Trim(RoomMaxX, DoorZ + DoorWidth / 2f + 5f, RoomMaxX, RoomMaxZ);
            Trim(RoomMaxX, RoomMinZ, InnerWallX + 6f, RoomMinZ);
            Trim(InnerWallX + 6f, RoomMinZ, InnerWallX + 6f, -50f, true, false); // the cabinet begins here
            Trim(InnerWallX + 6f, RoomMinZ, InnerWallX + 6f, NicheZ + 3.5f, false); // over the cabinet, round the corner
            Trim(InnerWallX + 6f, NicheZ, RoomMinX, NicheZ);
            Trim(RoomMinX, NicheZ, RoomMinX, RoomMaxZ);
            trim.At(new Vector3(RoomMaxX, 0f, DoorZ));
            trim.Box(new Vector3(-1f, RoomTop - 2f, 0f), new Vector3(7f, 4f, DoorWidth + 10f), 1.4f);
            trim.Box(new Vector3(-0.5f, DoorHeight + 3f, 0f), new Vector3(3f, 7f, DoorWidth + 14f), 0.8f);
            for (int side = -1; side <= 1; side += 2)
                trim.Box(new Vector3(-0.5f, DoorHeight / 2f, side * (DoorWidth / 2f + 3.5f)), new Vector3(3f, DoorHeight, 7f), 0.8f);
            Shell("Trim", root, trim, paint);
        }

        private static Renderer BuildWindow(Transform root, Material paint)
        {
            Vector3 w = WindowAt, s = WindowSize;
            var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glass.name = "WindowView";
            Object.DestroyImmediate(glass.GetComponent<Collider>());
            glass.transform.SetParent(root, false);
            glass.transform.position = w + Vector3.forward * 6f;
            glass.transform.localScale = new Vector3(s.x, s.y, 1f);
            glass.layer = LayerIgnoreRaycast;
            var view = glass.GetComponent<Renderer>();
            view.sharedMaterial = ShaderMaterial("RM_NightWindow", "TwelveChimes/NightWindow");
            view.shadowCastingMode = ShadowCastingMode.Off;

            var frame = new MeshLab { Place = Matrix4x4.Translate(w) };
            const float bar = 5f;
            foreach (float x in new[] { -s.x / 2f, -s.x / 6f, s.x / 6f, s.x / 2f }) frame.Box(new Vector3(x, 0f, 2f), new Vector3(bar, s.y + bar, 7f), 0.8f);
            foreach (float y in new[] { -s.y / 2f, s.y / 2f }) frame.Box(new Vector3(0f, y, 2f), new Vector3(s.x + bar, bar, 7f), 0.8f);
            frame.Box(new Vector3(-s.x / 3f, s.y * 0.24f, 2.5f), new Vector3(s.x / 3f, bar * 0.8f, 5f), 0.6f); // the small pane that is opened for air
            frame.Box(new Vector3(0f, -s.y / 2f - 4f, -7f), new Vector3(s.x + 18f, 3f, 24f), 0.9f);           // the sill
            // The radiator under it.
            for (int i = 0; i < 16; i++) frame.Box(new Vector3((i - 7.5f) * 5.2f, -s.y / 2f - 24f, -8f), new Vector3(4.4f, 27f, 8f), 1.8f);
            frame.Box(new Vector3(0f, -s.y / 2f - 12.5f, -8f), new Vector3(84f, 3f, 5f), 1f);
            frame.Box(new Vector3(0f, -s.y / 2f - 35.5f, -8f), new Vector3(84f, 3f, 5f), 1f);
            Shell("WindowFrame", root, frame, paint);

            // Heavy curtains to both sides, gathered in folds, and a rail.
            var cloth = new MeshLab();
            const float top = 158f, foot = 3f, width = 40f;
            for (int side = -1; side <= 1; side += 2)
            {
                float inner = w.x + side * (s.x / 2f - 10f);
                int seed = side;
                cloth.Sheet(72, 14, (u, v) =>
                {
                    float gather = 1f - 0.22f * Mathf.Exp(-Mathf.Pow((v - 0.42f) / 0.2f, 2f)); // tied back a little
                    float x = inner + side * width * (1f - (1f - (side > 0 ? u : 1f - u)) * gather);
                    float fold = Mathf.Sin(u * 46f + seed) * 2.6f + Mathf.Sin(u * 21f + v * 1.5f) * 1.2f;
                    return new Vector3(x, Mathf.Lerp(foot, top, v), RoomMaxZ - 15f + fold * Mathf.Lerp(1.15f, 0.7f, v));
                }, new Vector2(3f, 5f), true);
            }
            Shell("Curtains", root, cloth, Finish("RM_Curtain", new Color(0.42f, 0.1f, 0.09f), 0.18f), shadows: false);
            var rail = new MeshLab();
            rail.Tube(new[] { new Vector3(w.x - s.x / 2f - 44f, top + 1f, RoomMaxZ - 15f), new Vector3(w.x + s.x / 2f + 44f, top + 1f, RoomMaxZ - 15f) }, new[] { 1.3f, 1.3f }, 10);
            Shell("CurtainRail", root, rail, Finish("RM_Brass", new Color(0.83f, 0.62f, 0.3f), 0.72f, 1f));
            return view;
        }

        private static Renderer[] BuildCeilingLamp(Transform root, Material brass)
        {
            var metal = new MeshLab().At(LampAt);
            metal.Tube(new[] { new Vector3(0f, RoomTop - LampAt.y, 0f), Vector3.zero, Vector3.down * 5f }, new[] { 0.7f, 0.7f, 0.7f }, 10);
            metal.Lathe(new[] { new Vector2(0f, 12f), new Vector2(5.5f, 14f), new Vector2(6.5f, RoomTop - LampAt.y) }, 24);
            metal.Ball(Vector3.zero, new Vector3(3.2f, 3.2f, 3.2f), 18);
            metal.Ball(Vector3.down * 6f, new Vector3(1.6f, 2.4f, 1.6f), 14);
            const int arms = 5;
            var shades = new List<Renderer>();
            Material glass = Glowing("RM_LampShade", new Color(0.95f, 0.9f, 0.8f));
            var bell = new MeshLab();
            bell.Lathe(new[] { new Vector2(1.4f, 5f), new Vector2(3f, 4.6f), new Vector2(4.6f, 3f), new Vector2(5.6f, 0.4f), new Vector2(6.8f, -2.2f), new Vector2(6.6f, -2.2f),
                new Vector2(5.2f, 0.4f), new Vector2(4.2f, 2.6f), new Vector2(0f, 3.6f) }.Reverse().ToArray(), 24);
            Mesh shadeMesh = bell.Fill(MeshAsset("LampShade"));
            for (int i = 0; i < arms; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, i * 360f / arms + 14f, 0f);
                metal.Tube(new[] { turn * new Vector3(0f, 0f, 2f), turn * new Vector3(0f, -3f, 8f), turn * new Vector3(0f, -2.4f, 14f), turn * new Vector3(0f, 1.4f, 18f), turn * new Vector3(0f, -0.4f, 19f) },
                    new[] { 0.6f, 0.55f, 0.5f, 0.5f, 0.5f }, 8);
                var shade = new GameObject($"Shade_{i}") { layer = LayerIgnoreRaycast };
                shade.transform.SetParent(root, false);
                shade.transform.position = LampAt + turn * new Vector3(0f, -5.4f, 19f);
                shade.AddComponent<MeshFilter>().sharedMesh = shadeMesh;
                var r = shade.AddComponent<MeshRenderer>();
                r.sharedMaterial = glass;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.renderingLayerMask = LitByRoom;
                shades.Add(r);
            }
            Shell("CeilingLamp", root, metal, brass);
            return shades.ToArray();
        }

        // Beside Grandma's armchair. It stays on all night, so she can knit and the player can see her.
        private static void BuildFloorLamp(Transform root, Material brass)
        {
            Vector3 at = new Vector3(44f, 0f, -164f);
            var metal = new MeshLab().At(at);
            metal.Lathe(new[] { new Vector2(0f, 0f), new Vector2(11f, 0f), new Vector2(11f, 1.2f), new Vector2(3f, 2.6f), new Vector2(1f, 5f), new Vector2(0.8f, 84f), new Vector2(0f, 84f) }, 20);
            Shell("FloorLamp", root, metal, brass);
            var shade = new MeshLab().At(at);
            shade.Lathe(new[] { new Vector2(17f, 76f), new Vector2(9.5f, 99f) }, 28, true, 0.018f, 28);
            shade.Lathe(new[] { new Vector2(9.2f, 99f), new Vector2(16.7f, 76f) }, 28, true, 0.018f, 28);
            Material cloth = Glowing("RM_FloorLampShade", new Color(0.8f, 0.42f, 0.2f));
            cloth.SetColor("_EmissionColor", new Color(1f, 0.46f, 0.16f) * 1.5f);
            Shell("FloorLampShade", root, shade, cloth, shadows: false);
            Lamp("FloorLampLight", root, at + new Vector3(-6f, 86f, 12f), 2500f, 2300f, 150f, LitByKey | LitByRoom);
        }

        // ---------------- The lens ----------------

        private static void BuildLens(GameObject camera, Transform momiq)
        {
            var cam = camera.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.01f, 0.015f);
            cam.farClipPlane = 700f;
            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = camera.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.Medium;
            data.dithering = true; // dark walls would show bands

            var volume = new GameObject("Look").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = LookProfile();
            var focus = camera.AddComponent<LensFocus>();
            SetRef(focus, "look", volume);
            SetRef(focus, "momiq", momiq);

            BuildDust(camera.transform);
        }

        private static VolumeProfile LookProfile()
        {
            string path = SettingsDir + "/RoomLook.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile; // numbers somebody has changed by hand stay
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            T Effect<T>() where T : VolumeComponent
            {
                var effect = profile.Add<T>();
                AssetDatabase.AddObjectToAsset(effect, profile);
                return effect;
            }
            Effect<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var bloom = Effect<Bloom>();
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.68f);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(5);
            var colour = Effect<ColorAdjustments>();
            colour.postExposure.Override(0.1f);
            colour.contrast.Override(9f);
            colour.saturation.Override(6f);
            var vignette = Effect<Vignette>();
            vignette.intensity.Override(0.27f);
            vignette.smoothness.Override(0.5f);
            var focus = Effect<DepthOfField>();
            focus.mode.Override(DepthOfFieldMode.Gaussian);
            focus.gaussianStart.Override(30f);
            focus.gaussianEnd.Override(180f);
            focus.gaussianMaxRadius.Override(1.25f);
            focus.highQualitySampling.Override(false);
            var grain = Effect<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.16f);
            grain.response.Override(0.75f);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // Specks of dust in the lamplight, right around the camera: they say how small Momiq is.
        private static void BuildDust(Transform camera)
        {
            var go = new GameObject("Dust") { layer = LayerIgnoreRaycast };
            go.transform.SetParent(camera, false);
            go.transform.localPosition = new Vector3(0f, 0f, 9f);
            var dust = go.AddComponent<ParticleSystem>();
            var main = dust.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.05f);
            main.startColor = new Color(1f, 0.88f, 0.7f, 0.4f);
            main.maxParticles = 90;
            main.prewarm = true;
            var emission = dust.emission;
            emission.rateOverTime = 12f;
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 11f, 14f);
            var noise = dust.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.3f;
            var fade = dust.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            Material mat = ShaderMaterial("RM_Dust", "Universal Render Pipeline/Particles/Unlit");
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f); // additive
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
            r.sharedMaterial = mat;
        }

        // Sharper shadows farther away. Shared by every scene, but there is only this one.
        private static void SetUpPipeline()
        {
            var high = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HighPipelinePath); // not the current one: that may be a lower quality
            var pipeline = new SerializedObject(high);
            pipeline.FindProperty("m_ShadowDistance").floatValue = 85f;
            pipeline.FindProperty("m_ShadowCascadeCount").intValue = 3;
            pipeline.FindProperty("m_Cascade3Split").vector2Value = new Vector2(0.16f, 0.42f);
            pipeline.ApplyModifiedPropertiesWithoutUndo();

            QualitySettings.realtimeReflectionProbes = true; // glass shows this room, not Unity's blue sky
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;

            // The soft shade in corners (SSAO): at half size and without a pass of its own it costs about a fifth.
            var renderer = high.rendererDataList[0];
            foreach (ScriptableRendererFeature feature in renderer.rendererFeatures.Where(f => f.name == "ScreenSpaceAmbientOcclusion"))
            {
                var shade = new SerializedObject(feature);
                SerializedProperty s = shade.FindProperty("m_Settings");
                s.FindPropertyRelative("Downsample").boolValue = true;
                s.FindPropertyRelative("AfterOpaque").boolValue = true;
                s.FindPropertyRelative("Source").intValue = 0;       // depth only
                s.FindPropertyRelative("Samples").intValue = 1;
                s.FindPropertyRelative("BlurQuality").intValue = 0;   // smooth, or it looks like grain
                s.FindPropertyRelative("Intensity").floatValue = 0.9f;
                s.FindPropertyRelative("Radius").floatValue = 0.45f;
                s.FindPropertyRelative("Falloff").floatValue = 120f;
                shade.ApplyModifiedPropertiesWithoutUndo();
            }
            SetUpQuality();
        }

        // ---------------- Helpers ----------------

        private static GameObject Shell(string name, Transform root, MeshLab shape, Material mat, bool shadows = true)
        {
            var go = new GameObject(name) { layer = LayerIgnoreRaycast };
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = shape.Fill(MeshAsset("Room_" + name));
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows && name != "Walls" && name != "Ceiling" && name != "Trim" && name != "CeilingLamp" ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.renderingLayerMask = LitByRoom;
            return go;
        }

        private static Light Lamp(string name, Transform root, Vector3 at, float kelvin, float intensity, float range, uint shinesOn)
        {
            var lamp = new GameObject(name).AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.position = at;
            lamp.type = LightType.Point;
            lamp.useColorTemperature = true;
            lamp.colorTemperature = kelvin;
            lamp.color = Color.white;
            lamp.intensity = intensity;
            lamp.range = range;
            lamp.shadows = LightShadows.None;
            ShineOn(lamp, shinesOn);
            return lamp;
        }

        private static void ShineOn(Light light, uint layers)
        {
            UniversalAdditionalLightData data = light.GetUniversalAdditionalLightData();
            data.renderingLayers = layers;
            EditorUtility.SetDirty(data);
        }

        private static Material Finish(string name, Color color, float smoothness, float metallic = 0f)
        {
            Material mat = Mat(name, color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            return mat;
        }

        private static Material ShaderMaterial(string name, string shader)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader.name != shader) mat.shader = Shader.Find(shader);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
