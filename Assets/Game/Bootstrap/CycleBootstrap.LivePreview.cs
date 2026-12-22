using System;
using System.IO;
using UnityEngine;

public partial class CycleBootstrap
{
    private LivePreviewServer _liveServer;
    private LivePreviewPump _livePreview;

    private void StartLivePreview()
    {
        if (!ReadsProjectFolder || _projectLock == null)
            return;

        try
        {
            _liveServer = new LivePreviewServer(Path.GetDirectoryName(_gameFolder));
            _livePreview = new LivePreviewPump(_liveServer, SeekLivePreview, ExitLivePreview);

            _linePresentationFlow.TimePreviewApplied += _livePreview.Applied;
        }
        catch (Exception error)
        {
            StopLivePreview();
            Debug.LogWarning($"[실시간 미리 보기] 연결을 받지 못합니다. {error.Message}");
        }
    }

    private void StopLivePreview()
    {

        if (_livePreview != null)
            _linePresentationFlow.TimePreviewApplied -= _livePreview.Applied;
        _livePreview = null;
        _liveServer?.Dispose();
        _liveServer = null;
    }

    private void PumpLivePreview()
    {
        if (_livePreview == null || IsTransitioning)
            return;

        try { _livePreview.Tick(Time.realtimeSinceStartupAsDouble); }
        catch (Exception error) { Debug.LogException(error); }
    }

    private bool SeekLivePreview(LivePreviewServer.Request request, bool refresh)
    {

        if (refresh)
        {
            ReloadProjectContent(out _, out _);
            _linePresentationFlow.InvalidateTimePreview();
        }

        _studio?.Display.Begin(null);
        return GoToLine(request.Line, "Story Tools", previewLine: true, atUs: request.AtUs);
    }

    private void ExitLivePreview()
    {
        if (PreviewTimeUs.HasValue)
            FinishPreview();

    }
}
