using System;
using System.Collections.Generic;
using System.Linq;
using Ked.Samples.UI;
using Ked.Samples.UI.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class CycleScreenBrowser : EditorWindow
{
    private string _query = "";
    private Vector2 _scroll;
    private KedUIHost _host;
    private List<UIBase> _views;
    private readonly List<string> _errors = new();
    private bool _dirty = true;

    [MenuItem("Tools/KED/UI Screens")]
    private static void Open()
    {
        var window = GetWindow<CycleScreenBrowser>("Cycle UI");
        window.minSize = new Vector2(490, 220);
    }

    private void OnEnable()
    {
        _dirty = true;
        Undo.undoRedoPerformed += Invalidate;
    }

    private void OnDisable() => Undo.undoRedoPerformed -= Invalidate;
    private void OnHierarchyChange() => Invalidate();
    private void OnProjectChange() => Invalidate();
    private void OnFocus() => Invalidate();

    private void Invalidate()
    {
        _dirty = true;
        Repaint();
    }

    private void OnGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("플레이를 종료하면 화면 원본을 편집할 수 있습니다.", MessageType.Info);
            return;
        }

        var scene = SceneManager.GetSceneByPath(CyclePrefabCheck.ScenePath);
        if (!scene.isLoaded)
        {
            if (GUILayout.Button("Cycle 씬 추가로 열기"))
            {
                EditorSceneManager.OpenScene(CyclePrefabCheck.ScenePath, OpenSceneMode.Additive);
                Invalidate();
                GUIUtility.ExitGUI();
            }
            return;
        }
        if (_dirty && Event.current.type == EventType.Layout)
        {
            _dirty = false;
            _errors.Clear();
            var hosts = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<KedUIHost>(true)).ToArray();
            _host = hosts.Length == 1 ? hosts[0] : null;
            _views = _host != null ? _host.CheckScreens(_errors) : null;
        }

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            _query = EditorGUILayout.TextField(_query, EditorStyles.toolbarSearchField);
            if (GUILayout.Button("새로고침", EditorStyles.toolbarButton)) Invalidate();
            if (GUILayout.Button("전체 검사", EditorStyles.toolbarButton))
            {
                Invalidate();
                KedUIValidate.ValidateFromMenu();
            }
        }
        if (_host == null)
        {
            EditorGUILayout.HelpBox("KedUICanvas의 KedUIHost가 하나인지 확인하세요.", MessageType.Error);
            return;
        }

        if (GUILayout.Button($"Cycle   ·   화면 {_views.Count}개   ·   캔버스 열기"))
            FocusScreen(_host.gameObject);
        EditorGUILayout.LabelField("씬에서 직접 편집한 디자인은 해당 프리팹에 Apply하세요. 작업용 위치와 활성 상태는 씬에 남깁니다.", EditorStyles.wordWrappedMiniLabel);
        using var scroll = new EditorGUILayout.ScrollViewScope(_scroll);
        _scroll = scroll.scrollPosition;
        foreach (string error in _errors) EditorGUILayout.HelpBox(error, MessageType.Error);
        int shown = 0;
        foreach (var view in _views)
        {
            if (view == null) continue;
            string key = UIViewKey.Of(view);
            string role = view is IUIRoot ? "Root" : view is IUIPanel ? "Panel" : view is IUIPage ? "Page" : "Overlay";
            if ($"{role} {key} {view.name} {view.GetType().Name}".IndexOf(_query.Trim(), StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            shown++;
            var spec = _host.Presentations.FirstOrDefault(p => p != null && p.presentationId == key);
            using var row = new EditorGUILayout.HorizontalScope(EditorStyles.helpBox);
            using (new EditorGUILayout.VerticalScope())
            {
                EditorGUILayout.LabelField(key, EditorStyles.boldLabel);
                EditorGUILayout.LabelField($"{role}  ·  {view.name}", EditorStyles.miniLabel);
            }
            if (GUILayout.Button("씬 선택", GUILayout.Width(64))) FocusScreen(view.gameObject);
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(view.gameObject);
            using (new EditorGUI.DisabledScope(source == null))
                if (GUILayout.Button(source == null ? "씬 원본" : "프리팹", GUILayout.Width(66)))
                {
                    AssetDatabase.OpenAsset(source);
                    GUIUtility.ExitGUI();
                }
            using (new EditorGUI.DisabledScope(spec == null))
                if (GUILayout.Button(spec != null ? "Presentation" : "연결 누락", GUILayout.Width(94)))
                {
                    Selection.activeObject = spec;
                    EditorGUIUtility.PingObject(spec);
                }
            if (GUILayout.Button("C#", GUILayout.Width(36))) AssetDatabase.OpenAsset(MonoScript.FromMonoBehaviour(view));
        }
        if (shown == 0) EditorGUILayout.LabelField("검색 결과가 없습니다.");
    }

    private static void FocusScreen(GameObject target)
    {
        Selection.activeGameObject = target;
        EditorGUIUtility.PingObject(target);
        var sceneView = SceneView.lastActiveSceneView;
        if (sceneView == null || target.transform is not RectTransform rect) return;
        // 비활성 화면은 렌더러가 없어도 편집 위치를 찾을 수 있어야 한다.
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        var bounds = new Bounds(corners[0], Vector3.zero);
        foreach (var point in corners) bounds.Encapsulate(point);
        if (bounds.size.sqrMagnitude > 0) sceneView.Frame(bounds, false);
    }
}
