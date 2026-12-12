#!/bin/sh
# Writes the runtime config read by index.html (<script src="/config.js">).
set -e
if [ -n "${API_BASE_URL:-}" ]; then
  printf 'window.__APP_CONFIG__ = { apiBaseUrl: "%s" };\n' "$API_BASE_URL" > /usr/share/nginx/html/config.js
fi
