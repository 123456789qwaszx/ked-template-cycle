using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ked.Progression;

public partial class CycleBootstrap
{
    private ProgressionDriver _preview;
    private string _previewChapter;
    private bool _returnToGame;
    public bool InPreview => _previewChapter != null;
    private bool IsLinePreview => InPreview && !IsStandPreview;
    private bool IsStandPreview { get; set; }
    private long? PreviewTimeUs { get; set; }

    private bool TrySeekPreview(string id, long time, Func<string, long, bool> seek)
    {
        if (!IsLinePreview || !PreviewTimeUs.HasValue || !_preview.IsRunning ||
            IsTransitioning || !_kedUI.Flow.CanSeek || !seek(id, time)) return false;
        PreviewTimeUs = time;
        return true;
    }

    private bool Preview(ChapterDefinition chapter, string root, IReadOnlyList<ScenePathStep> path,
        string line, IEnumerable<string> conditions, long? atUs)
    {
        if (IsTransitioning) return false;
        if (!InPreview && _playing)
        {
            try
            {
                if (!_session.CanContinue(_store.LoadActive(), saveContentVersion))
                    throw new InvalidOperationException("복귀할 저장 지점이 아직 없습니다.");
            }
            catch (Exception error)
            {
                UnityEngine.Debug.LogError($"[미리보기] {error.Message} 현재 진행을 유지합니다.");
                return false;
            }
        }
        Transition(async () =>
        {
            if (!InPreview)
            {
                _returnToGame = _playing;
                Unsubscribe();
            }
            await StopPlayback();
            _previewChapter = chapter.ChapterId;
            IsStandPreview = line == null;
            PreviewTimeUs = atUs;
            if (atUs.HasValue) OnPreviewTimeChanged(atUs);
            _runtime.Memory.Forget();
            if (line != null) _runtime.Memory.StartAt(line, playPrelude: true);
            _episodeScriptRunner.OpenConditions(conditions);
            var state = ChapterState.Restore(chapter, root, new Dictionary<string, int>());
            _preview.Start(chapter, state, path);
        });
        return true;
    }

    private async Task StopPlayback()
    {
        await ExitAsync();
        if (PreviewTimeUs.HasValue) OnPreviewTimeChanged(null);
        PreviewTimeUs = null;
        _previewChapter = null;
        IsStandPreview = false;
        _playing = false;
    }

    public void FinishPreview()
    {
        if (!InPreview) return;
        Transition(async () =>
        {
            await StopPlayback();
            if (_store == null) UnityEngine.Application.Quit();
            else if (_returnToGame) ResumeGame();
            else
            {
                ResetSession();
                ShowTitle();
            }
        });
    }
}
