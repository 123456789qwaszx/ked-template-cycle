using System;
using System.Threading;
using TMPro;
using UnityEngine;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 본체의 대사창 계약(IPresentationDialogueBoxView)을 재생 화면의 대사창(PlayDialogueBox) 위에 구현한다.
    /// 화면 묶음과 재생 계약은 이 템플릿의 Playback에서 연결한다.
    ///
    /// 소유권(PLAN "대사창 소유권"):
    /// - 줄·이름 글자의 자리·크기·정렬은 연출 DB(DialogueSurfaceLayoutPresetDBSO)가 정한다. 새 UI는 새 박스에 맞춘
    ///   프리셋 DB를 쓴다(빌더가 만든 KedSurfaceLayoutPresetDB). 대본의 surface_layout이 그대로 동작한다.
    /// - 그림(박스·이름표)·글꼴·불투명도·글자 배율은 UI가 정한다. 프리셋의 overrideImage는 쓰지 않는다.
    /// - 박스 그림의 색 · 줄 글자의 색은 프리셋이 정할 수 있다(overrideBoxColor · overrideLineColor — 속말). 끄면 UI의 색 그대로다.
    /// - 보이기·감추기(CanvasGroup)는 본체 컨트롤러가 부른다. UI 숨김(퀵메뉴)은 바깥 층(HudRoot)이 맡아 서로 겹치지 않는다.
    /// </summary>
    internal sealed class KedDialogueBoxView : IPresentationDialogueBoxView
    {
        // 초상 칸의 셰이더 — 촬영소의 텍스처는 알파가 곱해진 색이라 기본 UI 셰이더로는 가장자리가 어두워진다.
        private const string PortraitShaderPath = "KedUI/PortraitCapture";

        private readonly PlayDialogueBox _box;
        private Material _portraitMaterial;
        private bool _portraitMaterialTried;

        public KedDialogueBoxView(PlayDialogueBox box)
        {
            _box = box;
        }

        public TMP_Text GetLineText() => _box.Line;
        public TMP_Text GetNameText() => _box.Name;

        public void ApplySurfaceLayout(DialogueSurfaceLayoutPresetDBSO.Entry entry) => _box.ApplyLayout(ToLayout(entry));

        public void ResetPresentationTransform() => _box.ResetTransform();

        public void PrimeText(string text, string characterName, bool hasCharacterName) =>
            _box.PrimeText(text, characterName, hasCharacterName);

        public void SetPortrait(Texture portrait, Func<Rect> readCell) => _box.SetPortrait(portrait, readCell, PortraitMaterial());

        public void SetVisibleImmediate(bool visible) => _box.SetVisibleImmediate(visible);

        public void PrepareHidden() => _box.PrepareHidden();

        public async Awaitable FadeInAsync(float duration, CancellationToken token)
        {
            if (token.IsCancellationRequested)
                return;

            _box.SetVisibleImmediate(true);

            if (_box.Group == null)
                return;

            _box.Group.alpha = 0f;

            await KedUIUtil.FadeAlphaAsync(_box.Group, 0f, 1f, duration, token);

            if (token.IsCancellationRequested)
                return;

            _box.SetShown(true);
        }

        public async Awaitable FadeOutAsync(float duration, CancellationToken token)
        {
            if (token.IsCancellationRequested || _box.Group == null)
                return;

            KedUIUtil.SetActive(_box.Root, true);

            await KedUIUtil.FadeAlphaAsync(_box.Group, _box.Group.alpha, 0f, duration, token);

            if (token.IsCancellationRequested)
                return;

            _box.SetShown(false);
        }

        // 처음 쓰일 때 한 번 만든다. 셰이더가 없으면 기본 UI 재질로 그리고 알린다(가장자리가 어둡게 보인다).
        private Material PortraitMaterial()
        {
            if (_portraitMaterialTried)
                return _portraitMaterial;

            _portraitMaterialTried = true;

            Shader shader = Resources.Load<Shader>(PortraitShaderPath);

            if (shader == null)
            {
                Debug.LogWarning(
                    $"[Ked UI] 초상 칸의 셰이더(Resources/{PortraitShaderPath})가 없다. 기본 UI 재질로 그린다 — 가장자리가 어둡게 보일 수 있다.");
                return null;
            }

            _portraitMaterial = new Material(shader)
            {
                name = "PortraitCapture (runtime)",
                hideFlags = HideFlags.DontSave,
            };

            return _portraitMaterial;
        }

        private static PlayDialogueLayout ToLayout(DialogueSurfaceLayoutPresetDBSO.Entry entry) => new()
        {
            frame = (PlayDialogueFrame)(int)entry.frame,
            fitLine = entry.fitLineToBox,

            overrideBoxColor = entry.overrideBoxColor,
            boxColor = entry.boxColor,
            overrideLineColor = entry.overrideLineColor,
            lineColor = entry.lineColor,

            lineAnchorMin = entry.lineAnchorMin,
            lineAnchorMax = entry.lineAnchorMax,
            linePivot = entry.linePivot,
            lineAnchoredPosition = entry.lineAnchoredPosition,
            lineSizeDelta = entry.lineSizeDelta,
            lineAlignment = entry.lineAlignment,
            lineSpacing = entry.lineSpacing,
            paragraphSpacing = entry.paragraphSpacing,
            lineMargin = entry.lineMargin,
            lineOverflowMode = entry.lineOverflowMode,
            lineTextWrappingMode = entry.lineTextWrappingMode,
            lineFontSize = entry.lineFontSize,

            useName = entry.useName,
            clearNameWhenHidden = entry.clearNameWhenHidden,
            nameAnchorMin = entry.nameAnchorMin,
            nameAnchorMax = entry.nameAnchorMax,
            namePivot = entry.namePivot,
            nameAnchoredPosition = entry.nameAnchoredPosition,
            nameSizeDelta = entry.nameSizeDelta,
            nameAlignment = entry.nameAlignment,
            nameMargin = entry.nameMargin,
            nameOverflowMode = entry.nameOverflowMode,
            nameTextWrappingMode = entry.nameTextWrappingMode,
            nameFontSize = entry.nameFontSize,
        };
    }
}
