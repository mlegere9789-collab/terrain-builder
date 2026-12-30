---
title: "Terrain Builder: operating plan for speed and for your usage"
---

# Terrain Builder: operating plan for speed and for your usage

**Status:** binding on me from the moment it is delivered. It is stored in three places so no context reset can drop it: this document (PDF in the chat), `/home/user/briefs/OPERATING_PLAN.md`, and `/home/user/CLAUDE.md` (a parent folder of the project, so every new context of mine loads the rules at the start). Every agent brief I write must begin by quoting section 4. If I break any rule below I say so in my next message to you, plainly, with the rule number.

## 0. A correction first

In my last message I wrote that the fix agents "took about 25 hours of wall time each". That was wrong. The recorded run times were: Fix AB 3.4 h, Fix Z 4.7 h, Fix AA 6.9 h, Fix Y 10.0 h. The first six-pass attempt cost about 6.5 h (it ran on `70af5e0`, failed on net48, and was restarted). I should have read the run times from the task records before writing a number; from now on every number I give you comes from a file or a log, with its source named (rule R-9).

## 1. Where the time and your usage actually went (evidence, not excuses)

| # | Cause | Evidence | Cost |
|---|---|---|---|
| E-1 | I polled with ten-minute sleeps for hours. Each poll is a turn that costs you usage and tells you nothing. | Dozens of polling turns (I did not count them; the ledger in section 10 counts from now on) | Pure waste of your usage |
| E-2 | Four agents branched from the same commit and edited the same shared files (traceability JSON, strings JSON, allow-lists, release notes, differential list). Merging them was manual and slow. | 11 conflicting files in the last merge, 3 files before that | Hours of waiting plus many tokens (not measured separately) |
| E-3 | Every agent ran the full suites itself (unit 55 min, net48 105 min, differential 11 to 15 min), on a 4-core machine shared with three other agents. Memory kills and timing flakes followed. | Several differential runs killed for lack of memory; two flaky timing tests; fixed `/tmp/terra-fuzz-*` folders collided between agents | Hours of repeated runs |
| E-4 | Agents finished one big change at the end, then asked to be merged. Nobody saw their mistakes until then. | Fix Y's package was built on a tree that did not have fixes Z, AA and AB | A whole extra integration round |
| E-5 | The first six-pass run started before a known-flaky class (the estimate-accuracy tests) was understood. It failed twice with the same number. | net48 memory ratio 1.21 against 1.20, two passes in a row | 6.5 h |
| E-6 | I deleted my own script with a glob. | `rm -rf r*` removed `round.sh` | 10 min |
| E-7 | The two slowest test classes (about 20 to 40 min each) run in every full pass, though they only judge timing. | `AcceptanceThresholdTests`; Fix Y reported 20 to 40 min for these classes | A large share of every full unit run (the net8 run is 54 to 59 min) |

## 2. The speed plan: seven changes

**S-1. Separate waiting from working (zero tokens while waiting).** Any step longer than 2 minutes runs as a background command that ends by itself when it is done or fails. I start one "until" watcher and do nothing else until it ends. I never sleep in a loop that wakes me.

**S-2. Test tiers, so nobody waits an hour for a small answer.**

| Tier | What | Time | Who runs it, when |
|---|---|---|---|
| T0 | Compile the touched projects | 1 to 4 min | Agent, after every change |
| T1 | The agent's own test classes plus the guard classes (traceability, strings parity, neutrality, allow-lists, docs) | 5 to 10 min | Agent, before every commit |
| T2 | Full unit suite on net8 | 55 min measured today; about 25 min is my estimate after S-3 | Me, at integration gates only |
| T3 | net48 suite | 105 min measured today; about 45 min is my estimate after S-3 | Me, once per integration gate and for each pass of the final gate |
| T4 | Differential check against the 1.0.0 binaries | 11 to 15 min | Me, once per integration gate. Agents never regenerate the shared difference list |
| T5 | Package build twice plus install check | 15 min | Me, only after the final gate |

**S-3. Take the slow timing classes out of the everyday run.** The two estimate-accuracy classes get a `Slow` category. T1 and T2 skip them; T3 and the final gate include them. This should cut a normal full run substantially (to be measured, not promised) without removing any test from the release gate. (Done after the current verification pass finishes, because changing tests under a running pass would corrupt it.)

**S-4. One heavy job at a time on this machine.** Every `dotnet test`, `dotnet build` and differential run goes through `flock /tmp/terra-heavy.lock`. Each agent gets its own `TMPDIR` so the fixed fuzz folders cannot collide. Never more than two agents at once; a third waits for a free slot. This removes the out-of-memory kills.

