using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Ked.Progression;
using UnityEngine;

public partial class CycleBootstrap
{
    private const string ProjectTag = "[프로젝트]";

    private const string ProjectArgument = "--project";

    private const string BundledSampleFolderName = "sample-project";
    private const string GameFolderName = "game";
    private const string LockFileName = "player.lock";

    private const string StoryFolderName = "story";
    private const string ScriptFileSuffix = ".yarn";
    private const string MoreMotionsFileSuffix = ".motions.json";

    private string _gameFolder;

    private bool ReadsProjectFolder => _gameFolder != null;

    private FileStream _projectLock;

    private bool TryResolveProjectFolder()
    {
        string given = ReadCommandLineArgument(ProjectArgument);
        string[] args = Environment.GetCommandLineArgs();
        if (string.IsNullOrEmpty(given) && TemplateLaunch.HasBindingArgs(args))
        {
            Debug.LogError("[KED] 절대 작품 경로가 필요합니다.");
            return false;
        }

        if (string.IsNullOrEmpty(given))
        {
            if (Application.isEditor)
            {
                given = (projectFolder ?? "").Trim();

                if (given.Length == 0)
                    given = BundledSampleFolderName;
            }
            else
            {

                given = BundledSampleFolderName;

                string player = Path.GetDirectoryName(Application.dataPath);
                if (File.Exists(Path.Combine(player, "..", "ked-template.json")))
                {
                    try
                    {
                        given = TemplateLaunch.SampleCopy(player, Application.persistentDataPath,
                            "ked-template-cycle", Application.version);
                    }
                    catch (Exception error)
                    {
                        Debug.LogError($"[KED] 견본을 복사할 수 없습니다. {error.Message}");
                        return false;
                    }
                }
                if (!Directory.Exists(Path.Combine(ToAbsolutePath(given), GameFolderName)))
                {
                    Debug.LogError(
                        $"{ProjectTag} 프로젝트를 주지 않았다 — 세우지 않는다. " +
                        $"런처나 툴의 「재생」으로 켜거나, 명령줄에서 KedPlayer.exe {ProjectArgument} <프로젝트 폴더>로 켠다. " +
                        $"(실행 파일 곁에 견본 '{BundledSampleFolderName}'도 없다)");
                    return false;
                }
            }
        }

        string project;

        try
        {
            project = ToAbsolutePath(given);
        }
        catch (Exception error)
        {
            Debug.LogError($"{ProjectTag} 프로젝트 폴더 '{given}'은 경로로 읽을 수 없다 — 세우지 않는다. ({error.Message})");
            return false;
        }

        try
        {
            _launch = TemplateLaunch.Resolve(args, project, "ked-template-cycle", Application.version);
        }
        catch (Exception e)
        {
            Debug.LogError($"[KED] {e.Message}");
            return false;
        }
        string game = Path.Combine(project, GameFolderName);

        if (!Directory.Exists(game))
        {
            Debug.LogError(
                $"{ProjectTag} 프로젝트 폴더 '{project}'에 {GameFolderName} 폴더가 없다 — 세우지 않는다. " +
                (Application.isEditor
                    ? "CycleBootstrap의 Project Folder를 고친다."
                    : $"명령줄의 {ProjectArgument}를 고친다."));
            return false;
        }

        if (_launch?.Distribution != true && !TryHoldProjectLock(project))
            return false;

        _gameFolder = game;

        ProjectPictures.UseFolder(Path.Combine(project, ProjectPictures.AssetsFolderName));

        ProjectSounds.UseFolder(Path.Combine(project, ProjectPictures.AssetsFolderName));

        if (_launch?.Distribution == true) return true;
        _notices.RecordTo(Path.Combine(project, PlayerNotices.RecordFileName));

        IgnoreRequestFileAsOfNow();

        Debug.Log($"{ProjectTag} 프로젝트 폴더를 읽는다 — {project}");
        return true;
    }

