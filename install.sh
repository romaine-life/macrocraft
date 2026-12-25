#!/usr/bin/env bash
# Builds the game as a program of its own and puts it into your start menu as "Macrocraft". Your save stays where it is.
# Needs Godot's export templates once (Editor > Manage Export Templates).
set -uo pipefail
cd "$(dirname "$0")"; to="$HOME/.local/opt/macrocraft"; menu="$HOME/.local/share/applications"; new=build/linux
# The program reads its own file while it runs, so that file can't change under an open game.
closed() { ! pgrep -f "^$to/macrocraft" >/dev/null || { echo "Macrocraft is open. Close it, then run this again."; exit 1; }; }
closed; rm -rf "$new" "$to.new" "$to.old"; mkdir -p "$new" "$to" "$menu"
[ -d .godot/imported ] || godot --headless --path . --import >build/import.txt 2>&1
godot --headless --path . --export-release Linux "$PWD/$new/macrocraft" >build/export.txt 2>&1
[ -x "$new/macrocraft" ] && ls "$new"/data_*/Macrocraft.Sim.dll >/dev/null 2>&1 || { echo "The build failed. The details are in $PWD/build/export.txt"; exit 1; }
# The new version is complete before it takes the old one's place, so an interrupted run leaves the old one working.
cp icon.svg "$new/icon.svg" && cp -r "$new" "$to.new" || exit 1
closed; mv "$to" "$to.old" && mv "$to.new" "$to" && rm -rf "$to.old" || exit 1
cat >"$menu/macrocraft.desktop" <<END
[Desktop Entry]
Type=Application
Name=Macrocraft
Comment=A real-time strategy game in which you write how your squads fight
Exec="$to/macrocraft"
Icon=$to/icon.svg
Terminal=false
Categories=Game;StrategyGame;
StartupWMClass=macrocraft
END
chmod +x "$menu/macrocraft.desktop" # without this, KDE refuses to open it from anywhere but the menu
echo "Installed. Macrocraft is in your start menu."
