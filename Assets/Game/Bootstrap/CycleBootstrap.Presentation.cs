using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

public partial class CycleBootstrap
{
    private static string DialogueFolder => System.IO.Path.Combine(Application.dataPath, "Dialogue");

    private MotionLibrary _motions;
    private EmojiLibrary _emojis;
    private StageEquivalenceHarness _equivalenceHarness;
    private AssembledPresentation _presentation;

    private LinePresentationFlow _linePresentationFlow => _presentation?.Runtime.LineFlow;
    private RollbackHistory _rollbackHistory => _presentation.Tools.RollbackHistory;
    private EpisodeScriptRunner _episodeScriptRunner => _presentation.Episodes;

    private PresentationRuntime AssemblePresentation()
    {
        CreateCharacterTables();
        if (!TryLoadEmojis(out _emojis) || !TryLoadMotions(out _motions))
            throw new System.IO.InvalidDataException("game/emojis.json과 game/motions.json을 확인하세요.");
        LoadScriptCatalog();

        var bindings = new PresentationBindings
        {
            StageMount = stage.StageMount,
            ScreenEffectMount = stage.ScreenEffectMount,
            Audio = audioSystem,
            Executor = commandExecutor,
            Typewriter = ellipsisBreathTypewriter,
            AutoAdvance = autoAdvanceScheduler,
            Input = vnAdvanceInputPoller,

            Speakers = speakerPolicyDb,

            Scripts = _scripts,
            Roles = _roleTuning,
            EmojiLocators = _emojiLocatorTuning,
            Motions = _motions,
            Emojis = _emojis,

            RigPrefab = rigPrefab,
            FocusTuning = characterFocusTuningDb,
            VisualFocus = characterVisualFocusPresetDb,
            DepthTuning = characterDepthTuning,
            DepthResponseStrength = depthResponseStrength,
            EmojiDefaultRootSpace = emojiDefaultRootSpace,
            PortraitFrame = portraitFramePreset,
            Popup = popupPreset,
            CutIn = cutInPreset,
            StageMask = stageMaskMotionPresetDb,
            Flash = screenFlashPresetDb,
            Noise = screenNoisePresetDb,
            Vignette = screenVignettePresetDb,
            Cover = screenCoverPresetDb,
        };

        _kedUI.Adapters.Bind(bindings, _kedUI.Flow, _kedUI.SurfaceLayoutDb);

        if (screenFocusGridOverlay != null)
            bindings.StageReady = screenFocusGridOverlay.Initialize;
        bindings.StageReady += stages => _observedStages = stages;

        if (enableEquivalenceHarness)
        {
            var harness = new GameObject("StageEquivalenceHarness");
            harness.transform.SetParent(transform, false);
            _equivalenceHarness = harness.AddComponent<StageEquivalenceHarness>();
        }

        _presentation = PresentationAssembler.Assemble(bindings, _equivalenceHarness,
            _gameFolder);
        BootstrapPlaybackTools();
        return _presentation.Runtime;
    }

    private void BootstrapPlaybackTools()
    {
        if (playbackTools == null)
            return;

        foreach (MonoBehaviour tool in playbackTools)
        {
            if (tool is IPlaybackToolHook hook)
                hook.OnPlaybackAssembled(_presentation.Tools);
            else
                Debug.LogError(
                    $"[재생 도구] '{(tool != null ? tool.name : "빈 칸")}'은 IPlaybackToolHook이 아니다 — 부르지 않았다.", this);
        }
    }

    private bool TryLoadMotions(out MotionLibrary motions) => TryReadProjectMotions(out motions);
    private static bool TryParseMotions(string json, string sourceLabel, out MotionLibrary motions)
    {

        if (MotionLibrary.TryParse(json, sourceLabel, MotionLibrary.StageRigNodeIds, out motions, out string why))
            return true;

        Debug.LogError($"[작가 자산] {sourceLabel}: {why}. 이 파일의 모션은 읽지 못했다.");
        motions = MotionLibrary.Empty;
        return false;
    }

    private bool TryLoadEmojis(out EmojiLibrary emojis) => TryReadProjectEmojis(out emojis);
    private static bool TryParseEmojis(string json, string sourceLabel, out EmojiLibrary emojis)
    {
        if (EmojiLibrary.TryParse(json, sourceLabel, out emojis, out string why))
            return true;

        Debug.LogError($"[작가 자산] {sourceLabel}: {why}. 이 파일의 이모지는 읽지 못했다.");
        emojis = EmojiLibrary.Empty;
        return false;
    }

    private const float AuthorAssetWatchInterval = 0.5f;

    private float _nextAuthorAssetWatchTime;

    private void WatchAuthorAssets()
    {

        if (_presentation == null)
            return;

        if (Time.unscaledTime < _nextAuthorAssetWatchTime)
            return;

        _nextAuthorAssetWatchTime = Time.unscaledTime + AuthorAssetWatchInterval;

        WatchProjectFolder();
    }

    private async void ReplayCurrentLine()
    {
        try
        {
            IPlaybackHost host = _runtime.Host;

            if (host == null || !host.IsRunning)
                return;

            if (PreviewTimeUs is long atUs)
            {
                if (_rollbackHistory.GetCurrentPoint(out RollbackPoint point))
                    GoToLine(point.lineId, "작가 자산을 다시 읽음", previewLine: true, atUs: atUs);
                return;
            }

            if (!_runtime.Features.RequestReplayCurrentLine())
                return;

            await host.RequestReplayAsync();
        }
        catch (Exception error)
        {
            Debug.LogException(error, this);
        }
    }

    private bool ReloadMotions()
    {
        if (!TryLoadMotions(out MotionLibrary motions))
        {

            Debug.LogError("[작가 자산] 모션 파일을 다 읽지 못했다 — 옛 목록을 그대로 쓴다.", this);
            return false;
        }

        _motions = motions;
        _presentation.UseMotions(_motions);

        if (_equivalenceHarness != null)
            _equivalenceHarness.UseAuthorAssets(_motions, _emojis);

        Debug.Log($"[작가 자산] 모션을 다시 읽었다 — {_motions.Count}개. 이 뒤에 오는 motion · shot_shake부터 새 것이다.", this);
        return true;
    }

    private bool ReloadEmojis()
    {
        if (!TryLoadEmojis(out EmojiLibrary emojis))
        {
            Debug.LogError("[작가 자산] 이모지 파일을 다 읽지 못했다 — 옛 목록을 그대로 쓴다.", this);
            return false;
        }

        _emojis = emojis;
        _presentation.UseEmojis(_emojis);

        if (_equivalenceHarness != null)
            _equivalenceHarness.UseAuthorAssets(_motions, _emojis);

        Debug.Log($"[작가 자산] 이모지를 다시 읽었다 — {_emojis.Count}개. 이 뒤에 오는 emoji부터 새 것이다.", this);
        return true;
    }

}
