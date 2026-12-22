using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;

namespace Ked.Samples.UI.Editor
{
    internal static class CyclePrefabCheck
    {
        public const string ScenePath = "Assets/Cycle/Scenes/Cycle.unity";

        public static void Check(List<string> problems)
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var hosts = roots.SelectMany(r => r.GetComponentsInChildren<KedUIHost>(true)).ToArray();
                var games = roots.SelectMany(r => r.GetComponentsInChildren<CycleBootstrap>(true)).ToArray();
                if (hosts.Length != 1 || games.Length != 1)
                {
                    problems.Add("Cycle 씬에 KedUIHost와 CycleBootstrap이 하나씩 필요합니다.");
                    return;
                }
                using var game = new SerializedObject(games[0]);
                if (game.FindProperty("_kedUI").objectReferenceValue != hosts[0] ||
                    !hosts[0].isActiveAndEnabled || !games[0].isActiveAndEnabled)
                    problems.Add("CycleBootstrap과 KedUIHost의 활성 상태 및 연결을 확인하세요.");
                CheckCanvas(hosts[0], problems);
            }
            finally
            {
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void CheckCanvas(KedUIHost host, List<string> problems)
        {
            var screens = host.CheckScreens(problems);
            foreach (var view in screens)
            {
                CheckPrefab(view, problems);
                string key = UIViewKey.Of(view);
                string path = KedUIUnits.Rules.PresentationPath(view.GetType(), key, null);
                var expected = AssetDatabase.LoadAssetAtPath<UIPresentationSpec>(path);
                if (expected == null || !host.Presentations.Contains(expected) || expected.presentationId != key)
                    problems.Add($"화면과 같은 폴더의 Presentation을 연결하세요. {path}");
            }
            foreach (var spec in host.Presentations)
                if (spec != null)
                    UIScreenValidation.CheckPresentation(spec, AssetDatabase.GetAssetPath(spec), problems, true);

            foreach (var type in TypeCache.GetTypesDerivedFrom<UIBase>())
            {
                if (type.Assembly != typeof(PlayScreen).Assembly || type.IsAbstract || type.ContainsGenericParameters)
                    continue;
                if ((typeof(IUIRoot).IsAssignableFrom(type) || typeof(IUIPanel).IsAssignableFrom(type) ||
                     typeof(IUIPage).IsAssignableFrom(type) || typeof(IUIOverlay).IsAssignableFrom(type)) &&
                    !screens.Exists(view => view.GetType() == type))
                    problems.Add($"캔버스에서 화면 누락 {type.Name}");
            }

            UIScreenValidation.CheckRefs(host.gameObject, problems, true);
            foreach (var view in screens)
            {
                if (view is not (CycleTitle or CycleHarbor or CycleEnding or CycleProblem or CycleSettings))
                    continue;
                using var data = new SerializedObject(view);
                var property = data.GetIterator();
                while (property.NextVisible(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.name == "m_Script")
                        continue;
                    var target = property.objectReferenceValue;
                    var node = target is Component component ? component.gameObject : target as GameObject;
                    if (node == null || !node.transform.IsChildOf(view.transform))
                        problems.Add($"{view.name} 내부 연결을 확인하세요. {property.propertyPath}");
                }
            }
            foreach (var look in host.GetComponentsInChildren<CycleButtonLook>(true))
                if (!look.HasReferences) problems.Add($"버튼 연결 누락 {look.name}");
        }

        private static void CheckPrefab(UIBase view, List<string> problems)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(view.gameObject);
            var type = view.GetType();
            string path = KedUIUnits.Rules.PrefabPath(type, type.Name, null);
            if (source == null || AssetDatabase.GetAssetPath(source) != path)
            {
                problems.Add($"{view.name}의 원본 프리팹을 확인하세요. {path}");
                return;
            }
            if (PrefabUtility.GetOutermostPrefabInstanceRoot(view.gameObject) != view.gameObject) return;
            foreach (var change in PrefabUtility.GetPropertyModifications(view.gameObject) ?? System.Array.Empty<PropertyModification>())
            {
                if (change.target is GameObject go && change.propertyPath == "m_IsActive" && go.GetComponent<UIBase>() != null)
                    continue;
                if (change.target is RectTransform rect && rect.GetComponent<UIBase>() != null &&
                    (change.propertyPath.StartsWith("m_AnchoredPosition.") || PrefabUtility.IsDefaultOverride(change)))
                    continue;
                Debug.LogWarning($"[Cycle] {view.name}에 씬 변경이 있습니다. 원본에 반영할 항목은 Overrides에서 Apply하세요. {change.propertyPath}", view);
                break;
            }
        }
    }
}
