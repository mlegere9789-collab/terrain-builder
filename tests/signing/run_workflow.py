#!/usr/bin/env python3
"""Runs the shell steps of .github/workflows/release.yml (job "package") on this machine, one by one, with secrets and variables you give: a local stand-in for GitHub's runner. NOT GitHub:
actions (`uses:`) are skipped, only the `run:` steps of the Linux job are executed, in a scratch copy of the repository, with the same environment variables, `$GITHUB_ENV`, `$RUNNER_TEMP` and
step conditions the workflow declares. It exists to catch what a lint cannot: a step that uses the wrong variable, a route that exports the wrong name, a message that does not name the missing secret.

    python3 -I run_workflow.py --workflow release.yml --repo <source folder> --scenario <scenario.json> [--jsign-jar <jar>] [--skip-full-build]

scenario.json:  {"vars": {...}, "secrets": {...}, "env": {...extra environment, for example the address of a local stand-in...}, "expect": "ok" | "fail", "expect_text": ["..."]}
Needs PyYAML (pip install pyyaml). Exit code 0 when the scenario ended as it says; 1 otherwise (the log is printed).
"""
import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile

import yaml


# ---- a small evaluator for the ${{ ... }} expressions this workflow uses: contexts (secrets, vars, env, runner, github, inputs), strings, ||, &&, ==, !=, parentheses, format()
TOKEN = re.compile(r"\s*(?:(\|\||&&|==|!=|\(|\)|,|!)|'((?:[^']|'')*)'|([A-Za-z_][A-Za-z0-9_.\-]*))")


class Expr:
    def __init__(self, text, ctx):
        self.toks = []
        pos = 0
        text = text.strip()
        while pos < len(text):
            m = TOKEN.match(text, pos)
            if not m:
                raise ValueError("cannot read the expression: " + text)
            if m.group(1):
                self.toks.append(("op", m.group(1)))
            elif m.group(2) is not None:
                self.toks.append(("str", m.group(2).replace("''", "'")))
            else:
                self.toks.append(("id", m.group(3)))
            pos = m.end()
        self.i = 0
        self.ctx = ctx

    def peek(self):
        return self.toks[self.i] if self.i < len(self.toks) else (None, None)

    def take(self):
        t = self.peek()
        self.i += 1
        return t

    def parse(self):
        v = self.or_()
        if self.i != len(self.toks):
            raise ValueError("trailing tokens in the expression")
        return v

    def or_(self):
        v = self.and_()
        while self.peek() == ("op", "||"):
            self.take()
            r = self.and_()
            v = v if truthy(v) else r
        return v

    def and_(self):
        v = self.eq()
        while self.peek() == ("op", "&&"):
            self.take()
            r = self.eq()
            v = r if truthy(v) else v
        return v

    def eq(self):
        v = self.unary()
        while self.peek() in (("op", "=="), ("op", "!=")):
            op = self.take()[1]
            r = self.unary()
            same = str(v).lower() == str(r).lower()
            v = same if op == "==" else not same
        return v

    def unary(self):
        if self.peek() == ("op", "!"):
            self.take()
            return not truthy(self.unary())
        return self.atom()

    def atom(self):
        kind, val = self.take()
        if kind == "op" and val == "(":
            v = self.or_()
            self.take()
            return v
        if kind == "str":
            return val
        if kind == "id":
            if self.peek() == ("op", "("):
                self.take()
                args = []
                while self.peek() != ("op", ")"):
                    args.append(self.or_())
                    if self.peek() == ("op", ","):
                        self.take()
                self.take()
                if val in ("always", "success"):
                    return True
                if val == "format":
                    return re.sub(r"\{(\d+)\}", lambda m: str(args[int(m.group(1))]), args[0])
                raise ValueError("function not supported by this stand-in: " + val)
            if val in ("true", "false"):
                return val == "true"
            return self.ctx.get(val, "")
        raise ValueError("unexpected token " + repr((kind, val)))


def truthy(v):
    return bool(v) and v != "false" and v != "0"


def evaluate(text, ctx):
    """Replaces every ${{ ... }} in text; a text that is one expression keeps its type."""
    def one(m):
        v = Expr(m.group(1), ctx).parse()
        return ("true" if v else "false") if isinstance(v, bool) else str(v)
    return re.sub(r"\$\{\{(.*?)\}\}", one, text)


