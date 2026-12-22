using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Ked.Progression;
using Ked.Progression.Save;
using Ked.Template.Cycle;
using Ked.Samples.UI;
using Newtonsoft.Json;
using UnityEngine;

public partial class CycleBootstrap : MonoBehaviour, IPlaybackHost
{
    [SerializeField] private string projectFolder = "sample-project";
    [SerializeField] private bool showProblemsOnScreen = true;
    [SerializeField] private PresentationUIRoot stage;
    [SerializeField] private AudioSystem audioSystem;
    [SerializeField] private DialogueSpeakerPresentationPolicyDBSO speakerPolicyDb;
    [SerializeField] private CharacterFocusTuningDBSO characterFocusTuningDb;
    [SerializeField] private CharacterVisualFocusPresetDBSO characterVisualFocusPresetDb;
    [SerializeField] private CharacterDepthTuningSO characterDepthTuning;
    [SerializeField] private float depthResponseStrength = 1f;
    [SerializeField] private CommandExecutor commandExecutor;
    [SerializeField] private EllipsisBreathTypewriter ellipsisBreathTypewriter;
    [SerializeField] private AutoAdvanceScheduler autoAdvanceScheduler;
    [SerializeField] private string saveContentVersion = "cycle-1";
    [SerializeField] private AdvanceInputPoller vnAdvanceInputPoller;
    [SerializeField] private RectTransform rigPrefab;
    [SerializeField] private bool replayLineWhenAuthorAssetsChange = true;
    [SerializeField] private Vector2 emojiDefaultRootSpace = new(0f, 800f);
    [SerializeField] private bool enableEquivalenceHarness;
    [SerializeField] private MonoBehaviour[] playbackTools;
    [SerializeField] private ScreenNoisePresetDBSO screenNoisePresetDb;
    [SerializeField] private ScreenVignettePresetDBSO screenVignettePresetDb;
    [SerializeField] private ScreenFlashPresetDBSO screenFlashPresetDb;
    [SerializeField] private ScreenCoverPresetDBSO screenCoverPresetDb;
    [SerializeField] private StageMaskMotionPresetDBSO stageMaskMotionPresetDb;
    [SerializeField] private CutInPresetDBSO cutInPreset;
    [SerializeField] private PopupPresetDBSO popupPreset;
    [SerializeField] private PortraitFramePresetDBSO portraitFramePreset;
    [SerializeField] private ScreenFocusGridOverlay screenFocusGridOverlay;

    private const string ProgressionFileSuffix = ".progression.json";
    private PlayerNotices _notices;
    private ScenarioDefinition _scenarioDef;
    private ScheduleRow[] _schedule;
    private LocalFileSaveStore _store;
    private PresentationRuntime _runtime;
    [SerializeField] private KedUIHost _kedUI;
    private CycleSession _session;
    private bool _transition, _playing, _ready;
    private string _retryPlace;
    public bool IsTransitioning => _transition || _session?.IsSwitching == true;
    public bool IsRunning => InPreview ? _preview.IsRunning : _session?.IsRunning == true;
    public string CurrentChapterId => InPreview ? _previewChapter : _session?.ActiveEvent?.ChapterId;
    public bool Letter => !InPreview && CurrentChapterId == "ch_letter";
    public string DayLabel
    {
        get
        {
            if (InPreview) return "편집 미리보기";
            var row = _session.ActiveEvent;
            string phase = row?.Place == "library" ? "도서관" : row?.Place == "cafe" ? "카페" :
                row?.Slot == "evening" ? "저녁" : row?.Slot == "ending" ? "선착장" : "오전";
            return $"{_session.Flow.Day:00} 일차    ·    {phase}";
        }
    }