**S-5. No more big-bang merges.** Agents merge the current master into their branch at every milestone (rule A-6), and I merge each branch into master as soon as it passes T1 plus a master-merge test, in small pieces. Shared files get a fragment protocol (A-5), so two agents never edit the same shared file.

**S-6. Use a second machine for the repeated passes.** The six final passes run the same frozen code. Pass 1 stays here. Passes 2 to 6 run in five separate cloud sessions at the same time, each on its own machine, each told only to run one script and report the result. Wall time for the six passes drops from about 18 h to about 3.5 h. Details in section 7.

**S-7. No idle agents.** A backlog file lists the next task for each lane; an agent that finishes picks the next one itself instead of waiting for me.

## 3. My own usage rules (R-1 to R-12)

- **R-1. No polling.** I start one background watcher (S-1) and end my turn. The watcher wakes me only on: a failure, a finished stage, a stale agent (section 5), or the two-hour digest while agents are running.
- **R-2. One tool call to answer "progress".** I keep `/home/user/status/DIGEST.txt`, rewritten by the watcher script (no tokens). When you ask for progress I read that one file and answer from it. No re-deriving.
- **R-3. Never read a whole log.** I read only the last 20 lines, or the result of a `grep` for failures.
- **R-4. Short messages.** Progress answers are at most 12 lines. Reports have one table. No recaps of earlier turns.
- **R-5. No unrequested work.** I do not start side tasks, extra documents or experiments unless a rule here calls for them.
- **R-6. Concurrency cap.** At most 2 agents running, plus background runs, so nothing waits behind the machine.
- **R-7. Budgets.** Every agent gets a wall-clock and a tool-use budget in its brief (A-3). At 80 % of either I decide: extend with a reason, or tell it to hand back what it has.
- **R-8. I never edit the tree under a running pass.** Work that touches the tree waits in a clone (`/home/user/work/<name>`), then merges after the pass.
- **R-9. Every number I give you has a named source** (a file, a log line, a task record). If I do not have the source I say "not measured".
- **R-10. No claim about Rhino or Windows behaviour.** Those are only "compiled, not run" until you run them.
- **R-11. A ledger.** `/home/user/status/LEDGER.md` counts my wake-ups and check-ins per day. I report the count in my final message of each milestone, so you can see my own usage.
- **R-12. Standing orders stay.** No questions to you, no `update_environment`/`create_environment`, English only, nothing country- or city-specific, truthful reports, no installation file before the final gate is green.

## 4. The agent protocol (every brief begins with this, word for word)

**A-1. Lane and file ownership.** Each agent has one lane, a list of files it may edit, and a list of files it must not edit (the shared files). Anything outside the lane is reported to me, not done.

**A-2. Definition of done, written in the brief.** For each task: the behaviour, the test that failed before the change (failing-first evidence, as a log path), the guard classes that must pass, the document changes, and the owner steps for anything that only you can run (Rhino, Windows).

**A-3. Budgets.** Wall-clock budget (in hours) and tool-use budget, stated in the brief. The agent reports at 50 % and 80 % of either and hands back at 100 %, with the current state and what is left.

**A-4. Heartbeat file, written by the agent itself.** Every 20 minutes or after every milestone, whichever is first, the agent overwrites `/home/user/status/<agent>.json`:

```
{"time":"<UTC>", "task":"<id>", "step":"<what it is doing now>", "done":["..."], "next":["..."],
 "commits":<n>, "dirty_files":<n>, "last_test":{"tier":"T1","result":"pass|fail","log":"<path>"},
 "blocked":null|"<reason>", "budget_used_pct":<n>}
```

Writing this file costs me nothing. A heartbeat is not a message to me.

**A-5. Shared-file fragment protocol.** Agents never edit the shared files directly: `docs/traceability*.json`, the strings JSON, `PlaceAllowLists.cs`, `MESSAGE_CODES.md`, `RHINO_VERIFICATION*.md`, `RELEASE_NOTES*`, `PACKAGE_DOCS.txt`, `IntentionalDiffs.*`. They write fragments to `docs/fragments/<agent>/...` and I run one assembler script at integration. The differential list is regenerated by me once per integration, never by agents.

**A-6. Merge master first.** At every milestone and before hand-back the agent runs `git merge origin-master-snapshot` (I publish `/home/user/TerrainBuilder` as the reference), rebuilds, and runs T1 again. A hand-back from a branch that does not contain the current master is refused.

**A-7. Pre-submission gate: `scripts/preflight.sh <agent>`** (built in step 1 of section 8). It runs, in order, and stops at the first failure: clean build of the solution, no `dist/` in the repo root, T1 classes, guard classes, string-key parity, traceability rows exist for every new test, release-note heading equals the product version, no forbidden words (country or city defaults in shipped files), diff of the touched shared files shows only fragments. Its output file is attached to the hand-back. No attached green preflight, no merge.

