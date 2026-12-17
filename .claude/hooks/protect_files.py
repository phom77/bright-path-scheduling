#!/usr/bin/env python3
"""PreToolUse(Edit|Write|MultiEdit|NotebookEdit): files Claude must not edit.
Lists live in hook_config.json -> files.{allow,deny,ask}."""
from pathlib import Path

from _common import load_config, match_path, pre_decision, project_dir, read_input


def main():
    data = read_input()
    ti = data.get("tool_input") or {}
    raw = ti.get("file_path") or ti.get("notebook_path")
    if not raw:
        return
    root = project_dir(data)
    cfg = load_config(root).get("files") or {}

    path = Path(raw)
    if not path.is_absolute():
        path = Path(data.get("cwd") or root) / path
    try:
        rel = path.resolve().relative_to(root).as_posix()
    except ValueError:
        pre_decision("ask", f"protect_files: {raw} is outside this repository")
        return

    if match_path(rel, cfg.get("allow")):
        return
    pat = match_path(rel, cfg.get("deny"))
    if pat:
        pre_decision("deny", f"protect_files: {rel} is protected ('{pat}'). "
                             "Don't edit it; tell the user what change you need.")
    pat = match_path(rel, cfg.get("ask"))
    if pat:
        pre_decision("ask", f"protect_files: {rel} matches '{pat}'. Confirm this edit.")


if __name__ == "__main__":
    main()