    private bool TryHoldProjectLock(string project)
    {
        string path = Path.Combine(project, LockFileName);

        try
        {

            _projectLock = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch (IOException error)
        {
            Debug.LogError(
                $"{ProjectTag} 이 프로젝트의 플레이어가 이미 켜져 있다 — 세우지 않는다. " +
                $"켜져 있는 플레이어(또는 유니티 에디터의 재생)를 쓰거나, 그것을 끄고 다시 켠다. ('{path}' — {error.Message})");
            return false;
        }
        catch (Exception error)
        {
            Debug.LogError($"{ProjectTag} 잠금 파일 '{path}'을 쥐지 못했다 — 세우지 않는다. 폴더에 쓸 수 있는지 본다. ({error.Message})");
            return false;
        }
    }

    private void ReleaseProjectLock()
    {
        _projectLock?.Dispose();
        _projectLock = null;
    }

    private static string ReadCommandLineArgument(string name)
    {
        string[] arguments = Environment.GetCommandLineArgs();

        for (int i = 0; i < arguments.Length - 1; i++)
        {
            if (arguments[i] == name)
                return arguments[i + 1].Trim();
        }

        return null;
    }

    private static string ToAbsolutePath(string path)
    {
        if (Path.IsPathRooted(path))
            return Path.GetFullPath(path);

        string root = Path.GetDirectoryName(Application.dataPath);
        return Path.GetFullPath(Path.Combine(root, path));
    }

    private string ProjectSaveRoot()
    {
        if (_launch != null) return _launch.SaveRoot(Application.persistentDataPath);
        string project = Path.GetDirectoryName(_gameFolder);
        string name = Path.GetFileName(project);

        string pathKey = Hash128.Compute(project.ToLowerInvariant()).ToString().Substring(0, 8);

        return Path.Combine(Application.persistentDataPath, "saves-project", $"{name}-{pathKey}");
    }

    private List<ChapterSource> ReadProjectChapters()
    {
        List<ChapterSource> chapters = new();

        _storyOfChapterId.Clear();
        _projectChapterPaths = FindGameFiles(ProgressionFileSuffix);

        foreach (string path in _projectChapterPaths)
        {
            string json = ReadGameFile(path);

            if (json == null)
                continue;

            string label = GameFileLabel(path);
            chapters.Add(new ChapterSource(label, json));

            string story = StoryOf(label);
            string chapterId = ReadChapterId(json);

            if (story != null && !string.IsNullOrEmpty(chapterId))
                _storyOfChapterId[chapterId] = story;
        }

        return chapters;
    }

    private readonly Dictionary<string, string> _storyOfChapterId = new(StringComparer.Ordinal);

    private static string StoryOf(string label)
    {
        string[] parts = label.Split('/');

        return parts.Length >= 3 && string.Equals(parts[0], StoryFolderName, StringComparison.OrdinalIgnoreCase)
            ? parts[1]
            : null;
    }

    [Serializable]
    private sealed class ChapterIdOnly
    {
        public string ChapterId;
    }

    private static string ReadChapterId(string json)
    {
        try
        {
            return JsonUtility.FromJson<ChapterIdOnly>(json)?.ChapterId;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private List<DialogueScriptAsset> ReadProjectScripts()
    {
        List<DialogueScriptAsset> scripts = new();

        _projectScriptPaths = FindGameFiles(ScriptFileSuffix);

        foreach (string path in _projectScriptPaths)
        {
            DialogueScriptAsset script = ReadProjectScript(path);

            if (script != null)
                scripts.Add(script);
        }

        return scripts;
    }

    private DialogueScriptAsset ReadProjectScript(string path)
    {
        string source = ReadGameFile(path);

        if (source == null)
            return null;

        string file = GameFileLabel(path);
        List<string> unbaked = new();
        List<string> notes = new();
        DialogueScriptAsset script;

        try
        {
            script = DialogueScriptAsset.FromSource(file, source, unbaked, notes);
        }
        catch (Exception error)
        {
            Debug.LogError($"{ScriptTag} {file} — 굽다 예외: {error}");
            return null;
        }

        foreach (string problem in unbaked)
            Debug.LogError($"{ScriptTag} {problem}");

        foreach (string note in notes)
            Debug.LogWarning($"{ScriptTag} {note}");

        script.name = Path.GetFileNameWithoutExtension(path);
        return script;
    }

    private bool TryReadProjectMotions(out MotionLibrary motions)
    {
        motions = MotionLibrary.Empty;

        _projectMotionPaths = FindProjectMotionFiles();

        bool allRead = true;

        foreach (string path in _projectMotionPaths)
        {
            string label = GameFileLabel(path);
            string json = ReadGameFile(path);

            if (json == null || !TryParseMotions(json, label, out MotionLibrary parsed))
            {
                allRead = false;
                continue;
            }

            motions = motions.With(parsed, label);
        }

        return allRead;
    }

    private bool TryReadProjectEmojis(out EmojiLibrary emojis)
    {
        emojis = EmojiLibrary.Empty;

        _projectEmojiPaths = FindProjectEmojiFiles();

        if (_projectEmojiPaths.Count == 0)
            return true;

        string path = _projectEmojiPaths[0];
        string json = ReadGameFile(path);

        if (json == null)
            return false;

        return TryParseEmojis(json, GameFileLabel(path), out emojis);
    }

    private List<string> FindProjectMotionFiles()
    {
        List<string> paths = new();
        string first = Path.Combine(_gameFolder, MotionLibrary.BundleFileName);

        if (File.Exists(first))
            paths.Add(first);

        paths.AddRange(FindGameFiles(MoreMotionsFileSuffix));
        return paths;
    }

    private List<string> FindProjectEmojiFiles()
    {
        List<string> paths = new();
        string path = Path.Combine(_gameFolder, EmojiLibrary.BundleFileName);

        if (File.Exists(path))
            paths.Add(path);

        return paths;
    }

    private List<string> _projectMotionPaths = new();
    private List<string> _projectEmojiPaths = new();
    private List<string> _projectScriptPaths = new();
    private List<string> _projectChapterPaths = new();

    private string _chapterSignature;

    private readonly Dictionary<string, DateTime> _gameFileWriteTimes = new(StringComparer.Ordinal);

    private void WatchProjectFolder()
    {
        ReloadProjectContent(out bool reloaded, out bool progressionChanged);

        if (TryFollowRequestFile())
            return;

        if (progressionChanged)
        {
            ReturnAfterProgressionChange();
            return;
        }

        if (reloaded && replayLineWhenAuthorAssetsChange)
            ReplayCurrentLine();
    }

    private void ReloadProjectContent(out bool reloaded, out bool progressionChanged)
    {
        reloaded = ReloadChangedProjectFiles();

        if (ProjectPictures.Rescan())
            reloaded = true;

        if (ProjectSounds.Rescan())
            reloaded = true;

        if (ReloadChangedCharacters())
            reloaded = true;
        progressionChanged = ReloadChangedProgression();

        if (reloaded || progressionChanged)
            _linePresentationFlow.InvalidateTimePreview();
    }

    private bool ReloadChangedProjectFiles()
    {

        bool motionsChanged = HaveGameFilesChanged(FindProjectMotionFiles(), _projectMotionPaths);
        bool emojisChanged = HaveGameFilesChanged(FindProjectEmojiFiles(), _projectEmojiPaths);

        bool reloaded = false;

        if (motionsChanged && ReloadMotions())
            reloaded = true;

        if (emojisChanged && ReloadEmojis())
            reloaded = true;

        if (ReloadChangedProjectScripts())
            reloaded = true;

        return reloaded;
    }

    private bool ReloadChangedProjectScripts()
    {
        List<string> found = FindGameFiles(ScriptFileSuffix);

        if (!SameFiles(found, _projectScriptPaths))
        {

            List<DialogueScriptAsset> scripts = ReadProjectScripts();

            _scripts.Reset(scripts);
            DestroyScriptAssets(scripts);

            KeepStandScript();

            Debug.Log(
                $"{ScriptTag} 대본 파일이 생기거나 없어졌다 — 목록을 다시 세웠다" +
                $"(대본 {_scripts.FileCount}개 · 에피소드 {_scripts.EpisodeCount}개).", this);

            return true;
        }

        bool replaced = false;

        foreach (string path in found)
        {
            if (!HasGameFileChanged(path))
                continue;

            DialogueScriptAsset script = ReadProjectScript(path);

            if (script == null)
                continue;

            if (ReplaceDialogueScript(script))
                replaced = true;

            Destroy(script);
        }

        return replaced;
    }

    private static void DestroyScriptAssets(List<DialogueScriptAsset> scripts)
    {
        foreach (DialogueScriptAsset script in scripts)
            Destroy(script);
    }

    private bool ReloadChangedProgression()
    {
        if (!HaveGameFilesChanged(FindGameFiles(ProgressionFileSuffix), _projectChapterPaths))
            return false;

        List<ChapterSource> chapters = ReadProjectChapters();

        string signature = SignatureOf(chapters);

        if (signature == _chapterSignature)
            return false;

        ScenarioDefinition scenario = ProgressionContentLoader.LoadChapters(chapters, "story", "스토리");

        if (scenario == null || scenario.Chapters.Count < chapters.Count)
        {
            Debug.LogError($"{ProjectTag} 진행 JSON을 다시 싣지 못했다 — 옛 진행을 그대로 쓴다. 파일이 다시 바뀌면 다시 읽는다.", this);
            return false;
        }

        if (!ValidateScenario(scenario)) return false;
        _scenarioDef = scenario;
        _chapterSignature = signature;

        Debug.Log($"{ProjectTag} 진행을 다시 읽었다 — 챕터 {scenario.Chapters.Count}개.", this);
        return true;
    }

    private void ReturnAfterProgressionChange()
    {
        if (!InPreview || !IsLinePreview) return;
        if (_rollbackHistory.GetCurrentPoint(out RollbackPoint point))
            GoToLine(point.lineId, "진행 갱신", true, atUs: PreviewTimeUs);
    }

    private static string SignatureOf(List<ChapterSource> chapters)
    {
        StringBuilder all = new();

        foreach (ChapterSource chapter in chapters)
            all.Append(chapter.Name).Append('\n').Append(chapter.Json).Append('\n');

        return Hash128.Compute(all.ToString()).ToString();
    }

    private bool HaveGameFilesChanged(List<string> found, List<string> before)
    {
        bool changed = !SameFiles(found, before);

        foreach (string path in found)
        {
            if (HasGameFileChanged(path))
                changed = true;
        }

        return changed;
    }

    private static bool SameFiles(List<string> a, List<string> b)
    {
        if (a.Count != b.Count)
            return false;

        for (int i = 0; i < a.Count; i++)
        {
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    private bool HasGameFileChanged(string path)
    {
        if (!File.Exists(path))
            return false;

        DateTime writeTime = File.GetLastWriteTimeUtc(path);

        if (_gameFileWriteTimes.TryGetValue(path, out DateTime seen) && seen == writeTime)
            return false;

        _gameFileWriteTimes[path] = writeTime;
        return true;
    }

    private RoleAnchorTuningDBSO _roleTuning;
    private EmojiLocatorTuningDBSO _emojiLocatorTuning;

    private string _characterStamp = "";
    private string _pendingCharacterStamp;

    private string ProjectPortraitsFolder => ReadsProjectFolder
        ? Path.Combine(Path.GetDirectoryName(_gameFolder), ProjectPictures.AssetsFolderName, ProjectPictures.PortraitsFolder)
        : null;

    private void CreateCharacterTables()
    {
        _roleTuning = ScriptableObject.CreateInstance<RoleAnchorTuningDBSO>();
        _emojiLocatorTuning = ScriptableObject.CreateInstance<EmojiLocatorTuningDBSO>();

        ReadProjectCharacters();
    }

    private void ReadProjectCharacters()
    {
        string folder = ProjectPortraitsFolder;

        foreach (string problem in ProjectCharacters.Fill(folder, _roleTuning, _emojiLocatorTuning))
            Debug.LogError($"{ProjectTag} {problem}");

        _characterStamp = ProjectCharacters.StampOf(folder);
    }

    private bool ReloadChangedCharacters()
    {
        string now = ProjectCharacters.StampOf(ProjectPortraitsFolder);

        if (now == _characterStamp)
        {
            _pendingCharacterStamp = null;
            return false;
        }

        if (now != _pendingCharacterStamp)
        {
            _pendingCharacterStamp = now;
            return false;
        }

        _pendingCharacterStamp = null;
        ReadProjectCharacters();

        Debug.Log($"{ProjectTag} 인물의 설정(character.json)이 바뀌었다 — 다시 읽었다.", this);
        return true;
    }

    private List<string> FindGameFiles(string suffix)
    {
        List<string> paths = new();

        foreach (string path in Directory.GetFiles(suffix == MoreMotionsFileSuffix ? _gameFolder : Path.Combine(_gameFolder, "story", _launch?.Story ?? "cycle"), "*" + suffix, SearchOption.AllDirectories))
        {

            if (path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                paths.Add(path);
        }

        paths.Sort(StringComparer.Ordinal);
        return paths;
    }

    private string ReadGameFile(string path)
    {
        try
        {
            _gameFileWriteTimes[path] = File.GetLastWriteTimeUtc(path);
            return File.ReadAllText(path);
        }
        catch (Exception error)
        {
            _gameFileWriteTimes.Remove(path);
            Debug.LogError($"{ProjectTag} {GameFileLabel(path)}을 읽지 못했다 — {error.Message}");
            return null;
        }
    }

    private string GameFileLabel(string path)
        => path.Substring(_gameFolder.Length).TrimStart('\\', '/').Replace('\\', '/');

}
