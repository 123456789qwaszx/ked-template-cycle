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
            throw new InvalidOperationException("game/script에 대본이 없습니다.");
        Debug.Log($"{ScriptTag} 대본 {_scripts.FileCount}개 · 에피소드 {_scripts.EpisodeCount}개 — 장면을 열 때 그 파일을 굽는다.");
    }

    private IReadOnlyList<DialogueScriptAsset> CollectDialogueScripts() => ReadProjectScripts();

}
