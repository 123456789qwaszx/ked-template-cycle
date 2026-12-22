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

            var data = new SerializedObject(host);
            var specs = data.FindProperty("presentations");
            var ids = new HashSet<string>();
            for (int i = 0; i < specs.arraySize; ++i)
            {
                var spec = specs.GetArrayElementAtIndex(i).objectReferenceValue as UIPresentationSpec;
                if (spec == null || !ids.Add(spec.presentationId))
                    problems.Add($"KedUICanvas Presentation 연결 오류 [{i}]");
            }

            void Screen<T>() where T : UIBase
            {
                var views = host.GetComponentsInChildren<T>(true);
                string key = UIViewKey.Of(typeof(T));
                if (views.Length != 1 || !ids.Contains(key))
                    problems.Add($"{key} 화면과 Presentation을 하나씩 연결하세요.");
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
            foreach (var field in new[] { "headingFont", "fallbackFont" })
                if (data.FindProperty(field).objectReferenceValue == null)
                    problems.Add($"KedUICanvas 글꼴 연결 누락 {field}");
        }
    }
}
