using System.Collections.Generic;

namespace Ked.Samples.UI.Editor
{
    public static class KedUIUnits
    {
        public const string UnitsDir = "Assets/Cycle/UI/Screens";
        public static readonly UIScreenUnits Rules = new UIScreenUnits(UnitsDir, "Assets/Cycle/UI/Common", "Assets/Cycle/UI/Art/Sprites", "Assets/KedUI/Common/Fonts", "Assets/Game/Fonts");

        public static UISpriteIndex Art(List<string> problems)
        {
            UISpriteIndex index = UISpriteIndex.Build(new[] { UnitsDir, "Assets/Cycle/UI/Common" });
            index.ReportDuplicates(problems);
            return index;
        }
    }
}
