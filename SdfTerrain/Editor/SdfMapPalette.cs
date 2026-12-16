using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Sdf.Editor
{
    [Serializable]
    public sealed class MapObjectEntry
    {
        public GameObject Prefab;
        public float Size = 1f;
        public float Spacing = 1f;
        public Vector2 Scale = new(0.9f, 1.1f);
        public bool IsRandomYaw = true;
        public bool IsAlignNormal;
        public float Sink;
    }

    // bảng texture, object và thông số cọ của Map Painter, lưu chung cho cả team
    public sealed class SdfMapPalette : ScriptableObject
    {
        public const string AssetPath = "Assets/SdfTerrain/MapPalette.asset";

        public List<TerrainLayer> Layers = new();
        public List<MapObjectEntry> Objects = new();
        public float TextureRadius = 3f;
        public float TextureStrength = 0.5f;
        public float TextureSoftness = 0.6f;
        public float ObjectRadius = 4f;
        public int ObjectCount = 3;
        public bool IsScatter = true;
        public int SculptMode;
        public float SculptRadius = 8f;
        public float SculptStrength = 0.15f;
        public float SculptSoftness = 0.7f;
        public int SculptShape;
        public bool IsSculptSpin = true;

        // bảng của project, chưa có file thì tạo tạm trong bộ nhớ
        public static SdfMapPalette Load()
        {
            var p = AssetDatabase.LoadAssetAtPath<SdfMapPalette>(AssetPath);
            if (p) return p;
            p = CreateInstance<SdfMapPalette>();
            p.hideFlags = HideFlags.DontSave;
            return p;
        }

        // đánh dấu đã đổi; isCreate thì tạo file asset nếu chưa có
        public void Save(bool isCreate)
        {
            if (!AssetDatabase.Contains(this))
            {
                if (!isCreate) return;
                hideFlags = HideFlags.None;
                SdfTerrainTools.EnsureFolder(SdfTerrainTools.ProjectFolder);
                AssetDatabase.CreateAsset(this, AssetPath);
            }
            EditorUtility.SetDirty(this);
        }

        // bỏ phần tử đã bị xoá khỏi project
        public void Clean()
        {
            Layers.RemoveAll(l => !l);
            Objects.RemoveAll(o => o == null || !o.Prefab);
        }
    }
}
