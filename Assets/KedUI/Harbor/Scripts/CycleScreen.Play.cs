using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed partial class CycleScreen
    {
        private PlayScreen _play;
        private RectTransform _letter;
        private TMP_Text _letterBody;
        private Button _fold;
        private string _day;
        private RectTransform _quick;
        private GameObject _choiceTitle;

        private void Skin(Image image, string key)
        {
            image.sprite = Art(key);
            image.type = image.sprite.border == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced;
            image.color = Color.white;
        }

        private void SetupPlay(PlayScreen play, PresentationRuntime runtime)
        {
            _play = play;
            foreach (var image in play.GetComponentsInChildren<Image>(true))
            {
                switch (image.name)
                {
                    case "ChapterTag": Skin(image,"sheet_jade"); break;
                    case "DialogueBox":
                        Skin(image,"sheet_paper");
                        if (image.overrideSprite != image.sprite) image.type = Image.Type.Simple;
                        break;
                    case "SpeakerPlate": Skin(image,"plate_speaker"); break;
                    case "DialogueScrollThumb": Skin(image,"scroll_thumb"); break;
                    case "Quick_menuBase": Skin(image, "round_idle"); break;
                    case "ChoiceDim":
                        image.sprite = null;
                        image.color = new Color(.02f,.06f,.15f,.45f);
                        Fill(image.rectTransform);
                        break;
                }
            }
            play.TryGetRect("QuickMenu", out _quick);
            var choices = play.Options.ItemContainer;
            choices.anchoredPosition = new Vector2(313, -16);
            choices.sizeDelta = new Vector2(590, 265);
            _choiceTitle = Label(play.Options.Root, "어떻게 대답할까?", 313, -144, 632, 70, 36, Paper, true).gameObject;
            _choiceTitle.AddComponent<Shadow>();
            play.Dialogue.Name.enableAutoSizing = true;
            play.Dialogue.Name.fontSizeMin = 16;
            play.Dialogue.Name.fontSizeMax = 26;
            _letter = Box(play.transform, "Evening", 0, 0, 1600, 900);
            var night = ImageAt(_letter, null, 0, 0, 5000, 5000, new Color(.055f,.065f,.18f,.76f));
            night.raycastTarget = true;
            var sheet = ImageAt(_letter, "sheet_paper", 0, 0, 808, 656).transform;
            sheet.localRotation = Quaternion.Euler(0, 0, 1.4f);
            Label(sheet,"올해 첫 저녁 편지", 0, -226, 530, 48, 21, Coral);
            Label(sheet,"책갈피에 남긴 편지", 0, -151, 720, 91, 48, Ink, true);
            ImageAt(sheet,"rule",0,-90,225,17);
            _letterBody = Label(sheet,"",0,27,614,212,29,Ink,true);
            _letterBody.lineSpacing = 27;
            ImageAt(sheet,"seal",289,223,106,106);
            _fold = ActionButton(sheet,"편지 접기",0,217,284,80,
                () => runtime.AdvanceDispatcher.DispatchAdvance(), "check", primary:true);
            _letter.gameObject.SetActive(false);
        }

        internal void StylePlay(PlayScreen play, bool letter, string day, PresentationRuntime runtime, bool preview)
        {
            if (_play == null) SetupPlay(play, runtime);
            if (_day != day) { _day = day; play.SetChapterLabel(day); }
            play.Dialogue.Line.color = Ink;
            play.Dialogue.Name.color = Paper;
            bool choice = play.Options.IsShowing;
            if (play.TryGetRect("Quick_backlog", out var history) && history != null &&
                history.gameObject.activeSelf == preview) history.gameObject.SetActive(!preview);
            if (_quick != null && _quick.gameObject.activeSelf == (choice || letter))
                _quick.gameObject.SetActive(!choice && !letter);
            if (choice)
            {
                var items = play.Options.ItemContainer;
                var selected = EventSystem.current?.currentSelectedGameObject;
                for (int i = 0; i < items.childCount; i++)
                {
                    var item = items.GetChild(i);
                    if (!item.TryGetComponent<CustomOptionItem>(out var button)) continue;
                    bool on = selected == item.gameObject;
                    var plate = button.targetGraphic as Image ?? button.GetComponent<Image>();
                    if (plate == null) continue;
                    string key = !button.interactable ? "action_disabled" : on ? "action_selected" : "action_idle";
                    if (plate.sprite != Art(key))
                    {
                        Skin(plate, key);
                        foreach (var t in item.GetComponentsInChildren<TMP_Text>(true))
                        {
                            if (t.name == "EffectText") t.enabled = false;
                            else { t.color = on ? Paper : Ink; t.enableAutoSizing = true; t.fontSizeMin = 17; t.fontSizeMax = 28; }
                        }
                    }
                }
            }
            if (_letter.gameObject.activeSelf != letter)
            {
                _letter.gameObject.SetActive(letter);
                if (letter) _fold.Select();
                else play.Dialogue.Group.alpha = 1f;
            }
            if (letter)
            {
                _letterBody.text = play.Dialogue.Line.text;
                _letterBody.maxVisibleCharacters = play.Dialogue.Line.maxVisibleCharacters;
                play.Dialogue.Group.alpha = 0f;
            }
        }

        internal void StylePanel(UIBase panel)
        {
            foreach (var i in panel.GetComponentsInChildren<Image>(true))
            {
                switch (i.name)
                {
                    case "MenuPanel": case "LogPanel": case "ConfirmPopup": case "NoticePopup":
                        Skin(i,"sheet_paper"); break;
                    case "Background":
                        i.sprite = null;
                        i.color = new Color(.03f,.14f,.17f,.78f); break;
                    case "Frame": case "MenuFrame": case "ConfirmFrame": case "NoticeFrame":
                        Skin(i,"sheet_paper"); break;
                    case "CardThumbnail":
                        i.sprite = ProjectPictures.Resolve("backgrounds","harbor");
                        i.color = Color.white;
                        break;
                    case "CardButton":
                        var card = i.GetComponentInParent<SaveSlotCard>(true);
                        bool filled = card != null && card.TryGetRect("CardTitle",out var title) && title.gameObject.activeSelf;
                        Skin(i, !filled ? "slot_empty" : card.Selectable.IsInteractable() ? "slot_filled" : "slot_error");
                        break;
                    case "CardSelected": case "CardButtonFocus": Skin(i,"frame_focus"); break;
                    case "CardNumber": Skin(i,"plate_speaker"); break;
                    case "MenuContinue": case "MenuSave": case "MenuLoad": case "MenuSettings":
                    case "MenuTitleReturn": case "NoticeAccept": case "ConfirmAccept": case "ConfirmCancel":
                        Skin(i,"action_idle"); break;
                }
            }
            foreach (var t in panel.GetComponentsInChildren<TMP_Text>(true))
            {
                t.color = t.name == "CardNumberText" ? Paper : Ink;
                if (t.name is "MenuTitle" or "RecordTitle" or "BacklogTitle" or "ConfirmTitle" or "NoticeTitle")
                    t.font = _serif;
            }
            if (panel is RecordPanel)
                foreach (var r in panel.GetComponentsInChildren<RectTransform>(true))
                    if (r.name is "RecordTab_2" or "RecordTab_3") r.gameObject.SetActive(false);
        }
    }
}