**A-8. Claim table in every report.** Each claim about a result has a log path. I do not accept "all tests pass" without the line in the log.

**A-9. Messages to me only for:** blocked and cannot continue; a decision that the rules do not settle; milestone done; budget at 50 % or 80 %. Everything else goes in the heartbeat file.

**A-10. Sources and data.** Anything fetched from the network is recorded with host, date and licence; hosts that fail are listed. An agent never claims a source it did not reach.

**A-11. When a shared resource is needed** (the heavy lock, the machine), the agent waits for the lock; it does not start a second heavy job.

## 5. How I keep tabs on agents (zero tokens until something is wrong)

A small watcher script `scripts/ops/watch.sh` runs in the background and every 5 minutes does the following, without me:

1. Reads each `/home/user/status/<agent>.json` and each agent clone's `git log -1`, `git status --short | wc -l`.
2. Writes `/home/user/status/DIGEST.txt` (one line per agent: task, step, last test, minutes since heartbeat, budget %).
3. Raises an alarm file, and ends so that I am woken, when any of these is true:

| Condition | What I do (rule) |
|---|---|
| No heartbeat for 45 min | Send the agent one message: "heartbeat stale, state your step"; if no heartbeat after 15 more minutes, treat as hung: read its last events (R-3), restart it from its last commit |
| `dirty_files` over 40 and no commit for 90 min | Tell it to commit a checkpoint and run T1 |
| Last test failed twice in a row on the same test | Read the failure (last 20 lines), decide: fix hint, or re-scope |
| `budget_used_pct` 50 or 80 | Check the plan against what is left; extend or hand back |
| Heavy lock held over 90 min | Find the owner, check whether it is hung |
| Disk under 15 % free | Delete build outputs of finished clones |
| Machine load over 12 for 30 min | Pause the lowest-priority agent |

4. Every 2 hours while any agent is running it ends with the digest, so I check in with all agents on a schedule. When no agent is running and no pass is running it does not wake me.

**What I can and cannot promise.** An agent can only act while it is running a tool call; it cannot wake itself. So "agents check in on their own" is implemented as the heartbeat file (they write it as part of their own work) plus the watcher, which notices when an agent stops writing it. An agent that hangs cannot send a message; the watcher is what catches that.

## 6. How mistakes are caught before an agent submits

Four layers, cheapest first:

1. **Mechanical (A-7):** preflight script, so formatting, parity, traceability, neutrality and merge problems never reach me.
2. **Failing-first evidence (A-2):** a test that never failed proves nothing; I reject tests without the "before" log.
3. **Spot check by me (3 minutes, no model reasoning about the diff):** I re-run two tests that I choose from the agent's claim table, and run the five-line "smell grep" over its diff (hard-coded places, `TODO`, `Skip`, loosened thresholds, deleted tests, `catch { }`). A loosened threshold or deleted test must come with a written reason from the agent.
4. **Independent reviewer, only for high-risk lanes** (decoders, place data, wizard, signing): one fresh agent with read-only tools receives the diff and the claim table and must try to falsify three claims. Capped at 1 hour and 150 tool uses. Not run for documentation-only or provider-record lanes.

## 7. The final gate: six passes, in parallel

The code is frozen at a commit. Pass 1 runs here (already in progress on `615cea7`). Passes 2 to 6:

1. I re-author the unsigned `a@a` commits in a separate clone (content-identical; I verify with `git diff old new` that the trees are equal) and push that branch, not master.
2. I start five cloud sessions (`create_session`), one per pass, each with a one-line brief: "Check out branch X at commit Y. Run `bash scripts/verify_pass.sh N`. Do not edit anything. Hand back the contents of `progress.txt` and the last 20 lines of each log." No investigation, no fixes, so each session uses few tokens.
3. Each pass is the same script: clean build, T2 including the slow classes, T3, T4. All six must be green. One failure means: I read it, fix it, and all six restart on the new commit (no partial credit for earlier passes).
4. Fallback: if the cloud sessions cannot be started or cannot restore the packages, the passes run one after another here, with one watcher and no polling.
5. After six green passes: the pure-tag check against 1.0.0 (explaining the `RasterByteSource.get_Length` line first), package built twice with identical hashes, install check, then the delivery message with files and your steps.

**Honest uncertainty:** the child sessions run on machines I have not measured. If they are slower than this one, the 3.5 h estimate stretches. I will report their actual times.

## 8. Work from now on, in order, with real estimates

