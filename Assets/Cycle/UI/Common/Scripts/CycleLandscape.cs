using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    // Keep location pins in the same coordinate system as the project background.
    public sealed class CycleLandscape : MonoBehaviour
    {
        public const string Harbor = "harbor";
        public const string Seoha = "seoha/a/01";

        [SerializeField] private RectTransform scenery;
        [SerializeField] private Image background, portrait;
        private int _revision;
        private void OnEnable() => RefreshPictures();

        private void RefreshPictures()
        {
            _revision = ProjectPictures.Revision;
            background.sprite = ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, Harbor);
            if (portrait != null) portrait.sprite = ProjectPictures.Resolve(ProjectPictures.PortraitsFolder, Seoha);
        }

        private void LateUpdate()
        {
            if (_revision != ProjectPictures.Revision) RefreshPictures();
            var area = ((RectTransform)transform).rect.size;
            var size = scenery.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            float zoom = Mathf.Max(1f, Mathf.Max(area.x / size.x, area.y / size.y));
            if (scenery.localScale.x != zoom) scenery.localScale = Vector3.one * zoom;
        }
    }
}
