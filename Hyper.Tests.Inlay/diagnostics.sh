#!/usr/bin/env bash
set -euo pipefail
export NO_COLOR=1 TESTINGPLATFORM_NOCOLOR=1
cd "$(dirname "$0")/.."
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
git archive HEAD | tar -x -C "$work"
cd "$work"
dotnet restore Hyper.Tests.Inlay

expect_failure() {
    if dotnet build "$1" --no-restore -c Release -p:VerifyOnBuild=true > build.log 2>&1; then
        echo "Expected $2 from $1"
        exit 1
    fi
    grep -Fq "$2" build.log || { cat build.log; exit 1; }
    echo "Verified $2"
}

sed -i 's/MaxBytesPerChar = 3/MaxBytesPerChar = 2/' Hyper/HtmlBuffer.cs
expect_failure Hyper INLAY001
sed -i 's/MaxBytesPerChar = 2/MaxBytesPerChar = 3/' Hyper/HtmlBuffer.cs
echo 'class Mutation { void Check(int n) => System.Diagnostics.Debug.Assert(++n > 0); }' > Hyper/Mutation.cs
expect_failure Hyper INLAY003
rm Hyper/Mutation.cs

cat > Hyper/Replay.test.cs <<'CS'
using Inlay;
using TUnit.Core;

public class ReplayTests
{
    [Test, ForAll(Replay = "82_GSendfAq2")]
    public void ReplayBufferWrites(byte[] first, byte[] second)
    {
        using var buffer = new Hyper.HtmlBuffer(1);
        buffer.AppendUtf8(first).AppendUtf8(second);
        if (buffer.Written.SequenceEqual(new byte[] { 75, 96, 59, 232, 213, 112, 78, 226, 135, 145, 84, 238, 159, 189, 212, 210, 240 }))
            throw new InvalidOperationException("Reproduced the expected buffer writes");
    }
}
CS
expect_failure Hyper.Tests.Inlay INLAY100
grep -Fq 'Reproduced the expected buffer writes' build.log || { cat build.log; exit 1; }
grep -Eq 'Replay[.]test[.]cs[(][0-9]+[)].*INLAY100' build.log || { cat build.log; exit 1; }