def condition(text, ctx):
    t = text.strip()
    if t.startswith("${{") and t.endswith("}}"):
        t = t[3:-2]
    return truthy(Expr(t, ctx).parse())


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--workflow", required=True)
    ap.add_argument("--repo", required=True)
    ap.add_argument("--scenario", required=True)
    ap.add_argument("--jsign-jar")
    ap.add_argument("--skip-full-build", action="store_true")
    a = ap.parse_args()
    wf = yaml.safe_load(open(a.workflow, encoding="utf-8"))
    sc = json.load(open(a.scenario, encoding="utf-8"))
    job = wf["jobs"]["package"]
    work = tempfile.mkdtemp(prefix="terra-wf-")
    ws = os.path.join(work, "workspace")
    temp = os.path.join(work, "runner_temp")
    os.makedirs(temp)
    # the checkout step: a copy of the scripts the workflow calls (not the whole source: the full build is not run here)
    os.makedirs(ws)
    for rel in ("scripts", "docs", "tests/signing", "Directory.Build.props"):
        src = os.path.join(a.repo, rel)
        dst = os.path.join(ws, rel)
        if os.path.isdir(src):
            shutil.copytree(src, dst, ignore=shutil.ignore_patterns("bin", "obj", "dist"))
        elif os.path.isfile(src):
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            shutil.copy(src, dst)
    gh_env = os.path.join(work, "github_env")
    open(gh_env, "w").close()
    ctx = {"runner.os": "Linux", "github.repository": "owner/terrain-builder", "github.run_id": "1", "github.sha": "0" * 40, "github.event_name": "workflow_dispatch"}
    for k, v in sc.get("vars", {}).items():
        ctx["vars." + k] = v
    for k, v in sc.get("secrets", {}).items():
        ctx["secrets." + k] = v
    base_env = {k: v for k, v in os.environ.items() if not k.startswith(("TERRA_", "AZURE_", "S_", "V_", "HAVE_", "SIGN_ROUTE", "MANIFEST_URL"))}
    base_env.update({"RUNNER_TEMP": temp, "GITHUB_WORKSPACE": ws, "GITHUB_ENV": gh_env, "GITHUB_STEP_SUMMARY": os.path.join(work, "summary.md"), "GITHUB_RUN_ID": "1", "RUNNER_OS": "Linux"})
    base_env.update(sc.get("env", {}))
    # job-level env
    for k, v in (job.get("env") or {}).items():
        base_env[k] = evaluate(str(v), {**ctx, **{"env." + kk: vv for kk, vv in base_env.items()}})
    log = []
    ok = True
    for st in job["steps"]:
        name = st.get("name") or st.get("uses", "step")
        envctx = {**ctx, **{"env." + k: v for k, v in base_env.items()}}
        if not ok and "always()" not in str(st.get("if", "")):
            log.append("-- skipped (an earlier step failed): " + name)
            continue
        if "if" in st and not condition(str(st["if"]), envctx):
            log.append("-- skipped (condition): " + name)
            continue
        if "run" not in st:
            log.append("-- skipped (action, not run by this stand-in): " + name)
            continue
        if a.skip_full_build and name == "What was built":
            log.append("-- skipped (no build was run): " + name)
            continue
        if st.get("shell") == "pwsh" or "Fetch jsign" in name:
            log.append("-- skipped (PowerShell or a download): " + name)
            if "Fetch jsign" in name and a.jsign_jar:
                base_env["TERRA_SIGN_JSIGN"] = "java -jar " + a.jsign_jar
            continue
        env = dict(base_env)
        for k, v in (st.get("env") or {}).items():
            env[k] = evaluate(str(v), envctx)
        script = st["run"]
        if a.skip_full_build:
            script = "\n".join(l for l in script.split("\n") if not l.strip().startswith("scripts/package.sh --release"))
        log.append("== step: " + name)
        r = subprocess.run(["bash", "-e", "-o", "pipefail", "-c", script], cwd=ws, env=env, capture_output=True, text=True)
        log.append((r.stdout + r.stderr).rstrip())
        # $GITHUB_ENV lines (NAME=value) become the environment of the next steps
        for line in open(gh_env, encoding="utf-8").read().split("\n"):
            if "=" in line:
                k, v = line.split("=", 1)
                base_env[k] = v
        if r.returncode != 0:
            ok = False
            log.append("== step FAILED with exit code %d: %s" % (r.returncode, name))
    text = "\n".join(log)
    want_ok = sc.get("expect", "ok") == "ok"
    good = ok == want_ok and all(t in text for t in sc.get("expect_text", []))
    for secret in list(sc.get("secrets", {}).values()):
        if secret and len(secret) > 5 and secret in text:
            good = False
            text += "\n!! a secret value appears in the log of the steps"
    print(text)
    print("SCENARIO %s: %s" % (os.path.basename(a.scenario), "as expected" if good else "NOT as expected"))
    shutil.rmtree(work, ignore_errors=True)
    return 0 if good else 1


if __name__ == "__main__":
    sys.exit(main())
