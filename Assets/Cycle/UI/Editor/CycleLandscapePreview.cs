using System;
using System.Collections.Generic;
using System.IO;
using Ked.AssetKeys;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ked.Samples.UI.Editor
{
    // Sample artwork is external to Assets. Image.overrideSprite is not serialized.
    [InitializeOnLoad]
    internal static class CycleLandscapePreview
    {
        private static readonly Dictionary<string, Sprite> Pictures = new();
        private static readonly List<Image> Targets = new();

        static CycleLandscapePreview()
        {
            PrefabStage.prefabStageOpened += Preview;
            PrefabStage.prefabStageClosing += _ => Clear();
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
            EditorApplication.delayCall += () => Preview(PrefabStageUtility.GetCurrentPrefabStage());
        }

        private static void Preview(PrefabStage stage)
        {
            Clear();
            if (stage == null || stage.prefabContentsRoot == null || EditorApplication.isPlaying) return;
            var landscapes = stage.prefabContentsRoot.GetComponentsInChildren<CycleLandscape>(true);
            if (landscapes.Length == 0) return;

            // The prefab stage runs outside playback. Keep its temporary texture cache independent.
            string root = Path.Combine(Application.dataPath, "..", "sample-project");
            try
            {
                ProjectPictures.UseFolder(Path.Combine(root, "assets"));
                string background = ProjectPictures.FindPath(AssetKind.Background, CycleLandscape.Harbor);
                string portrait = ProjectPictures.FindPath(AssetKind.Portrait, CycleLandscape.Seoha);
                foreach (var landscape in landscapes)
                {
                    using var data = new SerializedObject(landscape);
                    Show(data.FindProperty("background").objectReferenceValue as Image, background);
                    Show(data.FindProperty("portrait").objectReferenceValue as Image, portrait);
                }
            }
            finally { ProjectPictures.Close(); }
        }

        private static void Show(Image image, string file)
        {
            if (image == null || file == null) return;
            if (!Pictures.TryGetValue(file, out var sprite))
            {
                string path = Path.Combine(Application.dataPath, "..", "sample-project", file);
                if (!File.Exists(path)) return;
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    if (!texture.LoadImage(File.ReadAllBytes(path), true)) return;
                    sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                        new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                    sprite.hideFlags = HideFlags.HideAndDontSave;
                    Pictures.Add(file, sprite);
                }
                catch (Exception error)
                {
                    Debug.LogWarning($"[Cycle] {file} 미리보기 실패 {error.Message}");
                    return;
                }
                finally
                {
                    if (sprite == null) Object.DestroyImmediate(texture);
                }
            }
            image.overrideSprite = sprite;
            Targets.Add(image);
        }

        private static void Clear()
        {
            foreach (var target in Targets)
                if (target != null) target.overrideSprite = null;
            Targets.Clear();
            foreach (var sprite in Pictures.Values)
            {
                if (sprite == null) continue;
                var texture = sprite.texture;
                Object.DestroyImmediate(sprite);
                if (texture != null) Object.DestroyImmediate(texture);
            }
            Pictures.Clear();
        }
    }
}
