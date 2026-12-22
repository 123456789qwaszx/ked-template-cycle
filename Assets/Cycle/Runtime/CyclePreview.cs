using Ked.Progression;

namespace Ked.Template.Cycle
{
    // 진행 중이던 회차를 멈춘 뒤 같은 무대만 재사용한다. 저장소와 일정에는 접근하지 않는다.
    public static class CyclePreview
    {
        public static ProgressionDriver Create(PlaybackUnit unit, IChapterOptionsView options) =>
            new ProgressionDriver(new SceneRunner(unit, options, new PreviewOnly(), (_, _, _) => { }));

        private sealed class PreviewOnly : IScenePersistence
        {
            public void EnterScene(string chapterId, ChapterState state) { }
            public void CommitScene(string chapterId, SceneCommitResult result, SceneRunOutcome outcome) { }
        }
    }
}
