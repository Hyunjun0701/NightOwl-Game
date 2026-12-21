#!/bin/bash
# NightOwl full test pass (Git Bash on Windows). Unity Editor must be closed.
#   1) EditMode unit tests      2) single-player bot run with perf budget      3) 2-player co-op run (host + client, localhost)
# usage: Tools/run_all_tests.sh [--build]
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="/c/Program Files/Unity/Hub/Editor/6000.4.3f1/Editor/Unity.exe"
OUT="$ROOT/TestResults/$(date +%Y%m%d_%H%M%S)"
EXE="$ROOT/Builds/NightOwl/NightOwl.exe"
mkdir -p "$OUT"
fail=0

if [ "${1:-}" = "--build" ]; then
  echo "== building player"
  "$UNITY" -batchmode -quit -projectPath "$ROOT" -executeMethod NightOwlGameSetup.BuildWindows -logFile "$OUT/build.log" || { echo "BUILD FAILED"; exit 1; }
fi

echo "== 1/3 unit tests"
"$UNITY" -batchmode -projectPath "$ROOT" -runTests -testPlatform EditMode -testResults "$OUT/unit.xml" -logFile "$OUT/unit.log"
python - "$OUT/unit.xml" <<'EOF' || fail=1
import sys, xml.etree.ElementTree as ET
r = ET.parse(sys.argv[1]).getroot()
print(f"   {r.get('passed')}/{r.get('total')} passed")
for tc in r.iter('test-case'):
    if tc.get('result') != 'Passed':
        print('   FAIL', tc.get('name'))
sys.exit(0 if r.get('result') == 'Passed' else 1)
EOF

echo "== 2/3 single-player bot (7 waves, budget: 60 fps, <=3 GC / 5 s)"
timeout 500 "$EXE" -batchmode -nographics -autotest -autotest-out "$OUT/solo" -autotest-time 420 -autotest-god -autotest-speed 3 \
  -autotest-minfps 60 -autotest-maxgc 3 -logFile "$OUT/solo.log" > /dev/null 2>&1 || fail=1
grep -E "VERDICT|GAME ENDED" "$OUT/solo/autotest.log" | sed 's/^/   /'

echo "== 3/3 co-op (host + client)"
( timeout 260 "$EXE" -batchmode -nographics -autotest -autotest-out "$OUT/host" -autotest-time 200 -autotest-god -host -logFile "$OUT/host.log" > /dev/null 2>&1 & )
sleep 8
timeout 240 "$EXE" -batchmode -nographics -autotest -autotest-out "$OUT/client" -autotest-time 180 -autotest-god -autotest-clientchest -join 127.0.0.1 -logFile "$OUT/client.log" > /dev/null 2>&1 || fail=1
sleep 25
snaps=$(grep -E "net CLIENT" "$OUT/client/autotest.log" | tail -1)
echo "   client: ${snaps#*net }"
grep -E "VERDICT" "$OUT/host/autotest.log" "$OUT/client/autotest.log" | sed 's/^/   /'
grep -q "snaps [1-9]" <<< "$snaps" || { echo "   FAIL: client received no snapshots"; fail=1; }
grep -q "VERDICT FAIL" "$OUT/host/autotest.log" "$OUT/client/autotest.log" && { echo "   FAIL: co-op verdict"; fail=1; }
grep -q "pingsRecv=[1-9]" "$OUT/host/autotest.log" || { echo "   FAIL: host never received the client ping"; fail=1; }
chest=$(grep -E "client chest" "$OUT/client/autotest.log" | tail -1)
echo "   ${chest#*] }"
grep -q "perks=[1-9]" <<< "$chest" || { echo "   FAIL: client chest open did not deliver a prize"; fail=1; }

echo "== 4/4 solo level-up freeze"
timeout 300 "$EXE" -batchmode -nographics -autotest -autotest-out "$OUT/freeze" -autotest-time 130 -autotest-god -autotest-freezetest -logFile "$OUT/freeze.log" > /dev/null 2>&1
frz=$(grep -E "freeze:" "$OUT/freeze/autotest.log" | head -1)
echo "   ${frz#*] }"
grep -q "open timeScale=0.00 after pick timeScale=1.00 perkOpen=False" <<< "$frz" || { echo "   FAIL: level-up picker did not freeze/resume"; fail=1; }

echo "== results in $OUT"
[ $fail -eq 0 ] && echo "ALL PASS" || echo "SOMETHING FAILED"
exit $fail
