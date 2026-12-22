using System;

public partial class CycleBootstrap
{
    private StudioConnection _studio;
    private TemplateLaunch _launch;
    private string _seekDisplay;
    private void AppliedSeek(string line, long time, bool partial) => _seekDisplay = line;
    private void RejectLaunch()
    {
        _studio?.Display.Reject();
        UnityEngine.Debug.LogError("[KED] 지원하지 않는 실행 요청입니다. Studio에서 게임을 다시 열어 주세요.");
    }
    private double _nextReading;

    private void UpdateStudioDisplay()
    {
        double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
        if (now < _nextReading) return;
        _nextReading = now + 0.08;

        var ctx = _linePresentationFlow.DisplayedLine;
        string story = null;
        if (!IsRunning || IsTransitioning || IsStandPreview ||
            PreviewTimeUs.HasValue || CurrentChapterId == null ||
            !_storyOfChapterId.TryGetValue(CurrentChapterId, out story) ||
            ctx == null || !ctx.Run.IsValid || ctx.IsAbandoned?.Invoke() == true || !ctx.Line.HasAuthoredId)
            ctx = null;

        bool editable = ctx != null && _linePresentationFlow.CanReplaceBody &&
                        ctx.LineText != null && ctx.LineText.isActiveAndEnabled &&
                        ctx.Text == ctx.Line.Body && !string.IsNullOrWhiteSpace(ctx.Text);
        if (_launch?.Intent == "studioHome" && _kedUI.Flow.HomeVisible)
            _studio.Display.Surface("home");
        else if (_launch?.Intent == "stand" && IsStandPreview && _linePresentationFlow.StandReady)
            _studio.Display.Surface("stand");
        else if (_launch?.Intent == "seek" && _seekDisplay != null && PreviewTimeUs.HasValue)
            _studio.Display.Observe(_seekDisplay, _launch.Story, _seekDisplay, true, false);
        else _studio.Display.Observe(ctx, story, ctx?.Line.Id, IsLinePreview, editable);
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
