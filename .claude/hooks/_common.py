"""Shared helpers for the workflow hooks. Python 3.8+, standard library only."""
import fnmatch
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path


def read_input():
    raw = sys.stdin.read()
    if not raw.strip():
        return {}
    try:
        return json.loads(raw)
    except json.JSONDecodeError:
        return {}


def project_dir(data):
    return Path(os.environ.get("CLAUDE_PROJECT_DIR") or data.get("cwd") or os.getcwd()).resolve()


def load_config(root):
    """A broken config raises on purpose: guards must not silently turn off."""
    path = root / ".claude" / "hooks" / "hook_config.json"
    if not path.exists():
        return {}
    return json.loads(path.read_text(encoding="utf-8"))


def emit(obj):
    print(json.dumps(obj, ensure_ascii=False))
    sys.exit(0)


def pre_decision(decision, reason):
    emit({
        "hookSpecificOutput": {
            "hookEventName": "PreToolUse",
            "permissionDecision": decision,
            "permissionDecisionReason": reason,
        }
    })


def git(root, *args, timeout=15):
    try:
        r = subprocess.run(["git", *args], cwd=root, capture_output=True, text=True, timeout=timeout)
        return r.returncode, r.stdout, r.stderr
    except (FileNotFoundError, subprocess.TimeoutExpired):
        return 1, "", ""


def tail(text, max_chars=3000):
    text = (text or "").strip()
    return text if len(text) <= max_chars else "...\n" + text[-max_chars:]


def match_path(rel, patterns):
    """Glob match on a project-relative POSIX path. Patterns without '/' also match the basename."""
    base = rel.rsplit("/", 1)[-1]
    for pat in patterns or []:
        if fnmatch.fnmatch(rel, pat):
            return pat
        if "/" not in pat and fnmatch.fnmatch(base, pat):
            return pat
        if pat.startswith("**/") and fnmatch.fnmatch(rel, pat[3:]):
            return pat
    return None


def resolve_cmd(root, cmd):
    """Return argv with the executable resolved, or None if the tool isn't installed."""
    if not cmd:
        return None
    exe = cmd[0]
    if "/" in exe:
        p = (root / exe)
        if not p.exists():
            return None
        exe = str(p)
    else:
        found = shutil.which(exe)
        if not found:
            return None
        exe = found
    return [exe, *cmd[1:]]


def run(argv, root, timeout):
    env = {**os.environ, "CI": "1"}  # keeps vitest/jest out of watch mode
    try:
        r = subprocess.run(argv, cwd=root, capture_output=True, text=True, timeout=timeout,
                           env=env, stdin=subprocess.DEVNULL)
        return r.returncode, (r.stdout or "") + (r.stderr or "")
    except subprocess.TimeoutExpired:
        return 124, f"timed out after {timeout}s"
