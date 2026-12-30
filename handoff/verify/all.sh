#!/bin/bash
for n in 1 2 3 4 5 6; do bash /home/user/verify/round.sh $n; done
echo "$(date -u +%T)Z all six done" > /home/user/verify/ALL_DONE
