using TMPro;
using UnityEngine;

namespace Ked.Samples.UI
{
    // Only marked labels opt in to the dynamically generated Korean serif font.
    [DisallowMultipleComponent, RequireComponent(typeof(TextMeshProUGUI))]
    public sealed class CycleHeading : MonoBehaviour
    {
        public void Bind(TMP_FontAsset font)
        {
            if (enabled && font != null) GetComponent<TextMeshProUGUI>().font = font;
        }
    }
}
