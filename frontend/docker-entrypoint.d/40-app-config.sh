#!/bin/sh
# Writes the runtime config read by index.html (<script src="/config.js">).
set -e
if [ -n "${API_BASE_URL:-}" ]; then
  case "$API_BASE_URL" in
    http://*|https://*) ;;
    *) echo "API_BASE_URL must start with http:// or https://" >&2; exit 1 ;;
  esac
  # The value goes inside a JavaScript string: allow URL characters only, so it cannot inject code.
  if printf '%s' "$API_BASE_URL" | grep -q '[^A-Za-z0-9:/._~%+-]'; then
    echo "API_BASE_URL may only contain letters, digits and : / . _ ~ % + -" >&2
    exit 1
  fi
  printf 'window.__APP_CONFIG__ = { apiBaseUrl: "%s" };\n' "$API_BASE_URL" > /usr/share/nginx/html/config.js
fi
