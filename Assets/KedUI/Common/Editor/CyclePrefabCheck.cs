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
            foreach (var title in screens.OfType<CycleTitle>())
            {
                var source = PrefabUtility.GetCorrespondingObjectFromSource(title.gameObject);
                if (source == null || AssetDatabase.GetAssetPath(source) != "Assets/KedUI/Title/Prefabs/CycleTitle.prefab")
                {
                    problems.Add("타이틀은 지정된 원본 프리팹의 인스턴스여야 합니다.");
                    continue;
                }
                foreach (var change in PrefabUtility.GetPropertyModifications(title.gameObject) ?? System.Array.Empty<PropertyModification>())
                {
                    if (change.target == source && change.propertyPath == "m_IsActive") continue;
                    if (change.target == source.transform && PrefabUtility.IsDefaultOverride(change)) continue;
                    problems.Add($"타이틀 씬 오버라이드를 원본 프리팹에서 정리하세요. {change.propertyPath}");
                }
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
            void Screen<T>() where T : UIBase
            {
                var views = host.GetComponentsInChildren<T>(true);
                string key = UIViewKey.Of(typeof(T));
                if (views.Length != 1)
                    problems.Add($"{key} 화면을 하나씩 연결하세요.");
                foreach (var view in views)
                {
                    using var serialized = new SerializedObject(view);
                    var property = serialized.GetIterator();
                    while (property.NextVisible(true))
                    {
                        if (property.propertyType == SerializedPropertyType.ObjectReference &&
                            property.objectReferenceValue == null)
                            problems.Add($"{key} 연결 누락 {property.propertyPath}");
                    }
                }
            }
            Screen<CycleTitle>();
            Screen<CycleHarbor>();
            Screen<CycleEnding>();
            Screen<CycleProblem>();
            Screen<CycleSettings>();

            foreach (var look in host.GetComponentsInChildren<CycleButtonLook>(true))
                if (!look.HasReferences) problems.Add($"버튼 연결 누락 {look.name}");
        }
    }
}
