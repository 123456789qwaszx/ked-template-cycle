using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Ked.Samples.UI.Editor
{
    /// <summary>씬 연결과 Screens 폴더의 프리팹, 키, Presentation을 함께 검사한다.</summary>
    public static class KedUIValidate
    {
        [MenuItem("Tools/KED/Validate UI")]
        public static void ValidateFromMenu()
        {
            bool ok = Validate(out string report);

            if (ok)
                Debug.Log(report);
            else
                Debug.LogError(report);

            EditorUtility.DisplayDialog(
                "Ked UI",
                ok ? "검사에서 문제가 없습니다. 콘솔에 보고가 있습니다." : "문제가 있습니다. 콘솔의 보고를 확인하세요.",
                "확인");
        }

        /// <summary>배치 모드용. Unity가 이 프로젝트를 열고 있으면 배치 모드는 프로젝트를 열지 못한다.</summary>
        public static void ValidateBatch()
        {
            bool ok = Validate(out string report);
            Debug.Log(report);

            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Validate(out string report)
        {
            var problems = new List<string>();
            string checkedLine = Run(problems);

            report = UIScreenValidation.Report("[Ked UI]", checkedLine, problems);
            return problems.Count == 0;
        }

        /// <summary>검사를 돌려 problems에 더하고, 무엇을 몇 개 봤는지 한 줄로 돌려준다.</summary>
        public static string Run(List<string> problems) => Run(problems, null);

        // 빌더는 자신이 채택한 화면을 지정한다. 단독 검사는 실제로 생성된 화면을 대상으로 한다.
        public static string Run(List<string> problems, IReadOnlyCollection<Type> requiredViews)
        {
            KedUIUnits.Art(problems);

            if (!AssetDatabase.IsValidFolder(KedUIUnits.UnitsDir))
            {
                problems.Add($"화면 폴더가 없습니다. {KedUIUnits.UnitsDir}");
                return "화면 묶음 0";
            }

            string screens = UIScreenValidation.Run(
                new[] { KedUIUnits.UnitsDir },
                problems,
                UIScreenChecks.WidgetRefs | UIScreenChecks.PresentationIds);

            CheckLetter(problems);
            CyclePrefabCheck.Check(problems);
            int units = KedUIUnits.Rules.Audit(problems);
            int keys = CheckKeys(problems, requiredViews);

            return $"화면 묶음 {units} · {screens} · 화면 키 {keys}";
        }

        private static void CheckLetter(List<string> problems)
        {
            string path = KedUIUnits.UnitsDir + "/Play/Prefabs/PlayScreen.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || !prefab.TryGetComponent<PlayScreen>(out var play))
            {
                problems.Add($"PlayScreen 프리팹을 확인하세요. {path}");
                return;
            }

            var data = new SerializedObject(play);
            var root = data.FindProperty("evening")?.objectReferenceValue as GameObject;
            if (root == null || root == prefab || root.activeSelf || !root.transform.IsChildOf(play.transform))
            {
                problems.Add("PlayScreen의 evening에 비활성 편지 루트를 연결하세요.");
                return;
            }

            foreach (string field in new[] { "letterBody", "foldButton" })
            {
                var part = data.FindProperty(field)?.objectReferenceValue as Component;
                if (part == null || !part.transform.IsChildOf(root.transform))
                    problems.Add($"PlayScreen의 {field}에 편지 루트 아래의 컴포넌트를 연결하세요.");
            }
        }


        private static int CheckKeys(List<string> problems, IReadOnlyCollection<Type> requiredViews)
        {
            var required = requiredViews == null ? null : new HashSet<Type>(requiredViews);
            Assembly bundle = typeof(PlayScreen).Assembly;
            int count = 0;

            foreach (Type type in TypeCache.GetTypesDerivedFrom<UIBase>())
            {
                if (type.Assembly != bundle || type.IsAbstract || type.IsGenericTypeDefinition)
                    continue;

                count++;
                string key = UIViewKey.Of(type);

                if (!key.StartsWith("Ked.", StringComparison.Ordinal) &&
                    !key.StartsWith("Cycle.", StringComparison.Ordinal))
                    problems.Add($"화면 키 접두사를 확인하세요. {type.FullName} ({key})");

                bool registered = typeof(IUIRoot).IsAssignableFrom(type) || typeof(IUIPanel).IsAssignableFrom(type) ||
                                  typeof(IUIPage).IsAssignableFrom(type) || typeof(IUIOverlay).IsAssignableFrom(type);
                if (!registered || (required != null && !required.Contains(type)))
                    continue;
                if (KedUIUnits.Rules.UnitOf(type) == null)
                {
                    problems.Add($"화면 스크립트의 원본 묶음을 찾지 못했다. {type.Name}");
                    continue;
                }

                string prefab = KedUIUnits.Rules.PrefabPath(type, type.Name, null);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefab) == null)
                {
                    problems.Add($"필수 화면 프리팹 없음: {prefab}");
                }

                string path = KedUIUnits.Rules.PresentationPath(type, key, null);
                var spec = AssetDatabase.LoadAssetAtPath<UIPresentationSpec>(path);

                if (spec == null)
                    problems.Add($"Presentation 없음: {path} ({type.Name})");
                else if (spec.presentationId != key)
                    problems.Add($"presentationId가 화면 키와 다르다: {path} ('{spec.presentationId}', 키 '{key}')");
            }

            return count;
        }
    }
}
