#if NORMCORE
using Extinction.Net;
using Normal.Realtime;
using UnityEditor;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// The three network prefabs Normcore spawns by name from Resources: ExtNetPlayer (head and hands with
    /// RealtimeTransforms, voice on the head), ExtNetRoom (shared game state) and ExtNetPart (a severed part).
    /// Built automatically when missing (ProjectSetup), or with Extinction &gt; Build Network Prefabs.
    /// </summary>
    public static class NetPrefabs
    {
        const string Folder = "Assets/Extinction/Resources";

        [MenuItem("Extinction/Build Network Prefabs")]
        public static void Build()
        {
            System.IO.Directory.CreateDirectory(Folder);

            var player = new GameObject(NetService.PlayerPrefab);
            player.AddComponent<RealtimeView>();
            var np = player.AddComponent<NetPlayer>();
            np.head = Part(player.transform, "Head");
            np.leftHand = Part(player.transform, "LeftHand");
            np.rightHand = Part(player.transform, "RightHand");
            np.voice = np.head.gameObject.AddComponent<RealtimeAvatarVoice>();
            Save(player, NetService.PlayerPrefab);

            var room = new GameObject(NetService.RoomPrefab);
            room.AddComponent<RealtimeView>();
            room.AddComponent<NetRoom>();
            Save(room, NetService.RoomPrefab);

            var part = new GameObject(NetService.PartPrefab);
            part.AddComponent<RealtimeView>();
            part.AddComponent<Rigidbody>().mass = 0.5f;
            part.AddComponent<BoxCollider>().size = Vector3.one * 0.1f;
            part.AddComponent<RealtimeTransform>();
            part.AddComponent<NetPart>();
            Save(part, NetService.PartPrefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[Extinction] Network prefabs built.");
        }

        /// <summary>True when all three prefabs exist.</summary>
        public static bool Present =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/{NetService.PlayerPrefab}.prefab") != null &&
            AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/{NetService.RoomPrefab}.prefab") != null &&
            AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/{NetService.PartPrefab}.prefab") != null;

        static Transform Part(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.gameObject.AddComponent<RealtimeTransform>();
            return t;
        }

        static void Save(GameObject go, string name)
        {
            PrefabUtility.SaveAsPrefabAsset(go, $"{Folder}/{name}.prefab");
            Object.DestroyImmediate(go);
        }
    }
}
#endif
