namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private Ked.ProjectUI.ProjectDialogueView _design;
        public int InitialRapport => _design?.InitialRapport ?? 0;
        public void WatchDialogue(string project, bool live)
        {
            _design ??= new Ked.ProjectUI.ProjectDialogueView(() => _playScreen.Dialogue,
                () => IsPlayRoot && !_ui.HasPanel && !_playScreen.IsHudHidden && !_game.IsTransitioning && !_game.Letter,
                schedule: true);
            _design.WatchDialogue(project, live);
        }

        public void DialogueRendered(object context, TMPro.TMP_Text line) => _design?.DialogueRendered(context, line);
        public Newtonsoft.Json.Linq.JObject DialogueReport(object context) => _design?.DialogueReport(context);
    }
}
