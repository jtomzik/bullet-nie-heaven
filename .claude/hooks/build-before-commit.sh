#!/usr/bin/env bash
# PreToolUse hook (Bash): blokuje "git commit", jeśli `dotnet build` nie przechodzi.
# Zasada zespołu: tylko kompilujący się kod trafia do commita.

input=$(cat)
case "$input" in
  *"git commit"*|*"git -C"*commit*) ;;
  *) exit 0 ;;
esac

cd "${CLAUDE_PROJECT_DIR:-.}" || exit 0

if ! command -v dotnet >/dev/null 2>&1; then
  echo "Uwaga: brak dotnet w PATH, nie sprawdzono buildu przed commitem." >&2
  exit 0
fi

if ! output=$(dotnet build BulletNieHeaven.sln -nologo -v q 2>&1); then
  echo "dotnet build nie przechodzi, commit zablokowany. Napraw błędy i spróbuj ponownie:" >&2
  echo "$output" | grep -E "error|Error" | head -30 >&2
  exit 2
fi
exit 0
