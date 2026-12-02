#!/usr/bin/env bash
# Run the XSLT 1.0 parity corpus (P4-28, decisions.md D6): every stylesheet under
# tests/XTransform.Tests/Stylesheets/Xslt10Parity must give the output stored in expected.out
# (rendered by the .NET Framework XslCompiledTransform), or be listed in
# docs/compat-differences.md. Exits non-zero if any case differs.
#
# Usage: eng/check-parity.sh [dotnet test options, e.g. -f net462]
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

dotnet test tests/XTransform.Tests \
  --filter "FullyQualifiedName~Xslt10ParityTests&TestCategory!=RegenerateParity" \
  --nologo "$@"
