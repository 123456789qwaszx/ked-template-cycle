namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private void OpenSettings()
        {
            StopFastForward();
            PushPanel<CycleSettings>(p => p.Edit(ClosePanel));
        }
    }
}
