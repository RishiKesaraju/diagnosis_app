#!/usr/bin/env bash
# Creates the MAUI project from the official template, then drops our code on top.
# Prereq: .NET SDK + MAUI workload (dotnet workload install maui) + Xcode for iOS.
set -euo pipefail
cd "$(dirname "$0")"
APP=WoundAI.Mobile

if [ -d "$APP" ]; then echo "$APP already exists. Delete that folder to re-run."; exit 1; fi

dotnet new maui -n "$APP" -o "$APP"
cd "$APP"
dotnet add package CommunityToolkit.Mvvm
rm -f MainPage.xaml MainPage.xaml.cs
cp -R ../overlay/. .

# ---- iOS: permissions + allow plain http to localhost (dev only) ----
PL=Platforms/iOS/Info.plist
PB=/usr/libexec/PlistBuddy
if [ -x "$PB" ] && [ -f "$PL" ]; then
  $PB -c "Add :NSCameraUsageDescription string 'Take photos of wounds so the app can analyze them.'" "$PL" 2>/dev/null || true
  $PB -c "Add :NSPhotoLibraryUsageDescription string 'Choose a wound photo to analyze.'" "$PL" 2>/dev/null || true
  $PB -c "Add :NSAppTransportSecurity dict" "$PL" 2>/dev/null || true
  $PB -c "Add :NSAppTransportSecurity:NSAllowsLocalNetworking bool true" "$PL" 2>/dev/null || true
  echo "iOS Info.plist patched."
else
  echo "Skipped iOS plist patch (no PlistBuddy). Add camera/photo usage strings + NSAllowsLocalNetworking manually."
fi

# ---- Android: camera permission + cleartext http for the emulator (dev only) ----
AM=Platforms/Android/AndroidManifest.xml
if [ -f "$AM" ]; then
python3 - "$AM" <<'PY'
import sys, re
p = sys.argv[1]; s = open(p, encoding="utf-8").read()
if "usesCleartextTraffic" not in s:
    s = s.replace("<application ", '<application android:usesCleartextTraffic="true" ', 1)
if "android.permission.CAMERA" not in s:
    s = s.replace("</manifest>", '\t<uses-permission android:name="android.permission.CAMERA" />\n\t<uses-feature android:name="android.hardware.camera" android:required="false" />\n</manifest>')
open(p, "w", encoding="utf-8").write(s)
print("Android manifest patched.")
PY
fi

echo
echo "Done. Next:"
echo "  1) In another terminal:  cd ../../src/WoundAI.Api && dotnet run"
echo "  2) Run the app on a simulator (see top-level README)."
