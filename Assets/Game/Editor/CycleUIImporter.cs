#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ked.Template.Cycle.Editor
{
    public static class CycleUIImporter
    {
        private const string Root = "Assets/Cycle/UI/Art/";
        [Serializable] private class Manifest
        {
            public string schema = "";
            public int pixelsPerUnit = 0;
            public Entry[] sprites = null;
        }
        [Serializable] private class Entry
        {
            public string id = "", file = "", mode = "";
            public int width = 0, height = 0;
            public int[] borderLTRB = null;
        }

        [MenuItem("Tools/Ked UI/Import Cycle sprites")]
        private static void Import()
        {
            var data = JsonUtility.FromJson<Manifest>(File.ReadAllText(Root + "sprites.json"));
            if (data == null || data.schema != "cycle-ui/1" || data.pixelsPerUnit <= 0 ||
                data.sprites == null || data.sprites.Length == 0)
                throw new InvalidDataException("Check Cycle UI manifest.");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in data.sprites)
            {
                if (e == null || string.IsNullOrEmpty(e.id) || !ids.Add(e.id) ||
                    !System.Text.RegularExpressions.Regex.IsMatch(e.id, "^[a-z0-9_]+$") ||
                    e.file != "Sprites/" + e.id + ".png" ||
                    e.borderLTRB == null || e.borderLTRB.Length != 4 ||
                    Array.Exists(e.borderLTRB, v => v < 0) ||
                    e.width <= e.borderLTRB[0] + e.borderLTRB[2] ||
                    e.height <= e.borderLTRB[1] + e.borderLTRB[3] ||
                    !(AssetImporter.GetAtPath(Root + e.file) is TextureImporter ti))
                    throw new InvalidDataException("Check Cycle UI sprite " + e?.file);
                ti.GetSourceTextureWidthAndHeight(out int width, out int height);
                if (width != e.width || height != e.height)
                    throw new InvalidDataException("Unexpected dimensions " + e.file);
            }
            foreach (var e in data.sprites)
            {
                var t = (TextureImporter)AssetImporter.GetAtPath(Root + e.file);
                var b = e.borderLTRB;
                t.textureType = TextureImporterType.Sprite;
                t.spriteImportMode = SpriteImportMode.Single;
                t.npotScale = TextureImporterNPOTScale.None;
                t.spritePixelsPerUnit = data.pixelsPerUnit;
                t.spriteBorder = new Vector4(b[0], b[3], b[2], b[1]);
                t.alphaSource = TextureImporterAlphaSource.FromInput;
                t.alphaIsTransparency = true;
                t.sRGBTexture = true;
                t.mipmapEnabled = false;
                t.wrapMode = TextureWrapMode.Clamp;
                t.filterMode = FilterMode.Bilinear;
                t.textureCompression = TextureImporterCompression.Uncompressed;
                var settings = new TextureImporterSettings();
                t.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                t.SetTextureSettings(settings);
                t.SaveAndReimport();
            }
            Debug.Log("Cycle UI sprites imported: " + ids.Count);
        }
    }
}
#endif
