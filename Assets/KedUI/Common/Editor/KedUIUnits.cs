using System.Collections.Generic;

namespace Ked.Samples.UI.Editor
{
    public static class KedUIUnits
    {
        public const string UnitsDir = "Assets/KedUI/Screens";
        public static readonly UIScreenUnits Rules = new UIScreenUnits(UnitsDir, "Assets/KedUI/Common", "Assets/Cycle/UI/Art/Sprites");

        public static UISpriteIndex Art(List<string> problems)
        {
            UISpriteIndex index = UISpriteIndex.Build(new[] { UnitsDir, "Assets/KedUI/Common" });
            index.ReportDuplicates(problems);
            return index;
        }
    }
}
