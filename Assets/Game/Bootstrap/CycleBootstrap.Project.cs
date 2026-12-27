using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ked.AssetKeys;
using Ked.Samples.UI;
using Ked.Template.Cycle;
using Newtonsoft.Json;
using Ked.Progression;
using UnityEngine;

public partial class CycleBootstrap
{
    private const string ProjectTag = "[프로젝트]";

    private static readonly string[] Features =
    {
        "studioHome", "distributionHome", "display", "previewLine", "seek", "stand", "replaceText", "schedule"
    };
    private const string LockFileName = "player.lock";

    private const string ScriptFileSuffix = ".yarn";
    private const string MoreMotionsFileSuffix = ".motions.json";

    private string _gameFolder;

    private bool ReadsProjectFolder => _gameFolder != null;

    private FileStream _projectLock;
    private byte[] _manifest;
    private string SchedulePath => Path.Combine(_gameFolder, "cycle", "schedule.json");
    private ScheduleRow[] ReadSchedule() =>
        JsonConvert.DeserializeObject<ScheduleRow[]>(File.ReadAllText(SchedulePath));

    private bool TryResolveProjectFolder()
    {
        var args = TemplateLaunch.ApplicationArguments(Environment.GetCommandLineArgs());
        _launch = TemplateLaunch.Resolve(args, "ked-template-cycle", Application.version, Features);
        string project = _launch.Root;
        _manifest = File.ReadAllBytes(Path.Combine(project, "ked-project.json"));
        _gameFolder = Path.Combine(project, "game");
        if (!_launch.Distribution)
        {
            Directory.CreateDirectory(_launch.StudioFolder);
            if (!TryHoldProjectLock(_launch.StudioFolder)) return false;
        }

        string assets = Path.Combine(project, ProjectPictures.AssetsFolderName);
        ProjectPictures.UseFolder(assets);
        ProjectSounds.UseFolder(assets);
        RequireLandscapePicture(AssetKind.Background, CycleLandscape.Harbor);
        RequireLandscapePicture(AssetKind.Portrait, CycleLandscape.Seoha);

        if (_launch.Distribution) return true;
        _notices.RecordTo(Path.Combine(_launch.StudioFolder, PlayerNotices.RecordFileName));

        IgnoreRequestFileAsOfNow();

        Debug.Log($"{ProjectTag} 프로젝트 폴더를 읽는다 — {project}");
        return true;
    }

    private static void RequireLandscapePicture(AssetKind kind, string key)
    {
        if (ProjectPictures.FindPath(kind, key) == null)
            throw new InvalidDataException($"CycleLandscape: {kind} {key} 자료 누락 또는 충돌");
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

    private List<ChapterSource> ReadProjectChapters(ScriptIndex index)
    {
        List<ChapterSource> chapters = new();
        foreach (string id in index.Chapters)
        {
            string path = Path.Combine(index.Folder, id + ProgressionFileSuffix);
            chapters.Add(new ChapterSource(GameFileLabel(path), File.ReadAllText(path)));
        }
        return chapters;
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
    private List<string> _publishedFiles;
    private bool _invalidPublication;

    private List<string> PublishedFiles()
    {
        var paths = FindGameFiles(ProgressionFileSuffix);
        paths.AddRange(FindGameFiles(ScriptFileSuffix));
        paths.Add(Path.Combine(_launch.Script.Folder, "index.json"));
        paths.Add(SchedulePath);
        paths.Add(Path.Combine(_launch.Root, "ked-project.json"));
        return paths;
    }

    private readonly Dictionary<string, DateTime> _gameFileWriteTimes = new(StringComparer.Ordinal);

    private void WatchProjectFolder()
    {
        bool wasInvalid = _invalidPublication;
        try { RefreshPublishedFiles(); }
        catch (Exception error)
        {
            if (!wasInvalid) Debug.LogError($"{ProjectTag} 재생본 갱신 보류: {error.Message}");
            _invalidPublication = true;
        }
        if (_invalidPublication) return;
        ReloadProjectContent(out bool reloaded);

        if (TryFollowRequestFile())
            return;

        if (reloaded && replayLineWhenAuthorAssetsChange)
            ReplayCurrentLine();
    }

    private void ReloadProjectContent(out bool reloaded)
    {
        reloaded = ReloadChangedProjectFiles();

        if (ProjectPictures.Rescan())
            reloaded = true;

        if (ProjectSounds.Rescan())
            reloaded = true;

        if (ReloadChangedCharacters())
            reloaded = true;

        if (reloaded)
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

        return reloaded;
    }

    // 진행과 대사를 함께 검사한 뒤 교체한다. 진행 중인 회차는 기존 일정으로 마친다.
    private void RefreshPublishedFiles()
    {
        var paths = PublishedFiles();
        if (!HaveGameFilesChanged(paths, _publishedFiles) && !_invalidPublication) return;
        if (!_manifest.SequenceEqual(File.ReadAllBytes(Path.Combine(_launch.Root, "ked-project.json"))))
            throw new InvalidDataException("작품 명세 변경. Studio에서 다시 열어 주세요.");
        var next = TemplateLaunch.Resolve(new[] { "--project", _launch.Root, "--ked-launch", "studioHome" },
            "ked-template-cycle", Application.version, Features);
        var chapters = ReadProjectChapters(next.Script);
        var scenario = ProgressionContentLoader.LoadChapters(chapters, "cycle", "사흘의 책갈피");
        var schedule = ReadSchedule();
        if (scenario == null || scenario.Chapters.Count != chapters.Count)
            throw new InvalidDataException("진행 파일 오류");
        CycleFlow.ValidateSchedule(schedule, scenario, 3);
        var scripts = ReadProjectScripts();
        try
        {
            if (scripts.Count != _projectScriptPaths.Count) throw new InvalidDataException("대본 파일 오류");
            _scripts.Reset(scripts);
        }
        finally
        {
            foreach (var script in scripts) Destroy(script);
        }
        KeepStandScript();
        _studio?.Display.Begin(null);
        StopLivePreview();
        _launch = next;
        StartLivePreview();
        _scenarioDef = scenario;
        _schedule = schedule;
        _publishedFiles = paths;
        _invalidPublication = false;
        _linePresentationFlow.InvalidateTimePreview();
        if (IsLinePreview && _rollbackHistory.GetCurrentPoint(out RollbackPoint point))
            GoToLine(point.lineId, "진행 갱신", PreviewTimeUs);
    }

    private bool HaveGameFilesChanged(List<string> found, List<string> before)
    {
        bool changed = !SameFiles(found, before);

        foreach (string path in found)
        {
            if (!File.Exists(path) || HasGameFileChanged(path))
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

        foreach (string path in Directory.GetFiles(_launch.Script.Folder, "*" + suffix, SearchOption.TopDirectoryOnly))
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
