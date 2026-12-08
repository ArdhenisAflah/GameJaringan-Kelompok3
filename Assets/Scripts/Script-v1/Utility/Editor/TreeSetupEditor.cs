using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace EdenFarm.EditorTools
{
    /// <summary>
    /// Editor utility untuk mengonfigurasi Y-Sorting dan Collision pangkal batang pada TilemapTree &amp; PohonGede2.
    /// </summary>
    public static class TreeSetupEditor
    {
        private const string TreeSpritePath = "Assets/SpriteSheet/PohonGede2.png";

        [MenuItem("Tools/Eden Farm/Setup Tree Trunk Physics & Y-Sort")]
        public static void SetupTreeTrunkPhysicsAndYSort()
        {
            ConfigureTreeSprite();
            ConfigureTilemapTreeInOpenScene();
            Debug.Log("<color=green>[TreeSetupEditor]</color> Setup Y-Sort dan Collision pangkal batang pohon selesai!");
        }

        private static void ConfigureTreeSprite()
        {
            var importer = AssetImporter.GetAtPath(TreeSpritePath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[TreeSetupEditor] Sprite tidak ditemukan di {TreeSpritePath}");
                return;
            }

            SerializedObject so = new SerializedObject(importer);
            so.FindProperty("m_Alignment").intValue = 9; // Custom pivot
            so.FindProperty("m_SpritePivot").vector2Value = new Vector2(0.5f, 0.05f);

            // Set Custom Physics Shape di pangkal batang (koordinat piksel relatif terhadap pusat sprite 48x80)
            var physicsShapeProp = so.FindProperty("m_SpriteSheet.m_PhysicsShape");
            if (physicsShapeProp != null)
            {
                physicsShapeProp.arraySize = 1;
                var outline = physicsShapeProp.GetArrayElementAtIndex(0);
                outline.arraySize = 4;
                outline.GetArrayElementAtIndex(0).vector2Value = new Vector2(-7f, -38f);
                outline.GetArrayElementAtIndex(1).vector2Value = new Vector2(7f, -38f);
                outline.GetArrayElementAtIndex(2).vector2Value = new Vector2(7f, -29f);
                outline.GetArrayElementAtIndex(3).vector2Value = new Vector2(-7f, -29f);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            importer.SaveAndReimport();
        }

        private static void ConfigureTilemapTreeInOpenScene()
        {
            GameObject treeGo = GameObject.Find("TilemapTree");
            if (treeGo == null)
            {
                Debug.LogWarning("[TreeSetupEditor] GameObject 'TilemapTree' tidak ditemukan di scene aktif.");
                return;
            }

            Undo.RecordObject(treeGo, "Configure TilemapTree Y-Sort & Trunk Collision");

            var tm = treeGo.GetComponent<Tilemap>();
            if (tm != null)
            {
                tm.tileAnchor = new Vector3(0.5f, 0.4f, 0f);
                EditorUtility.SetDirty(tm);
            }

            var tmr = treeGo.GetComponent<TilemapRenderer>();
            if (tmr != null)
            {
                tmr.sortingLayerName = "Karakter";
                tmr.sortingOrder = 0;
                tmr.mode = TilemapRenderer.Mode.Individual;
                EditorUtility.SetDirty(tmr);
            }

            var rb = treeGo.GetComponent<Rigidbody2D>();
            if (rb == null) rb = Undo.AddComponent<Rigidbody2D>(treeGo);
            rb.bodyType = RigidbodyType2D.Static;
            EditorUtility.SetDirty(rb);

            var tmCol = treeGo.GetComponent<TilemapCollider2D>();
            if (tmCol == null) tmCol = Undo.AddComponent<TilemapCollider2D>(treeGo);
            tmCol.usedByComposite = true;
            EditorUtility.SetDirty(tmCol);

            var compCol = treeGo.GetComponent<CompositeCollider2D>();
            if (compCol == null) compCol = Undo.AddComponent<CompositeCollider2D>(treeGo);
            compCol.geometryType = CompositeCollider2D.GeometryType.Outlines;
            EditorUtility.SetDirty(compCol);

            EditorSceneManager.MarkSceneDirty(treeGo.scene);
        }
    }
}
