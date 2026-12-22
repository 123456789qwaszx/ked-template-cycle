#!/usr/bin/env bash
# Run with Bash (Git Bash on Windows). Only clone missing sibling repositories.
set -euo pipefail
cd "$(dirname "$0")/.."

prepare_package() {
    local repo=$1 package=$2 revision=$3 dir="../$1"
    if [[ ! -e "$dir" && ! -L "$dir" ]]; then
        local url="https://github.com/123456789qwaszx/$repo.git"
        if [[ "${GITHUB_ACTIONS:-}" == true ]]; then
            git init -q "$dir"
            git -C "$dir" remote add origin "$url"
            git -C "$dir" fetch --no-tags --depth=1 origin "$revision"
        else
            git clone --no-checkout "$url" "$dir"
        fi
        git -C "$dir" switch -c local/presentation "$revision"
    fi

    if [[ "${GITHUB_ACTIONS:-}" != true && ! -e "$dir/.git" && -f "$dir/.ked-revision" && -f "$dir/Assets/$package/package.json" ]]; then
        [[ "$(cat "$dir/.ked-revision")" == "$revision" ]] || return 1
        echo "$repo snapshot @ $revision"
        return 0
    fi
    if [[ ! -e "$dir/.git" || ! -f "$dir/Assets/$package/package.json" ]]; then
        echo "Missing $dir/Assets/$package/package.json or .git. Existing directory left untouched." >&2
        echo "Check your work in $repo, then fetch and switch to a branch based on $revision." >&2
        return 1
    fi
    local head
    head=$(git -C "$dir" rev-parse HEAD)
    echo "$repo @ $head"
    if [[ "$head" != "$revision" ]]; then
        echo "Using local checkout unchanged. CI expects $revision." >&2
        if [[ "${GITHUB_ACTIONS:-}" == true ]]; then return 1; fi
    fi
}

# Update the local checkout pin by changing the commit here after pushing a package.
prepare_package ked-command-executor Ked.CommandExecutor 6093130819e1c9c940962af312526b6753890bd0
prepare_package ked-progression-runtime Ked.Progression 6430fa0a2444c6cac3882ff4881d2502d80a1322
prepare_package UIPresentationFlow UIPresentationFlow 273aa925bf83642adc74ca2cd3a65bf7baa40d7e
prepare_package ked-presentation-runtime Ked.Presentation 0c546d62ab4856522dc3216ec46a7aeeb384941e
# Both packages come from the same checkout.
if [[ ! -f ../ked-presentation-runtime/Assets/Ked.NovelUI/package.json ]]; then
    echo "Missing Ked.NovelUI. Check the ked-presentation-runtime revision above." >&2
    exit 1
fi
