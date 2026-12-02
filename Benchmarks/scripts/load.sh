#!/bin/bash
# Usage: load.sh <name> <wrk args...>. Runs wrk on core 1 against the server on core 0 and reports server CPU and RSS.
name=$1; shift
pid=$(pgrep -f '[B]enchmarks.dll serve')
read u0 s0 < <(awk '{print $14, $15}' /proc/$pid/stat)
maxrss=0
( while kill -0 $pid 2>/dev/null; do r=$(awk '/VmRSS/{print $2}' /proc/$pid/status); echo $r; sleep 0.25; done ) > /tmp/rss.$$ &
sampler=$!
t0=$(date +%s.%N)
out=$(taskset -c 1 wrk "$@" 2>&1)
t1=$(date +%s.%N)
kill $sampler
read u1 s1 < <(awk '{print $14, $15}' /proc/$pid/stat)
cpu=$(echo "scale=0; (($u1+$s1)-($u0+$s0)) / ($t1-$t0)" | bc)
rss=$(sort -n /tmp/rss.$$ | tail -1); rm -f /tmp/rss.$$
rps=$(echo "$out" | awk '/Requests\/sec/{print $2}')
lat=$(echo "$out" | awk '/Latency/ && !/Distribution/{print $2}')
p50=$(echo "$out" | awk '$1=="50%"{print $2}'); p99=$(echo "$out" | awk '$1=="99%"{print $2}')
tr=$(echo "$out" | awk '/Transfer\/sec/{print $2}')
err=$(echo "$out" | grep -E "Non-2xx|Socket errors" | tr '\n' ' ')
printf "%-28s rps=%-9s p50=%-8s p99=%-8s transfer=%-9s serverCPU=%s%% peakRSS=%sMB %s\n" "$name" "$rps" "$p50" "$p99" "$tr" "$cpu" "$((rss/1024))" "$err"
