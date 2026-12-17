#!/usr/bin/env python3
"""PreToolUse(Bash): stop commands that destroy work or rewrite git history.

Checks each part of a chained command (a && b; c | d). A guard rail, not a sandbox.
"""
import re
import shlex

from _common import load_config, pre_decision, project_dir, read_input

WHOLE_DENY = [
    (r"\b(curl|wget)\b[^\n]*\|\s*(sudo\s+)?(ba|z|da)?sh\b", "piping a download into a shell"),
]

SEG_DENY = [
    (r"\bgit\s+push\b.*\s(--force|-f)(\s|$)", "force push rewrites published history"),
    (r"\bgit\b.*\s--no-verify\b", "--no-verify skips the repo's git hooks"),
    (r"\b(npm|pnpm|yarn|bun)\s+publish\b", "publishing a package"),
]

SEG_ASK = [
    (r"\bgit\s+push\b", "git push"),
    (r"\bgit\s+commit\b.*--amend\b", "amending a commit rewrites history"),
    (r"\bgit\s+(rebase|filter-branch|filter-repo)\b", "rewriting history"),
    (r"\bgit\s+reset\s+--hard\b", "reset --hard discards work"),
    (r"\bgit\s+clean\s+-\w*f", "git clean deletes untracked files"),
    (r"\bgit\s+(checkout|restore)\s+(--\s+)?\.(\s|$)", "discarding all working-tree changes"),
    (r"\bgit\s+branch\s+-D\b", "force-deleting a branch"),
    (r"(?i)\b(drop\s+(database|schema|table)|truncate\s+table)\b", "destructive SQL"),
    (r"^\s*sudo\b", "sudo"),
]

ENV_FILE = re.compile(r"(^|[\s/'\"=<])\.env(\.[\w.-]+)?(\s|$|['\"])")
ENV_SAFE = re.compile(r"\.env\.(example|sample|template)\b")
GUARDED = re.compile(r"(\.claude/(hooks/|settings[\w.-]*\.json)|\.githooks/)")
WRITE_OPS = re.compile(r"(>|\bsed\s+-i|\btee\b|\brm\b|\bmv\b|\bcp\b|\bchmod\b|\bln\b)")
RM_BAD_TARGETS = {"/", "/*", "~", "~/", "$HOME", ".", "./", "./*", "..", "*"}


def segments(cmd):
    for part in re.split(r"&&|\|\||;|\||\n", cmd):
        part = re.sub(r"^(\w+=\S*\s+)+", "", part.strip())
        if part:
            yield part


def check_rm(seg):
    try:
        argv = shlex.split(seg)
    except ValueError:
        argv = seg.split()
    if argv[:1] == ["sudo"]:
        argv = argv[1:]
    if argv[:1] != ["rm"]:
        return None
    flags = "".join(a.lstrip("-") for a in argv[1:] if a.startswith("-") and not a.startswith("--"))
    recursive = "r" in flags or "R" in flags or "--recursive" in argv
    targets = [a for a in argv[1:] if not a.startswith("-")]
    if recursive and any(t in RM_BAD_TARGETS for t in targets):
        return "deny"
    return None


def main():
    data = read_input()
    cmd = (data.get("tool_input") or {}).get("command") or ""
    if data.get("tool_name") != "Bash" or not cmd.strip():
        return
    cfg = load_config(project_dir(data)).get("bash") or {}
    deny, ask = [], []

    for pat, why in WHOLE_DENY:
        if re.search(pat, cmd):
            deny.append(why)
    for seg in segments(cmd):
        if GUARDED.search(seg) and WRITE_OPS.search(seg):
            deny.append("changing the repo's guard rails (.claude hooks/settings, .githooks)")
        if check_rm(seg) == "deny":
            deny.append(f"recursive rm on a broad target: {seg}")
        for pat, why in SEG_DENY + [(p, "project rule") for p in cfg.get("extra_deny", [])]:
            if re.search(pat, seg):
                deny.append(why)
        for pat, why in SEG_ASK + [(p, "project rule") for p in cfg.get("extra_ask", [])]:
            if re.search(pat, seg):
                ask.append(why)
                break
        if ENV_FILE.search(seg) and not ENV_SAFE.search(seg):
            ask.append("command touches a .env file (secrets could enter the conversation)")

    if deny:
        pre_decision("deny", "guard_bash blocked: " + "; ".join(dict.fromkeys(deny))
                     + ". Don't retry another form of it; tell the user what you need.")
    if ask:
        pre_decision("ask", "guard_bash: " + "; ".join(dict.fromkeys(ask)))


if __name__ == "__main__":
    main()
