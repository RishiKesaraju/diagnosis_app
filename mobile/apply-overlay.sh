#!/usr/bin/env bash
# Copies the latest app code onto your EXISTING mobile/WoundAI.Mobile project (no re-generation, nothing else touched).
set -euo pipefail
cd "$(dirname "$0")"
if [ ! -d WoundAI.Mobile ]; then echo "No WoundAI.Mobile folder yet. Run ./setup-mobile.sh first."; exit 1; fi
cp -R overlay/. WoundAI.Mobile/
echo "Updated WoundAI.Mobile with the latest code, theme and icons."
