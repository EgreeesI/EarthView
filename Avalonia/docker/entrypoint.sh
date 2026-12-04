#!/bin/bash
# Spustenie EarthView v kontajneri.
#   EARTHVIEW_MODE=browser  – virtuálna obrazovka + noVNC, okno v prehliadači na http://localhost:6080
#   EARTHVIEW_MODE=wslg     – okno priamo vo Windows 11 cez WSLg (DISPLAY/WAYLAND z hostiteľa)
set -e
APP=/opt/earthview/EarthView
MODE="${EARTHVIEW_MODE:-browser}"

if [ "$MODE" = "wslg" ]; then
    echo "EarthView: režim WSLg (DISPLAY=${DISPLAY:-?})"
    exec "$APP" "$@"
fi

W="${SCREEN_WIDTH:-1600}"; H="${SCREEN_HEIGHT:-900}"
export DISPLAY=:1
rm -f /tmp/.X1-lock /tmp/.X11-unix/X1 2>/dev/null || true
Xvfb :1 -screen 0 "${W}x${H}x24" +extension GLX -nolisten tcp >/tmp/xvfb.log 2>&1 &
for i in $(seq 1 50); do [ -e /tmp/.X11-unix/X1 ] && break; sleep 0.1; done
openbox >/tmp/openbox.log 2>&1 &
# VNC je dostupné len vnútri kontajnera; von ide iba noVNC (port 6080)
x11vnc -display :1 -localhost -forever -shared -nopw -quiet -rfbport 5900 >/tmp/x11vnc.log 2>&1 &
websockify --web=/usr/share/novnc 6080 localhost:5900 >/tmp/websockify.log 2>&1 &
echo "EarthView beží – otvor v prehliadači: http://localhost:6080"

# aplikácia sa po zatvorení okna spustí znova (napr. po zmene jazyka)
export EARTHVIEW_SUPERVISED=1
while true; do
    "$APP" --maximized "$@" || true
    sleep 1
done
