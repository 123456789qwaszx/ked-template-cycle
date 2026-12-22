using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Ked.Samples.UI.Editor
{
    internal static class CyclePrefabCheck
    {
        public static void Check(List<string> problems)
        {
            var host = Resources.Load<KedUIHost>(KedUIHost.ResourcePath);
            if (host == null)
            {
                problems.Add("KedUICanvas 프리팹이 없습니다.");
                return;
            }

            var screens = host.CheckScreens(problems);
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