    private void Awake()
    {
        _notices = gameObject.AddComponent<PlayerNotices>();
        _notices.ShowOnScreen = showProblemsOnScreen;
        try
        {
            if (_kedUI == null || !_kedUI.isActiveAndEnabled || _kedUI.gameObject.scene != gameObject.scene)
                throw new InvalidOperationException("[Cycle] 같은 씬의 활성 KedUICanvas를 연결하세요.");
            _kedUI.Prepare();
            _kedUI.Flow.Connect(this);
            if (!TryResolveProjectFolder()) throw new IOException("작품 경로와 실행 중인 창을 확인하세요.");
            string project = Path.GetDirectoryName(_gameFolder);
            var info = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(project, "ked-project.json")));
            if ((string)info["format"] != "ked-project/1" || (string)info["player"] != "0.6")
                throw new InvalidDataException("이 빌드는 ked-project/1, player 0.6 작품을 지원합니다.");
            _schedule = JsonConvert.DeserializeObject<ScheduleRow[]>(
                File.ReadAllText(Path.Combine(_gameFolder, "cycle", "schedule.json")));
            var sources = ReadProjectChapters();
            _chapterSignature = SignatureOf(sources);
            _scenarioDef = ProgressionContentLoader.LoadChapters(sources, "cycle", "사흘의 책갈피");
            _store = new LocalFileSaveStore(ProjectSaveRoot());
            _runtime = AssemblePresentation();
            if (!ValidateScenario(_scenarioDef)) throw new InvalidDataException("일정과 대본을 확인하세요.");
            _runtime.AttachHost(this);
            _preview = CyclePreview.Create(_runtime.Unit, _kedUI.Adapters.Options);
            _episodeScriptRunner.UseStatReader(new ProgressionStatFunction(() =>
                InPreview ? _preview.CurrentState : _session?.CurrentState).Read);
            _linePresentationFlow.BeginPreviewTrace = BeginPreviewTrace;
            ellipsisBreathTypewriter.SuppressJitter = () => IsLinePreview;
            _kedUI.Flow.Configure(_runtime, _presentation.State, vnAdvanceInputPoller,
                ellipsisBreathTypewriter, audioSystem, _episodeScriptRunner, stage);
            _kedUI.Flow.WatchDialogue(project, _launch?.Distribution != true);
            ResetSession();
            _ready = true;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            vnAdvanceInputPoller.enabled = false;
            _kedUI?.Flow?.Problem(e.Message, () => UnityEngine.SceneManagement.SceneManager.LoadScene(0), Application.Quit);
        }
    }

    private bool ValidateScenario(ScenarioDefinition scenario)
    {
        foreach (var row in _schedule)
        {
            if (scenario == null || !scenario.TryGetChapter(row.ChapterId, out var chapter))
            {
                Debug.LogError($"[Cycle] {row.Id} → game/story/cycle/{row.ChapterId}.progression.json");
                return false;
            }
            foreach (var node in chapter.Nodes)
                if (!_scripts.TryGetEpisode(node.DialogueEntryId, out _))
                {
                    Debug.LogError($"[Cycle] {row.Id} 대본 누락 → {node.DialogueEntryId}");
                    return false;
                }
        }
        return true;
    }

    private void Start()
    {
        if (!_ready) return;
        ShowTitle();
        PlayerStartupLog.Watch(_runtime);
        if (_launch == null) StartLivePreview();
        if (ReadsProjectFolder && _projectLock != null)
            _studio = StudioConnection.Open(Path.GetDirectoryName(_gameFolder), _launch);
        if (_studio?.Display.IsPackage == true) StartCoroutine(ObserveRenderedDialogue());
        if (_launch != null)
        {
            if (!_launch.AcceptStart(Environment.GetCommandLineArgs()) || (!_launch.Distribution && _studio == null))
            {
                RejectLaunch();
                return;
            }
            _linePresentationFlow.TimePreviewApplied += AppliedSeek;
            if (_launch.Home) return;
        }
        FollowStartRequest();
#if KED_CYCLE_QA
        StartCoroutine(CaptureRoutes());
#endif
    }

    private void ResetSession(int initialRapport = 0)
    {
        Unsubscribe();
        _runtime.Memory.Forget();
        _episodeScriptRunner.OpenConditions(null);
        _session = new CycleSession(_scenarioDef, _schedule, 3, _runtime.Unit, _kedUI.Adapters.Options,
            _runtime.Memory, _store, saveContentVersion, () => Time.realtimeSinceStartupAsDouble, initialRapport: initialRapport);
        _session.Slots.AllowManualSave = () => !InPreview && !IsTransitioning && _session.HasPendingEvent;
        _runtime.LineFlow.LineDisplayed += _session.AutoResume.Update;
        _kedUI.Flow.BindSlots(_session.Slots);
    }

    private void Unsubscribe()
    {
        if (_session != null) _runtime.LineFlow.LineDisplayed -= _session.AutoResume.Update;
    }

    private void ShowTitle()
    {
        _playing = false;
        bool resume = false;
        string warning = null;
        try
        {
            var save = _store.LoadActive();
            if (save != null)
            {
                resume = _session.CanContinue(save, saveContentVersion);
                if (!resume) warning = "이어하기 기록과 작품 버전이 다릅니다.";
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning(e.Message);
            warning = "이어하기 기록을 읽을 수 없습니다. 다른 슬롯을 선택해 주세요.";
        }
        _kedUI.Flow.Home(resume, warning);
    }

    public void NewGame() => Transition(async () =>
    {
        await StopPlayback();
        // 새 게임을 확정한 시점에만 읽는다. 이어하기와 슬롯 복원은 저장된 스냅샷을 쓴다.
        if (_launch?.Distribution != true) _kedUI.Flow.WatchDialogue(Path.GetDirectoryName(_gameFolder), true);
        ResetSession(_kedUI.Flow.InitialRapport);
        _playing = true;
        PresentDay();
    });

    public void Continue() => Transition(() =>
    {
        ResumeGame();
        return Task.CompletedTask;
    });

    private void ResumeGame()
    {
        ResetSession();
        _playing = true;
        if (!_session.Resume())
            throw new InvalidDataException("이 기록을 이어갈 수 없습니다. 저장 파일은 보존했습니다.");
        PresentDay();
    }

    public void ReturnHome() => Transition(async () =>
    {
        await StopPlayback();
        ResetSession();
        ShowTitle();
    });

    public void Loaded()
    {
        _playing = true;
        _episodeScriptRunner.OpenConditions(null);
    }

    private async void Transition(Func<Task> change)
    {
        if (IsTransitioning) return;
        _transition = true;
        try
        {
            _kedUI.Flow.BeforeSwitch();
            await change();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            _studio?.Display.Reject();
            _playing = false;
            _kedUI.Flow.Problem(e.Message, ReturnHome, Application.Quit);
        }
        finally { _transition = false; }
    }

    private void PresentDay()
    {
        if (!_playing || _session.IsRunning || _session.HasPendingEvent) return;
        var flow = _session.Flow;
        if (flow.Done)
        {
            _playing = false;
            _kedUI.Flow.Ending(flow.Ending == "together");
        }
        else if (flow.Slot == "free") _kedUI.Flow.Map(flow.Day);
        else Begin(null);
    }

    public void Visit(string place)
    {
        if (!IsTransitioning && _playing && !InPreview && _session.Flow.Slot == "free")
            Begin(place);
    }

    private void Begin(string place)
    {
        if (_session.IsRunning || _session.HasPendingEvent || _session.Flow.Done) return;
        _retryPlace = place;
        try { _session.Begin(place); }
        catch (Exception e) { Interrupted(e.Message); }
    }

    private void Interrupted(string reason)
    {
        _kedUI.Flow.Problem(reason, () => Begin(_retryPlace), ReturnHome);
    }

    private void Update()
    {
        if (!_ready) return;
        _presentation.Tick(Time.unscaledDeltaTime, Time.maximumDeltaTime);
        if (!IsTransitioning)
        {
            if (InPreview)
            {
                if (!_preview.IsRunning) FinishPreview();
            }
            else if (_playing)
            {
                if (_session.ActiveEvent != null) _retryPlace = _session.ActiveEvent.Place;
                switch (_session.Poll())
                {
                    case ChapterStatus.Committed: PresentDay(); break;
                    case ChapterStatus.Interrupted: Interrupted("진행을 마치지 못했습니다. 저장 공간과 대본을 확인해 주세요."); break;
                }
            }
            if (_launch?.Distribution != true) WatchAuthorAssets();
            PumpLivePreview();
        }
    }

    public Task RequestReplayAsync() => InPreview ? _preview.RequestReplayAsync() : _session.RequestReplayAsync();
    public Task ExitAsync() => InPreview ? _preview.StopAsync() : _session.ExitAsync();

    private void OnDestroy()
    {
        _ready = false;
        Unsubscribe();
        if (_linePresentationFlow != null) _linePresentationFlow.TimePreviewApplied -= AppliedSeek;
        _studio?.Dispose();
        StopLivePreview();
        _presentation?.Dispose();
        ReleaseProjectLock();
        ProjectPictures.Close();
        ProjectSounds.Close();
        Destroy(_roleTuning);
        Destroy(_emojiLocatorTuning);
    }
}
