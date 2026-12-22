using System;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 04 시스템 메뉴. UIPF Panel — 재생 화면 위에 쌓인다. 여닫는 것은 UI 흐름이 하고, 재생은 건드리지 않는다
    /// (메뉴가 열려 있는 동안 입력 소유권만 UI가 갖는다 — 재생 단위를 멈추거나 기억을 지우지 않는다).
    ///
    /// 각 버튼의 표시 여부와 사용 가능 여부는 화면을 여는 템플릿이 정한다.
    /// </summary>
    [UIViewKey("Ked.SystemMenuPanel")]
    public sealed class SystemMenuPanel : UIPanel<SystemMenuPanel.Refs>
    {
        public enum Refs
        {
            SafeAreaRoot,
            Dim,
            MenuPanel,
            MenuTitle,

            MenuActions,
            MenuContinue,
            MenuContinueLabel,
            MenuSave,
            MenuSaveLabel,
            MenuLoad,
            MenuLoadLabel,
            MenuSettings,
            MenuSettingsLabel,
            MenuSkipEpisode,
            MenuSkipEpisodeLabel,
            MenuTitleReturn,
            MenuTitleReturnLabel,
        }

        public sealed class Model
        {
            public bool ShowContinue = true;
            public bool ShowSave;
            public bool ShowLoad;
            public bool ShowSettings = true;
            public bool ShowSkipEpisode = true;
            public bool ShowTitle = true;

            public bool CanSave;
            public bool CanLoad = true;
            public bool CanOpenSettings = true;
            public bool CanSkipEpisode;
            public bool CanReturnToTitle = true;

            // 기존 템플릿에서 저장과 불러오기를 함께 지정하던 방식도 유지한다.
            public bool HasSaveSlots
            {
                get => ShowSave && ShowLoad;
                set => ShowSave = ShowLoad = value;
            }
        }

        public event Action CloseClicked;
        public event Action SaveClicked;
        public event Action LoadClicked;
        public event Action SettingsClicked;
        public event Action SkipEpisodeClicked;
        public event Action TitleClicked;

        protected override void OnInitialize()
        {
            KedUIUtil.OnClick(View.Button(Refs.MenuContinue), () => CloseClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.MenuSave), () => SaveClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.MenuLoad), () => LoadClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.MenuSettings), () => SettingsClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.MenuSkipEpisode), () => SkipEpisodeClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.MenuTitleReturn), () => TitleClicked?.Invoke());
        }

        public void Present(Model model)
        {
            KedUIUtil.SetButton(View.Button(Refs.MenuContinue), model.ShowContinue, true);
            KedUIUtil.SetButton(View.Button(Refs.MenuSave), model.ShowSave, model.CanSave);
            KedUIUtil.SetButton(View.Button(Refs.MenuLoad), model.ShowLoad, model.CanLoad);
            KedUIUtil.SetButton(View.Button(Refs.MenuSettings), model.ShowSettings, model.CanOpenSettings);
            KedUIUtil.SetButton(View.Button(Refs.MenuSkipEpisode), model.ShowSkipEpisode, model.CanSkipEpisode);
            KedUIUtil.SetButton(View.Button(Refs.MenuTitleReturn), model.ShowTitle, model.CanReturnToTitle);

            if (model.ShowContinue)
                KedUIUtil.Focus(View.Button(Refs.MenuContinue));
            else
                KedUIUtil.FocusFirstIn(View.Rect(Refs.MenuActions));
        }
    }
}