| Step | What | Who | Estimate | Done when |
|---|---|---|---|---|
| 1 | Create `/home/user/status`, `scripts/ops/watch.sh`, `scripts/preflight.sh`, `scripts/verify_pass.sh`; write `CLAUDE.md`. All in a clone, not under the running pass | Me | 40 min | Files exist; watcher test run once |
| 2 | Re-author commits in a clone, push the verification branch | Me | 15 min | Trees identical (empty diff) |
| 3 | Start passes 2 to 6 in five sessions; watcher waits | Me | 10 min to start, about 3.5 h to finish | Five reports |
| 4 | When pass 1 here ends: tag `Slow` category change (S-3), in a clone, merge after the passes | Me | 30 min | T1 plus T2-without-slow green |
| 5 | If all six green: pure-tag check, package twice, install check | Me | 1.5 h | Hashes equal |
| 6 | Deliver files and step list (CO-98 to CO-102 and the install steps) | Me | 15 min | Files in chat |
| Total | | | about 6 to 7 h from now if nothing fails (about 19 h without S-6) | |

Not in this plan, because it needs you: the signing certificate, and any test inside Rhino or Windows.

## 9. What would make me break this plan, and what I do instead

- **A test fails in the final gate.** I fix it and restart all six. I do not decide that a failure is "just a flake" without two reruns and the log in hand (rule R-9).
- **The machine is overloaded.** Rule R-6 applies; I do not start more jobs.
- **You ask for something new.** I answer from the digest (R-2) and, if it needs an agent, it goes in the backlog with its lane and budget; no agent is started without those.

## 10. Enforcement

- `/home/user/CLAUDE.md` holds a short form of sections 3 and 4 and loads at the start of every context.
- `/home/user/status/LEDGER.md` records each wake-up and each message I send to an agent, with the rule that justified it.
- At each milestone I append "Plan compliance: rules kept / rules broken" to my message. Broken rules are named, not hidden.

## 11. Amendments recorded after delivery

- **2026-12-22 22:05Z, S-6 tested and failed.** A child session on the re-authored branch (`verify-612da2b`, trees identical to `615cea7`) reported: no .NET 8 SDK on its machine. I did not start the other four, and I did not try to change the environment (standing order). Cost of the test: about 0.009 USD of model use. Fallback of section 7.4 is in force: passes 2 to 6 run one after another here, unattended, one watcher, no polling. Estimate: about 3 h per pass, so the six passes end about 13:00 to 14:00Z on 2026-12-23 (pass-1 time here: 19:08Z to about 22:00Z).
- The ops scripts live outside the repository, in `/home/user/ops` (`watch.sh`, `verify_pass.sh`, `preflight.sh`), so no repository guard is touched; the plan text said `scripts/`.
- The unsigned-commit warning is handled: the re-authored branch exists on GitHub as `verify-612da2b` (tree-identical, verified with an empty `git diff`). Master is pushed only after the final gate.
- **2026-12-22 22:25Z, plan breach and correction.** I broke S-7 ("no idle agents") within hours of delivering the plan: after delivery I left all agents idle and planned only to wait for the verification passes. Correction: the loop of six passes is stopped after pass 1 (it was going to run 15 h on code that is about to change); two lanes started at once (AC: JPEG 2000 huge-file hardening, AD: place data gaps, nearest place, pure-tag fuzz line), each with budgets, heartbeat files and the protocol preamble. The six passes run once, on the merged code, after both lanes are integrated. The idle-agent rule now has an extra check: the watcher alarms when no agent and no pass is running while the backlog is not empty.

## 12. Speed and usage amendment (2026-12-23, after the owner's order to accelerate)
Measured critical path (sources: /home/user/verify/pass1/progress.txt, agent task records): one verification pass = build + unit net8 54 min + net48 1 h 48 + differential 12.5 min = about 3 h; six in a row = about 18 h. Lane runs this round: AC 3.2 h, AD 4.1 h, AF 1.2 h.
Q-1 Watcher: STALE alarms only when the heartbeat is older than 45 min AND no file changed in the agent's clone/logs in 30 min (false alarms cost 6 turns on 2026-12-22/23). Started with timeout 7200000.
Q-2 No lane idles: when a lane hands back, the next backlog lane starts in the same turn; merges done at once.
Q-3 Final gate: the six passes are independent runs of one commit, so they may run in parallel in child sessions if each can install the .NET 8 SDK (test: session_01YP4o7Ri8y1DaEbQxjZ3Xkb). Otherwise serial here. Either way six green passes on the identical final commit, no filter.
Q-4 Slow category (lane AE) only for the everyday T1/T2 runs; the gate runs everything.
Q-5 One short message per event; no recaps; no progress turns unless an alarm or hand-back.
