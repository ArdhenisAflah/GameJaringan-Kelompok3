using FishNet.Managing.Object;
using UnityEditor;
using UnityEngine;

namespace EdenFarm.EditorTools
{
    /// <summary>
    /// Editor utility untuk menyinkronkan PrefabId seluruh prefab di DefaultPrefabObjects.asset.
    /// </summary>
    public static class FishNetPrefabSyncEditor
    {
        private const string DefaultPrefabObjectsPath = "Assets/DefaultPrefabObjects.asset";

        [MenuItem("Tools/Eden Farm/Refresh FishNet PrefabIds")]
        public static void RefreshPrefabIds()
        {
            var defaultPrefabs = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>(DefaultPrefabObjectsPath);
            if (defaultPrefabs == null)
            {
                Debug.LogWarning($"[FishNetPrefabSyncEditor] Tidak menemukan {DefaultPrefabObjectsPath}");
                return;
            }

            defaultPrefabs.InitializePrefabRange(0);
            EditorUtility.SetDirty(defaultPrefabs);
            AssetDatabase.SaveAssets();
            Debug.Log($"<color=green>[FishNetPrefabSyncEditor]</color> PrefabId untuk {defaultPrefabs.GetObjectCount()} prefab di DefaultPrefabObjects berhasil disinkronkan.");
        }
    }
}
