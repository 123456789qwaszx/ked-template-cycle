using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 재생 화면의 쌓이는 글 — PlayScreen의 Refs 위에서 UI 쪽 일만 한다. 대사창 없이 왼쪽 위에 한 줄씩 쌓인다:
    /// 앞 줄들은 흐리게 남고, 지금 줄이 그 아래에 선다(타자기가 연다). 재생 런타임은 모른다.
    /// 재생 계약은 이 템플릿의 Playback의 KedStackView에서 연결한다.
    ///
    /// 글이 서는 칸과 색은 프리팹(빌더 — PlaySpec)이 정한다. 글자 크기 · 줄 사이는 화면 높이의 비라 여기서 잰다 —
    /// 화면이 커지면 글도 같이 커진다.
    /// </summary>
    public sealed class PlayStackPanel
    {
        // 글자 크기와 한 줄의 높이 — 화면 높이의 비.
        private const float FontRatio = 0.038f;
        private const float RowRatio = 0.059f;

        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly TMP_Text _previous;
        private readonly TMP_Text _line;

        public PlayStackPanel(RectTransform root, CanvasGroup group, TMP_Text previous, TMP_Text line)
        {
            _root = root;
            _group = group;
            _previous = previous;
            _line = line;
        }

        public CanvasGroup Group => _group;

        /// <summary>지금 줄의 글자 — 타자기가 이 글자를 한 자씩 연다.</summary>
        public TMP_Text Line => _line;

        /// <summary>앞 줄들을 흐리게 세우고, 지금 줄을 그 아래에 놓는다. 지금 줄은 한 글자도 보이지 않게 둔다(타자기가 연다).</summary>
        public void Render(IReadOnlyList<string> previous, string current)
        {
            float fontSize = _root.rect.height * FontRatio;
            float lineSpacing = LineSpacing(fontSize);

            _previous.fontSize = fontSize;
            _previous.lineSpacing = lineSpacing;
            _line.fontSize = fontSize;
            _line.lineSpacing = lineSpacing;

            string before = previous == null || previous.Count == 0 ? string.Empty : string.Join("\n", previous);
            _previous.text = before;

            // 지금 줄의 윗변 = 앞 줄들 다음 줄이 놓일 자리 — 같은 글꼴 · 크기 · 줄 사이로 잰 「앞 줄들 + 한 줄」과 「한 줄」의 높이 차.
            float down = 0f;

            if (before.Length > 0)
            {
                float width = _previous.rectTransform.rect.width;
                down = _previous.GetPreferredValues(before + "\n.", width, 0f).y
                       - _previous.GetPreferredValues(".", width, 0f).y;
            }

            _line.rectTransform.offsetMin = Vector2.zero;
            _line.rectTransform.offsetMax = new Vector2(0f, -down);

            _line.text = current ?? string.Empty;
            _line.maxVisibleCharacters = 0;
            _line.ForceMeshUpdate();
        }

        public void SetVisibleImmediate(bool visible)
        {
            KedUIUtil.SetActive(_root, true);
            SetShown(visible);
        }

        /// <summary>켜 두되 보이지 않게 — 페이드 인의 출발점.</summary>
        public void PrepareHidden()
        {
            KedUIUtil.SetActive(_root, true);
            SetShown(false);
        }

        /// <summary>보이기만 바꾼다(알파). 입력은 받지 않는다 — 진행 클릭은 아래의 AdvanceArea가 받는다.</summary>
        public void SetShown(bool visible)
        {
            _group.alpha = visible ? 1f : 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
        }

        // TMP의 줄 사이(글자 크기의 1/100 단위) — 한 줄이 화면 높이의 RowRatio가 되게.
        private float LineSpacing(float fontSize)
        {
            TMP_FontAsset asset = _previous.font;

            if (asset == null || fontSize <= 0f || asset.faceInfo.pointSize <= 0f)
                return 0f;

            float natural = fontSize * asset.faceInfo.lineHeight / asset.faceInfo.pointSize;
            return (_root.rect.height * RowRatio - natural) / (fontSize * 0.01f);
        }
    }
}
