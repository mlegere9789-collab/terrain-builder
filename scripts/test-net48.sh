#!/bin/bash
# Runs the xunit unit suite (tests/Terra.Tests.Unit, the same source files) against the net48 builds of the libraries.
# The libraries are compiled for .NET Framework 4.8 (the second target of every Terra.* library, the one Rhino 8's .NET Framework runtime loads);
# the test host is .NET 8, which can load net48 assemblies for everything that does not need Windows-only APIs. The host binds the NuGet
# versions the net48 builds ask for (System.Text.Json 8.0.0.5 ...) to the framework's own assemblies (tests/Terra.Tests.Net48Assemblies/Net48Host.cs).
# usage: scripts/test-net48.sh [--no-build] [dotnet-test arguments, for example --filter "FullyQualifiedName~Terra.Tests.Sun"]
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
PROJ=tests/Terra.Tests.Net48Assemblies/Terra.Tests.Net48Assemblies.csproj
BUILD=1
if [ "${1:-}" = "--no-build" ]; then BUILD=0; shift; fi
if [ "$BUILD" = 1 ]; then
  dotnet build "$PROJ" -c Release --disable-build-servers -m:1
fi
# prove that the assemblies under test really are the net48 builds (byte-identical with the libraries' net48 output)
OUT=tests/Terra.Tests.Net48Assemblies/bin/Release/net8.0
for lib in Terra.Core Terra.Sun Terra.Flora Terra.Materials Terra.Render Terra.City Terra.Env Terra.AnyPlace; do
  if ! cmp -s "$OUT/$lib.dll" "src/$lib/bin/Release/net48/$lib.dll"; then
    echo "ERROR: $lib.dll in the test output is not the net48 build" >&2; exit 2
  fi
done
echo "net48 assemblies confirmed; running the suite on the .NET 8 host"
dotnet test "$PROJ" -c Release --no-build --disable-build-servers "$@"
