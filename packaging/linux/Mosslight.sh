#!/usr/bin/env bash
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP="$HERE/Mosslight"

if [[ ! -f "$APP" ]]; then
  echo "找不到 Mosslight（应和本脚本在同一目录）：$APP" >&2
  exit 1
fi

if [[ ! -x "$APP" ]]; then
  chmod +x "$APP" 2>/dev/null || true
fi

if [[ -z "${DOTNET_ROOT:-}" ]]; then
  for candidate in \
    "$HOME/.dotnet" \
    "/usr/share/dotnet" \
    "/usr/lib/dotnet" \
    "/usr/local/share/dotnet" \
    "/opt/dotnet"
  do
    if [[ -x "$candidate/dotnet" ]]; then
      export DOTNET_ROOT="$candidate"
      break
    fi
  done
fi

if [[ -n "${DOTNET_ROOT:-}" ]]; then
  export PATH="$DOTNET_ROOT:$PATH"
fi

exec "$APP" "$@"
