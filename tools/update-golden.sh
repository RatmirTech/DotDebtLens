#!/usr/bin/env bash
# Regenerates tests/golden/basic-web-api.clfg.zip and docs/clfg-schema/example/*.json.
# Run this consciously and review the diff as code (skill §10) - never call it from CI or a pre-commit hook.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
dotnet run --project tools/UpdateGolden
