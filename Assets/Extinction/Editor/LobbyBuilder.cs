using System.Collections.Generic;
using System.IO;
using System.Linq;
using Extinction.Lobby;
using Extinction.Movement;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Builds the placeholder lobby scene from primitives so it can be regenerated at any time.
    /// Menu: Extinction/Build Lobby. Overwrites Assets/Extinction/Scenes/Lobby.unity.
    /// </summary>
    public static class LobbyBuilder
    {
        const string ScenePath = "Assets/Extinction/Scenes/Lobby.unity";
        const string MaterialFolder = "Assets/Extinction/Materials";

        const float BowlRadius = 10f;
        const float WallHeight = 4.5f;
        const int WallSegments = 28;

        static readonly Color SkyColor = new Color(0.62f, 0.80f, 0.95f);

        static Material _sand, _rock, _wood, _dark, _screen, _metal, _signBoard;

        [MenuItem("Extinction/Build Lobby")]
        public static void Build()
        {
            CreateMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupEnvironment();

            var level = new GameObject("Level").transform;
            BuildBowl(level);
            Transform spawn = BuildEntryChute(level);
            BuildComputer(level);
            BuildModeHoles(level, spawn);
            BuildCosmeticsStand(level);

            BuildPlayerRig(spawn.position);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettingsFirst(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Extinction] Lobby built at " + ScenePath);
        }

        // ---------- materials & environment ----------

        static void CreateMaterials()
        {
            Directory.CreateDirectory(MaterialFolder);
            _sand = MakeMaterial("Sand", new Color(0.86f, 0.76f, 0.55f), 0.1f);
            _rock = MakeMaterial("Rock", new Color(0.52f, 0.47f, 0.42f), 0.15f);
            _wood = MakeMaterial("Wood", new Color(0.55f, 0.36f, 0.20f), 0.2f);
            _dark = MakeMaterial("HoleDark", new Color(0.04f, 0.03f, 0.03f), 0f);
            _screen = MakeMaterial("Screen", new Color(0.05f, 0.12f, 0.08f), 0.6f);
            _metal = MakeMaterial("Metal", new Color(0.30f, 0.32f, 0.35f), 0.5f);
            _signBoard = MakeMaterial("SignBoard", new Color(0.93f, 0.88f, 0.75f), 0.1f);
        }

        static Material MakeMaterial(string name, Color color, float smoothness)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SetupEnvironment()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.85f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = SkyColor;
            RenderSettings.ambientEquatorColor = new Color(0.75f, 0.70f, 0.60f);
            RenderSettings.ambientGroundColor = new Color(0.40f, 0.33f, 0.25f);
            RenderSettings.fog = false;

            var lighting = new LightingSettings { name = "LobbyLighting", bakedGI = false, realtimeGI = false };
            Lightmapping.lightingSettings = lighting;
        }

        // ---------- level geometry ----------

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
            Material mat, Quaternion? rot = null, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;

            var col = go.GetComponent<Collider>();
            if (!collider)
            {
                Object.DestroyImmediate(col);
            }
            else if (type == PrimitiveType.Cylinder)
            {
                // The default cylinder collider is a capsule; use the real mesh instead.
                Object.DestroyImmediate(col);
                go.AddComponent<MeshCollider>();
            }
            go.isStatic = true;
            return go;
        }

        static void BuildBowl(Transform level)
        {
            var bowl = new GameObject("SandBowl").transform;
            bowl.SetParent(level, false);

            Prim(PrimitiveType.Cylinder, "SandFloor", bowl, new Vector3(0f, -0.25f, 0f),
                new Vector3(BowlRadius * 2f + 1f, 0.25f, BowlRadius * 2f + 1f), _sand);

            // Sloped sand banks leading up to the rock rim.
            float segAngle = 360f / WallSegments;
            float segWidth = 2f * Mathf.PI * BowlRadius / WallSegments + 0.3f;
            for (int i = 0; i < WallSegments; i++)
            {
                float a = i * segAngle;
                var rot = Quaternion.Euler(0f, a, 0f);
                Vector3 outward = rot * Vector3.forward;

                Prim(PrimitiveType.Cube, $"Bank_{i:00}", bowl,
                    outward * (BowlRadius - 1.2f) + Vector3.up * 0.4f,
                    new Vector3(segWidth, 0.4f, 3f), _sand,
                    rot * Quaternion.Euler(-22f, 0f, 0f));

                // Rock rim wall, leaning slightly inward: climbable with arms.
                Prim(PrimitiveType.Cube, $"RimWall_{i:00}", bowl,
                    outward * (BowlRadius + 0.3f) + Vector3.up * (WallHeight * 0.5f),
                    new Vector3(segWidth, WallHeight, 0.8f), _rock,
                    rot * Quaternion.Euler(-8f, 0f, 0f));

                // Ledge on top of the rim so players can stand up there.
                Prim(PrimitiveType.Cube, $"RimLedge_{i:00}", bowl,
                    outward * (BowlRadius + 1.1f) + Vector3.up * (WallHeight + 0.05f),
                    new Vector3(segWidth + 0.4f, 0.3f, 2f), _rock, rot);
            }

            // A few climbing rocks inside the bowl.
            Prim(PrimitiveType.Cube, "Boulder_A", bowl, new Vector3(-5f, 0.6f, 3f), new Vector3(1.6f, 1.2f, 1.4f), _rock,
                Quaternion.Euler(5f, 25f, 8f));
            Prim(PrimitiveType.Cube, "Boulder_B", bowl, new Vector3(4.5f, 0.9f, 4.5f), new Vector3(1.8f, 1.8f, 1.8f), _rock,
                Quaternion.Euler(-6f, 40f, 4f));
            Prim(PrimitiveType.Cube, "Boulder_C", bowl, new Vector3(6f, 0.5f, -3f), new Vector3(1.2f, 1f, 2.2f), _rock,
                Quaternion.Euler(0f, -15f, 6f));
        }

        static Transform BuildEntryChute(Transform level)
        {
            var chute = new GameObject("EntryChute").transform;
            chute.SetParent(level, false);
            Vector3 centre = new Vector3(0f, 0f, -5f);
            chute.localPosition = centre;

            // A hanging tube players drop out of when they join.
            const int pieces = 8;
            const float tubeRadius = 1.3f;
            for (int i = 0; i < pieces; i++)
            {
                var rot = Quaternion.Euler(0f, i * 360f / pieces, 0f);
                Prim(PrimitiveType.Cube, $"ChuteWall_{i}", chute,
                    rot * Vector3.forward * tubeRadius + Vector3.up * 7f,
                    new Vector3(1.1f, 3f, 0.2f), _wood, rot);
            }
            // Beams holding the chute to the rim.
            Prim(PrimitiveType.Cube, "ChuteBeam_L", chute, new Vector3(-5.5f, 8.3f, 0f), new Vector3(9f, 0.3f, 0.3f), _wood);
            Prim(PrimitiveType.Cube, "ChuteBeam_R", chute, new Vector3(5.5f, 8.3f, 0f), new Vector3(9f, 0.3f, 0.3f), _wood);

            var spawn = new GameObject("SpawnPoint").transform;
            spawn.SetParent(level, false);
            spawn.localPosition = centre + Vector3.up * 0.05f;
            return spawn;
        }

        static void BuildComputer(Transform level)
        {
            var pc = new GameObject("Computer").transform;
            pc.SetParent(level, false);
            pc.localPosition = new Vector3(-7f, 0f, 0f);
            pc.localRotation = Quaternion.Euler(0f, -90f, 0f); // user side (local -Z) faces the centre

            Prim(PrimitiveType.Cube, "DeskTop", pc, new Vector3(0f, 0.85f, 0f), new Vector3(1.8f, 0.08f, 0.8f), _wood);
            foreach (var x in new[] { -0.8f, 0.8f })
            foreach (var z in new[] { -0.32f, 0.32f })
                Prim(PrimitiveType.Cube, "DeskLeg", pc, new Vector3(x, 0.42f, z), new Vector3(0.08f, 0.84f, 0.08f), _wood);

            var monitor = Prim(PrimitiveType.Cube, "Monitor", pc, new Vector3(0f, 1.35f, 0.25f), new Vector3(1.1f, 0.7f, 0.08f), _metal);
            Prim(PrimitiveType.Cube, "MonitorStand", pc, new Vector3(0f, 0.97f, 0.28f), new Vector3(0.12f, 0.18f, 0.12f), _metal);
            Prim(PrimitiveType.Cube, "Screen", pc, new Vector3(0f, 1.35f, 0.205f), new Vector3(1.0f, 0.6f, 0.01f), _screen,
                collider: false);

            var text = MakeText(pc, "ScreenText", "EXTINCTION\n<size=60%>enter room code</size>\n<size=70%>_ _ _ _ _ _</size>",
                new Vector3(0f, 1.35f, 0.195f), Quaternion.identity, 0.9f, 0.55f, new Color(0.5f, 1f, 0.6f));
            text.fontSize = 1.2f;

            // Placeholder keyboard: 3 rows of keys (not wired up yet).
            Prim(PrimitiveType.Cube, "Keyboard", pc, new Vector3(0f, 0.9f, -0.15f), new Vector3(1.0f, 0.03f, 0.3f), _metal);
            const int cols = 10;
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < cols; col++)
            {
                float x = -0.42f + col * 0.093f;
                float z = -0.05f - row * 0.09f;
                Prim(PrimitiveType.Cube, $"Key_{row}_{col}", pc, new Vector3(x, 0.93f, z), new Vector3(0.075f, 0.03f, 0.075f),
                    _signBoard);
            }
        }

        static void BuildModeHoles(Transform level, Transform spawn)
        {
            var holes = new GameObject("ModeHoles").transform;
            holes.SetParent(level, false);

            var defs = new (GameMode mode, string label, Vector3 pos)[]
            {
                (GameMode.Purge, "PURGE", new Vector3(-3.5f, 0f, 5.5f)),
                (GameMode.EscapeTheIsland, "ESCAPE THE ISLAND", new Vector3(0f, 0f, 6.5f)),
                (GameMode.EggSteal, "EGG STEAL", new Vector3(3.5f, 0f, 5.5f)),
            };

            foreach (var d in defs)
            {
                var hole = new GameObject($"Hole_{d.mode}").transform;
                hole.SetParent(holes, false);
                hole.localPosition = d.pos;

                // Placeholder: a dark disc on the sand reads as a hole. A real cut-out comes with proper art.
                Prim(PrimitiveType.Cylinder, "HoleVisual", hole, new Vector3(0f, 0.03f, 0f), new Vector3(1.6f, 0.01f, 1.6f), _dark,
                    collider: false);
                Prim(PrimitiveType.Cylinder, "HoleRim", hole, new Vector3(0f, 0.01f, 0f), new Vector3(1.9f, 0.02f, 1.9f), _rock,
                    collider: false);

                var trigger = new GameObject("Trigger");
                trigger.transform.SetParent(hole, false);
                trigger.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                var box = trigger.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(1.2f, 1f, 1.2f);
                var mh = trigger.AddComponent<ModeHole>();
                mh.mode = d.mode;
                mh.spawnPoint = spawn;

                // Sign behind the hole, facing the centre.
                var sign = new GameObject("Sign").transform;
                sign.SetParent(hole, false);
                sign.localPosition = new Vector3(0f, 0f, 1.4f);
                Prim(PrimitiveType.Cube, "Post", sign, new Vector3(0f, 0.8f, 0f), new Vector3(0.1f, 1.6f, 0.1f), _wood);
                Prim(PrimitiveType.Cube, "Board", sign, new Vector3(0f, 1.6f, 0f), new Vector3(1.8f, 0.5f, 0.06f), _signBoard);
                MakeText(sign, "Label", d.label, new Vector3(0f, 1.6f, -0.04f), Quaternion.identity, 1.7f, 0.45f,
                    new Color(0.15f, 0.1f, 0.05f)).fontSize = 1.6f;
            }
        }

        static void BuildCosmeticsStand(Transform level)
        {
            var stand = new GameObject("CosmeticsStand").transform;
            stand.SetParent(level, false);
            stand.localPosition = new Vector3(7f, 0f, 0f);
            stand.localRotation = Quaternion.Euler(0f, 90f, 0f);

            Prim(PrimitiveType.Cube, "TableTop", stand, new Vector3(0f, 0.85f, 0f), new Vector3(2.2f, 0.08f, 0.9f), _wood);
            foreach (var x in new[] { -1f, 1f })
            foreach (var z in new[] { -0.38f, 0.38f })
                Prim(PrimitiveType.Cube, "TableLeg", stand, new Vector3(x, 0.42f, z), new Vector3(0.08f, 0.84f, 0.08f), _wood);

            Prim(PrimitiveType.Cube, "SignBoard", stand, new Vector3(0f, 1.6f, 0.4f), new Vector3(2f, 0.5f, 0.06f), _signBoard);
            MakeText(stand, "Label", "COSMETICS - soon", new Vector3(0f, 1.6f, 0.36f), Quaternion.identity, 1.9f, 0.45f,
                new Color(0.15f, 0.1f, 0.05f)).fontSize = 1.4f;
        }

        static TextMeshPro MakeText(Transform parent, string name, string text, Vector3 localPos, Quaternion localRot,
            float width, float height, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.enableAutoSizing = false;
            tmp.rectTransform.sizeDelta = new Vector2(width, height);
            return tmp;
        }

        // ---------- player ----------

        static void BuildPlayerRig(Vector3 spawnPos)
        {
            int playerLayer = LayerMask.NameToLayer(ProjectSetup.PlayerLayerName);
            if (playerLayer < 0) playerLayer = ProjectSetup.PlayerLayerIndex;

            var root = new GameObject("Player (XR Origin)");
            root.layer = playerLayer;
            root.transform.position = spawnPos;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var body = root.AddComponent<SphereCollider>();
            body.radius = 0.3f;
            body.center = new Vector3(0f, 1.45f, 0f);
            body.sharedMaterial = BodyMaterial();

            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(root.transform, false);
            offset.layer = playerLayer;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.layer = playerLayer;
            camGo.transform.SetParent(offset.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SkyColor;
            camGo.AddComponent<AudioListener>();
            AddPoseDriver(camGo, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation", "<XRHMD>/trackingState");

            var origin = root.AddComponent<XROrigin>();
            origin.Origin = root;
            origin.CameraFloorOffsetObject = offset;
            origin.Camera = cam;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;

            var leftCtrl = MakeController(offset.transform, "Left Controller", "{LeftHand}", playerLayer, new Vector3(-0.25f, 1.1f, 0.2f));
            var rightCtrl = MakeController(offset.transform, "Right Controller", "{RightHand}", playerLayer, new Vector3(0.25f, 1.1f, 0.2f));

            var left = MakeHand("Left Hand", leftCtrl, XRNode.LeftHand, playerLayer);
            var right = MakeHand("Right Hand", rightCtrl, XRNode.RightHand, playerLayer);

            var loco = root.AddComponent<ArmLocomotion>();
            loco.head = camGo.transform;
            loco.leftHand = left;
            loco.rightHand = right;
            loco.bodyCollider = body;
            loco.groundLayers = ~((1 << playerLayer) | (1 << 2)); // everything except Player and Ignore Raycast
        }

        static PhysicsMaterial BodyMaterial()
        {
            string path = $"{MaterialFolder}/PlayerBody.physicMaterial";
            var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (mat == null)
            {
                mat = new PhysicsMaterial("PlayerBody");
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.dynamicFriction = 0f;
            mat.staticFriction = 0f;
            mat.frictionCombine = PhysicsMaterialCombine.Minimum;
            mat.bounciness = 0f;
            mat.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Transform MakeController(Transform parent, string name, string usage, int layer, Vector3 defaultPos)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = defaultPos;
            AddPoseDriver(go, $"<XRController>{usage}/devicePosition", $"<XRController>{usage}/deviceRotation",
                $"<XRController>{usage}/trackingState");
            return go.transform;
        }

        static void AddPoseDriver(GameObject go, string position, string rotation, string trackingState)
        {
            var tpd = go.AddComponent<TrackedPoseDriver>();
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.positionInput = new InputActionProperty(new InputAction("Position", InputActionType.Value, position, expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction("Rotation", InputActionType.Value, rotation, expectedControlType: "Quaternion"));
            tpd.trackingStateInput = new InputActionProperty(new InputAction("Tracking State", InputActionType.Value, trackingState, expectedControlType: "Integer"));
        }

        static HandFollower MakeHand(string name, Transform controller, XRNode node, int layer)
        {
            // Hands live at the scene root so they keep their world position while the body moves.
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.layer = layer;
            Object.DestroyImmediate(go.GetComponent<Collider>()); // hands use sphere casts, not colliders
            go.transform.position = controller.position;
            go.transform.localScale = Vector3.one * 0.14f;
            go.GetComponent<Renderer>().sharedMaterial = _signBoard;

            var hand = go.AddComponent<HandFollower>();
            hand.controller = controller;
            hand.node = node;
            return hand;
        }

        static void AddSceneToBuildSettingsFirst(string path)
        {
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(path, true) };
            scenes.AddRange(EditorBuildSettings.scenes.Where(s => s.path != path));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
