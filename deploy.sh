#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")"

TCA_DIR="${TCA_DIR:-/mnt/arrakis/SteamLibrary/steamapps/common/TinyCombatArena}"
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"

dotnet build -c Release "tca-autopilot/tca-autopilot/tca-autopilot.csproj"

install -Dm644 \
    "tca-autopilot/tca-autopilot/bin/Release/net472/tca-autopilot.dll" \
    "$TCA_DIR/BepInEx/plugins/tca-autopilot.dll"

echo "Deployed to $TCA_DIR/BepInEx/plugins/tca-autopilot.dll"
