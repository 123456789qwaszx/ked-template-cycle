using System;
using System.Collections.Generic;
using UnityEngine;

public partial class CycleBootstrap
{
    private const string ScriptTag = "[대본]";

    private ScriptCatalog _scripts;

    private void LoadScriptCatalog()
    {
        _scripts = new ScriptCatalog(CollectDialogueScripts());

        if (_scripts.FileCount == 0)
            Debug.LogError(ReadsProjectFolder
                ? $"{ScriptTag} 대본이 하나도 없다 — '{_gameFolder}'(하위 폴더 포함)에 .yarn이 없다."
                : $"{ScriptTag} 대본이 하나도 없다 — 대본 폴더({DialogueScriptAsset.DialogueFolder})에 .yarn을 둔다.");
        else
            Debug.Log($"{ScriptTag} 대본 {_scripts.FileCount}개 · 에피소드 {_scripts.EpisodeCount}개 — 장면을 열 때 그 파일을 굽는다.");
    }

    private IReadOnlyList<DialogueScriptAsset> CollectDialogueScripts() => ReadProjectScripts();
    private bool ReplaceDialogueScript(DialogueScriptAsset asset)
    {
        List<string> problems = new();

        if (!_scripts.Replace(asset, problems))
        {

            Debug.LogError($"{ScriptTag} {asset.File} — 굽지 못해 옛 표를 그대로 쓴다:\n  " + string.Join("\n  ", problems), this);
            return false;
        }

        Debug.Log($"{ScriptTag} {asset.File}를 다시 구웠다 — 에피소드 {asset.EpisodeNames.Count}개 · 줄 {asset.LineIds.Count}개.", this);
        return true;
    }

}
