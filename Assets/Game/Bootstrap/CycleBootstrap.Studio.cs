using System;

public partial class CycleBootstrap
{
    private StudioConnection _studio;
    private TemplateLaunch _launch;
    private string _seekDisplay;
    private object _seekFrame;
    private void AppliedSeek(string line, long time, bool partial)
    {
        _seekDisplay = line;
        _seekFrame = new object();
    }
    private void RejectLaunch()
    {
        _studio?.Display.Reject();
        UnityEngine.Debug.LogError("[KED] 지원하지 않는 실행 요청입니다. Studio에서 게임을 다시 열어 주세요.");
    }
    private double _nextReading;
    private StageRigRegistry _observedStages;
    private readonly StudioSceneCapture _observedScene = new();

    private System.Collections.IEnumerator ObserveRenderedDialogue()
    {
        var end = new UnityEngine.WaitForEndOfFrame();
        while (_studio != null && !_studio.Closed)
        {
            yield return end;
            var line = _linePresentationFlow.StudioLine;
            if (PreviewTimeUs.HasValue)
                _kedUI.Flow.DialogueRendered(_seekDisplay, null);
            else
                _kedUI.Flow.DialogueRendered(line, line?.LineText);
        }
    }

    private void LateUpdate()
    {
        if (_studio != null && !_studio.Closed) UpdateStudioDisplay();
    }

    private void UpdateStudioDisplay()
    {
        double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
        if (now < _nextReading) return;
        _nextReading = now + 0.18;

        var ctx = _linePresentationFlow.StudioLine;
        if (!IsRunning || IsTransitioning || IsStandPreview ||
            PreviewTimeUs.HasValue || CurrentChapterId == null ||
            ctx == null || !ctx.Run.IsValid || ctx.IsAbandoned?.Invoke() == true || !ctx.Line.HasAuthoredId)
            ctx = null;

        bool editable = ctx != null && _linePresentationFlow.CanReplaceBody &&
                        ctx.LineText != null && ctx.LineText.isActiveAndEnabled &&
                        ctx.Text == ctx.Line.Body && !string.IsNullOrWhiteSpace(ctx.Text);
        if (_kedUI.Flow.HomeVisible)
            _studio.Display.Surface("home");
        else if (IsStandPreview && _linePresentationFlow.StandReady)
            _studio.Display.Surface("stand");
        else if (_seekDisplay != null && PreviewTimeUs.HasValue)
            _studio.Display.Observe(_seekFrame, _seekDisplay, "seek", false);
        else _studio.Display.Observe(ctx, ctx?.Line.Id, IsLinePreview ? "previewLine" : "play", editable);
        var scene = _studio.Display.HasLine
            ? _observedScene.Capture(_presentation.Stage, _observedStages, audioSystem.Bgm,
                _scenarioDef.TryGetChapter(CurrentChapterId, out var chapter) ? chapter : null,
                InPreview ? _preview.CurrentState : _session?.CurrentState, _scripts)
            : null;
        _studio.Display.Report(scene, _kedUI.Flow.DialogueReport(!_studio.Display.HasLine ? null :
            PreviewTimeUs.HasValue ? (object)_seekDisplay : ctx));
        _studio.Tick(body =>
        {
            if (!editable || !ReferenceEquals(ctx, _linePresentationFlow.DisplayedLine) || !ctx.Run.IsValid)
                return false;
            var text = ctx.LineText;
            text.SetText(body);
            text.maxVisibleCharacters = int.MaxValue;
            text.ForceMeshUpdate();
            return text.text == body;
        });
    }
}
