#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
CLI_PROJECT="${REPO_ROOT}/PracticeDev.Cli/PracticeDev.Cli.csproj"
NUPKG_DIR="${REPO_ROOT}/PracticeDev.Cli/nupkg"

echo "Packing PracticeDev.Cli..."
dotnet pack "${CLI_PROJECT}" -c Release -o "${NUPKG_DIR}" --nologo

echo "Installing/updating global dotnet tool 'pd'..."
dotnet tool uninstall -g PracticeDev.Cli >/dev/null 2>&1 || true
dotnet tool install -g PracticeDev.Cli --add-source "${NUPKG_DIR}" --no-cache

echo "Registering default workspace: ${REPO_ROOT}"
pd init "${REPO_ROOT}"

echo ""
echo "Done. Run 'pd status' from any directory."
