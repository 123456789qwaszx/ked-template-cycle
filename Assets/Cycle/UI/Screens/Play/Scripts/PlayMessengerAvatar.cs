using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 메신저의 초상 — 원 안에 얼굴 그림, 그림이 없으면 이름의 첫 글자. 머리글에 하나, 목록에는 본(MessengerAvatarTemplate)을
    /// 패널이 복제해 쓴다. 칸은 빌더(PlaySpec)가 잇는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayMessengerAvatar : MonoBehaviour
    {
        // 이름을 모를 때 서는 글자.
        private const string Unknown = "?";

        [SerializeField] private Image _portrait;
        [SerializeField] private TMP_Text _letter;

        public RectTransform Root => (RectTransform)transform;

        /// <summary>그림이 있으면 그림을, 없으면 이름의 첫 글자를 보인다. 이름도 없으면 물음표다.</summary>
        public void Show(Sprite portrait, string name)
        {
            bool hasPortrait = portrait != null;

            _portrait.sprite = portrait;
            _portrait.enabled = hasPortrait;

            _letter.enabled = !hasPortrait;
            _letter.text = hasPortrait ? string.Empty : Initial(name);
        }

        private static string Initial(string name)
        {
            string trimmed = name != null ? name.Trim() : string.Empty;

            if (trimmed.Length == 0)
                return Unknown;

            // 글자 하나가 두 칸을 차지하는 것(이모지 등)은 둘을 함께 든다.
            return char.IsSurrogatePair(trimmed, 0) ? trimmed.Substring(0, 2) : trimmed.Substring(0, 1);
        }
    }
}
