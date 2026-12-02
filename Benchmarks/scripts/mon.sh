#!/bin/bash
# Usage: mon.sh <name> <command...>. Runs the command on core 1 and reports the server's CPU and peak RSS meanwhile.
name=$1; shift
pid=$(pgrep -f '[B]enchmarks.dll serve')
read u0 s0 < <(awk '{print $14, $15}' /proc/$pid/stat)
( while kill -0 $pid 2>/dev/null; do awk '/VmRSS/{print $2}' /proc/$pid/status; sleep 0.25; done ) > /tmp/rss.$$ &
sampler=$!
t0=$(date +%s.%N)
out=$(taskset -c 1 "$@" 2>&1)
t1=$(date +%s.%N)
kill $sampler
read u1 s1 < <(awk '{print $14, $15}' /proc/$pid/stat)
cpu=$(echo "scale=0; (($u1+$s1)-($u0+$s0)) / ($t1-$t0)" | bc)
rss=$(sort -n /tmp/rss.$$ | tail -1); rm -f /tmp/rss.$$
echo "$name | $out | serverCPU=${cpu}% peakRSS=$((rss/1024))MB"
