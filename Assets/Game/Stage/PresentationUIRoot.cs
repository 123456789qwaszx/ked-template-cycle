using UnityEngine;

[DisallowMultipleComponent]
public sealed class PresentationUIRoot : MonoBehaviour, IStageMount
{
    [SerializeField]private RectTransform stageViewportLayer;
    [SerializeField]private RectTransform screenEffectLayer;

    [Tooltip("무대의 기준 크기(캔버스 px) — 화면비가 달라도 무대는 이 크기로 서고, 화면에 들어가게 줄어든다(남는 곳은 띠). 0이면 화면 크기로 늘어난다(예전 그대로).")]
    [SerializeField]private Vector2 referenceStageSize;

    private bool _framed;

    // 무대가 서기 전에 기준 화면을 맞춘다 — 무대를 세우는 쪽이 이 자리를 처음 물을 때.
    public RectTransform StageMount
    {
        get
        {
            EnsureAspectFrame();
            return stageViewportLayer;
        }
    }

    public RectTransform ScreenEffectMount
    {
        get
        {
            EnsureAspectFrame();
            return screenEffectLayer;
        }
    }

    private void Awake() => EnsureAspectFrame();

    // 무대와 화면 효과 층은 이 노드의 자식이다 — 이 노드를 기준 크기로 두면 둘이 함께 따른다(StageAspectFrame).
    private void EnsureAspectFrame()
    {
        if (_framed || !Application.isPlaying)
            return;

        _framed = true;

        if (!StageAspectFit.IsValid(referenceStageSize))
            return;

        if (!TryGetComponent(out StageAspectFrame frame))
            frame = gameObject.AddComponent<StageAspectFrame>();

        frame.SetReference(referenceStageSize);
    }
}
