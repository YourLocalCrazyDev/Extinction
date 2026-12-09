#if NORMCORE
using Extinction.Online;
using Normal.Realtime;
using UnityEditor;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Builds the network prefabs Normcore spawns by name from Resources:
    /// ExtNetPlayer (a player: head + hands with RealtimeTransforms, voice on the head, NetPlayer state),
    /// ExtNetRoom (the room's shared game state) and ExtNetPart (a severed body part prop). Menu: Extinction/Build Network Prefabs.
    /// Also run by Build Everything.
    /// </summary>
    public static class NetPrefabBuilder
    {
        const string Folder = "Assets/Extinction/Resources";

        [MenuItem("Extinction/Build Network Prefabs")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Extinction", "Resources");

            // The player.
            var root = new GameObject(NetService.PlayerPrefab);
            root.AddComponent<RealtimeView>();
            var player = root.AddComponent<NetPlayer>();
            player.head = Part(root.transform, "Head");
            player.leftHand = Part(root.transform, "LeftHand");
            player.rightHand = Part(root.transform, "RightHand");
            player.voice = player.head.gameObject.AddComponent<RealtimeAvatarVoice>();
            Save(root, NetService.PlayerPrefab);

            // The room state.
            var room = new GameObject(NetService.RoomPrefab);
            room.AddComponent<RealtimeView>();
            room.AddComponent<NetRoom>();
            Save(room, NetService.RoomPrefab);

            // A severed body part: physics synced by a RealtimeTransform on the same object as the Rigidbody
            // (whoever holds or last threw it owns it). The mesh is built at runtime by NetPart.
            var part = new GameObject(NetService.PartPrefab);
            part.AddComponent<RealtimeView>();
            var rb = part.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            part.AddComponent<BoxCollider>().size = Vector3.one * 0.1f;
            part.AddComponent<RealtimeTransform>();
            part.AddComponent<NetPart>();
            Save(part, NetService.PartPrefab);

            AssetDatabase.SaveAssets();
            Debug.Log("[Extinction] Network prefabs built: " + NetService.PlayerPrefab + ", " + NetService.RoomPrefab + ", " + NetService.PartPrefab);
        }

        static Transform Part(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RealtimeTransform>();
            return go.transform;
        }

        static void Save(GameObject go, string name)
        {
            PrefabUtility.SaveAsPrefabAsset(go, $"{Folder}/{name}.prefab");
            Object.DestroyImmediate(go);
        }
    }
}
#endif
