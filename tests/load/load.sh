#!/bin/bash
# Usage: load.sh <label> <jit|aot> <load generator args...>
# Starts a fresh Skirmish server on cores 0-1, then runs the load generator on cores 2-3 and prints its report.
# Build first: dotnet build samples/Skirmish -c Release, and for aot: dotnet publish samples/Skirmish -c Release -r linux-x64 -p:PublishAot=true.
label=$1; kind=$2; shift 2
root=$(cd "$(dirname "$0")/../.." && pwd)
pkill -f 'Skirmish.dll|publish/Skirmish'; sleep 1
# SERVER_ROOT runs the server from another checkout, such as a worktree of an older commit, with this load generator.
cd "${SERVER_ROOT:-$root}/samples/Skirmish"
if [ "$kind" = aot ]; then bin=./bin/Release/net11.0/linux-x64/publish/Skirmish; else bin="dotnet bin/Release/net11.0/Skirmish.dll"; fi
# Information logging writes two lines for every request, so the runs log warnings only.
Logging__LogLevel__Default=${LOGLEVEL:-Warning} nohup taskset -c 0,1 $bin > "/tmp/skirmish-$label.log" 2>&1 &
for i in $(seq 1 40); do curl -sk -o /dev/null https://localhost:5090/ && break; sleep 0.25; done
pid=$(pgrep -f 'Skirmish.dll|publish/Skirmish' | head -1)
idle=$(awk '/VmRSS/{print int($2/1024)}' /proc/$pid/status)
cd "$root/tests/load"
taskset -c 2,3 dotnet run -c Release -- --label "$label ($kind, idle RSS $idle MB)" --pid "$pid" "$@"
pkill -f 'Skirmish.dll|publish/Skirmish'
