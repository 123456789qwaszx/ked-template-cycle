using UnityEngine;
public partial class CycleBootstrap
{
    private void OnPreviewTimeChanged(long? atUs)
    {
        if (!atUs.HasValue)
            _livePreview?.Release();
        CommandTweens.StopAll();
        _linePresentationFlow.InvalidateTimePreview();
        _linePresentationFlow.PreviewTimeUs = atUs;
        _runtime.Features.SetTimePreview(atUs.HasValue);
        // 정지 화면에서 나갈 때도 장면이 쌓아 둔 곡과 Hold를 비운다.
        audioSystem.Bgm.SilenceForPreview();
        if (atUs.HasValue)
        {
            _presentation.Clock.AdvanceFrame(0f, Time.maximumDeltaTime);
            audioSystem.Voice.Stop();
            audioSystem.Sfx.StopAll();
        }
    }

}
