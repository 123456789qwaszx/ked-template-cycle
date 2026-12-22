namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        public void Home(bool resume, string warning)
        {
            _audio.Bgm?.Hold();
            _audio.Bgm?.Release();
            void Start()
            {
                if (resume || warning != null) _modals.Confirm(ConfirmPanel.Question.NewGame, _game.NewGame);
                else _game.NewGame();
            }
            ShowRoot<CycleTitle>(page => page.Present(Start, resume ? _game.Continue : null, OpenLoad, OpenSettings, warning));
        }
    }
}
