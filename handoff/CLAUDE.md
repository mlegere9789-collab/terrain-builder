# Standing operating rules for the Terrain Builder work (binding; full text: /home/user/briefs/OPERATING_PLAN.md, also delivered to the owner as a PDF)

Owner orders: full auto, no questions, no update_environment/create_environment, English only, nothing country- or city-specific, truthful reports, no install file before the final gate (six consecutive green full passes) is green, never claim Rhino/Windows behaviour was tested.

My usage rules:
- R-1 NO POLLING. Long steps run as background commands that end by themselves; I wake only on failure, finished stage, stale agent, or the 2-hour digest while agents run.
- R-2 Progress question = read /home/user/status/DIGEST.txt (one tool call) and answer in at most 12 lines.
- R-3 Never read a whole log: last 20 lines or a grep for failures.
- R-4 Short messages, one table at most, no recaps.
- R-5 No unrequested work.  R-6 At most 2 agents at once.
- R-7 Every agent has wall-clock and tool-use budgets; decide at 80 %.
- R-8 Never edit the tree under a running pass: work in a clone, merge after.
- R-9 Every number I state has a named source (file/log/task record) or is called "not measured".
- R-10 Rhino/Windows behaviour is "compiled, not run" until the owner runs it.
- R-11 Keep /home/user/status/LEDGER.md (wake-ups, messages to agents); report the counts at each milestone with "Plan compliance: rules kept / broken".

Agent protocol (quote in every brief): lane and file ownership; definition of done with failing-first evidence; budgets; heartbeat file /home/user/status/<agent>.json every 20 min; shared files only via fragments in docs/fragments/<agent>/; merge master before hand-back; scripts/preflight.sh output attached or no merge; claim table with log paths; messages to coordinator only for blocked / unsettled decision / milestone / budget 50 and 80 %.
Tiers: T0 compile, T1 own tests + guards (agents), T2 full unit, T3 net48, T4 differential (coordinator at integration gates only), T5 package.
Final gate: runs ONCE after all lanes are merged (not on a frozen early commit). Six passes one after another on this machine (child sessions have no dotnet SDK). One failure restarts all six; then pure-tag check, package twice, install check, delivery. NEVER leave agents idle while the backlog has work (S-7): backlog = /home/user/briefs/BACKLOG.md. Ops scripts: /home/user/ops.
