#!/bin/zsh
# Lädt die Windows-Fassungen der DreamForge-Spiele per SteamCMD nach ~/Spiele/dreamforge/.
# Aufruf: zsh steam-holen.sh <steam-benutzername>
# Strahd (1904570) und Stone Prophet (1904571) sind DLCs der Haupt-App 1904560 (Ravenloft Series),
# Menzoberranzan (1904550) ist DLC der Haupt-App 1904530. Direkt installieren lassen sich nur die Haupt-Apps
# ("Invalid install path" bei den DLC-IDs); deren Depots bringen die besessenen DLCs mit.
# Erste Anmeldung fragt Passwort und Bestätigung in der Steam-App ab; danach nutzt SteamCMD die gespeicherte Anmeldung.
set -e
steam_user=${1:?Steam-Benutzername als Argument fehlt}
ziel="$HOME/Spiele/dreamforge"
# Eigener Home-Ordner für SteamCMD: sonst teilt es ~/Library/Application Support/Steam mit dem
# Steam-Client und überschreibt dessen Bibliotheksliste (passiert am 09.12.2026).
steamcmd_home="$ziel/.steamcmd-home"
mkdir -p "$ziel" "$steamcmd_home"

hole() {
  local appid=$1 ordner=$2
  print "\n=== $ordner (App $appid) ===\n"
  HOME="$steamcmd_home" steamcmd +@sSteamCmdForcePlatformType windows \
    +force_install_dir "$ziel/$ordner" \
    +login "$steam_user" \
    +app_update "$appid" validate \
    +quit
}

hole 1904560 ravenloft
hole 1904530 menzo

print "\nFertig. Inhalt:"
du -sh "$ziel"/ravenloft "$ziel"/menzo
