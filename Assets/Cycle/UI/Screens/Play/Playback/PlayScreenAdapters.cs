using System;
using Ked.Progression;
using UnityEngine;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 등록한 PlayScreen 하나에 대해 한 번 만든다. 대사 표면은 Presentation에,
    /// 에피소드 끝의 선택지는 Progression에 넘긴다. 화면 전환은 템플릿이 담당한다.
    /// </summary>
    public sealed class PlayScreenAdapters
    {
        public IPresentationDialogueBoxView DialogueBox { get; }
        public IPresentationStackView Stack { get; }
        public IPresentationMessengerView Messenger { get; }
        public IChapterOptionsBoxView OptionsBox { get; }
        public IChapterOptionsView Options { get; }

        public PlayScreenAdapters(PlayScreen screen, CustomOptionItem optionItemPrefab)
        {
            if (screen == null)
                throw new ArgumentNullException(nameof(screen));

            DialogueBox = new KedDialogueBoxView(screen.Dialogue);
            OptionsBox = new KedOptionsBoxView(screen.Options);
            Options = new ChapterOptionsView(OptionsBox, optionItemPrefab);

            // 전용 패널이 없는 프리팹은 PresentationAssembler의 기본 대사창 경로를 쓴다.
            if (screen.Stack is PlayStackPanel stack)
                Stack = new KedStackView(stack);

            if (screen.Messenger is PlayMessengerPanel messenger)
            {
                messenger.AvatarResolver ??= key => Resources.Load<Sprite>("Messenger/Avatars/" + key);
                messenger.PictureResolver ??= key => Resources.Load<Sprite>("Messenger/Images/" + key);
                Messenger = new KedMessengerView(messenger);
            }
        }

        /// <summary>화면과 레이아웃만 연결한다. 화자 정책과 무대, 입력 설정은 그대로 둔다.</summary>
        public void Bind(PresentationBindings bindings, IPresentationView view, DialogueSurfaceLayoutPresetDBSO layouts)
        {
            if (bindings == null)
                throw new ArgumentNullException(nameof(bindings));

            bindings.View = view;
            bindings.Layouts = layouts;
            bindings.DialogueBox = DialogueBox;
            bindings.Stack = Stack;
            bindings.Messenger = Messenger;
        }
    }
}
