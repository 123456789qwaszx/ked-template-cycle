using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class PlayerPackager
{
    // template_bundle.py가 검증한 빈 작업 디렉터리에서만 실행한다. 예외는 Unity로 전파한다.
    public static void BuildTemplate()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("batchmode 전용입니다.");
        if (Application.unityVersion != "6000.3.16f1") throw new InvalidDataException("Unity 6000.3.16f1 required.");
        string target = Environment.GetEnvironmentVariable("KED_BUILD_STAGE");
        if (string.IsNullOrEmpty(target) || !Path.IsPathRooted(target) ||
            !Directory.Exists(target) || Directory.EnumerateFileSystemEntries(target).Any())
            throw new InvalidDataException("비어 있는 별도 KED_BUILD_STAGE가 필요합니다.");

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0 || scenes[0] != "Assets/Cycle/Scenes/Cycle.unity")
            throw new InvalidDataException("시작 씬을 확인하세요.");
        if (!Ked.Samples.UI.Editor.KedUIValidate.Validate(out string message))
            throw new InvalidDataException(message);
        Debug.Log(message);
        var page = Resources.Load<Ked.Samples.UI.CycleScreen>("KedUI/CycleScreen");
        if (!page) throw new InvalidDataException("CycleScreen 프리팹이 없습니다.");
        var sprites = new SerializedObject(page).FindProperty("art");
        if (sprites.arraySize != 57 || Enumerable.Range(0, sprites.arraySize).Any(i => !sprites.GetArrayElementAtIndex(i).objectReferenceValue))
            throw new InvalidDataException("Cycle UI 스프라이트를 확인하세요.");
        string exe = Path.Combine(target, "KedPlayer.exe");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes, locationPathName = exe,
            target = BuildTarget.StandaloneWindows64, options = BuildOptions.None,
            extraScriptingDefines = Environment.GetEnvironmentVariable("KED_CAPTURE_TEST") == "1"
                ? new[] { "KED_CYCLE_QA" } : Array.Empty<string>()
        });
        if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0 || !File.Exists(exe))
            throw new InvalidOperationException($"Windows 빌드 실패 ({report.summary.result})");
        Debug.Log($"KED_BUILD_OK {PlayerSettings.bundleVersion} {string.Join(",", scenes)}");
    }
}
