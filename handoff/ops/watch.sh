#!/bin/bash
# Zero-token watcher (plan section 5). Writes /home/user/status/DIGEST.txt every 5 min.
# Ends (so the coordinator is woken) when: an alarm condition holds, a verification stage ends/fails, or 2 h passed while agents run.
# usage: watch.sh [--once]
S=/home/user/status; A=/home/user/agents; V=/home/user/verify
start=$(date +%s); last_digest_wake=$start
while true; do
  now=$(date +%s); alarms=""; agents_running=0; out=""
  for j in $S/*.json; do
    [ -e "$j" ] || continue
    n=$(basename $j .json); agents_running=1
    age=$(( (now - $(stat -c %Y $j)) / 60 ))
    task=$(python3 -c "import json;d=json.load(open('$j'));print(d.get('task'),'|',d.get('step'),'|',(d.get('last_test') or {}).get('result'),'|',d.get('budget_used_pct'),'%|blocked:',d.get('blocked'))" 2>/dev/null)
    dirty=$(git -C $A/$n status --short 2>/dev/null | wc -l); lc=$(git -C $A/$n log -1 --format=%ar 2>/dev/null)
    out+="$n: $task | heartbeat ${age} min ago | dirty $dirty | last commit $lc\n"
    if [ $age -gt 45 ]; then act=$(find $A/$n $S/${n}-logs /tmp/$n -mmin -30 -type f -not -path '*/.git/*' 2>/dev/null | head -1); [ -z "$act" ] && alarms+="STALE $n ${age}min (no file activity 30 min); " || out+="  ($n heartbeat old but files changed in the last 30 min: working)\n"; fi
    b=$(python3 -c "import json;d=json.load(open('$j'));print(d.get('budget_used_pct') or 0)" 2>/dev/null); [ "${b:-0}" -ge 80 ] && alarms+="BUDGET80 $n; "
    python3 -c "import json,sys;d=json.load(open('$j'));sys.exit(0 if d.get('blocked') else 1)" 2>/dev/null && alarms+="BLOCKED $n; "
  done
  for p in $V/pass*/progress.txt; do [ -e "$p" ] || continue; out+="$(basename $(dirname $p)): $(tail -1 $p)\n"; grep -qE 'exit [1-9]' $p && alarms+="FAIL $(basename $(dirname $p)); "; done
  load=$(cut -d' ' -f1 /proc/loadavg); free=$(df -P / | awk 'NR==2{print 100-$5+0}')
  out+="machine: load $load, disk free ${free}%\n"
  [ ${free:-100} -lt 15 ] && alarms+="DISK; "
  printf 'updated %s\n%b' "$(date -u +%H:%MZ)" "$out" > $S/DIGEST.txt
  [ -f $V/ALL_DONE ] && alarms+="ALL_PASSES_DONE; "
  if [ -n "$alarms" ]; then echo "ALARM: $alarms"; cat $S/DIGEST.txt; exit 0; fi
  [ "$1" = "--once" ] && { cat $S/DIGEST.txt; exit 0; }
  if [ $agents_running = 1 ] && [ $((now - last_digest_wake)) -ge 7200 ]; then echo "DIGEST (2 h)"; cat $S/DIGEST.txt; exit 0; fi
  sleep 300
done
