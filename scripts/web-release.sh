#!/usr/bin/env bash
# Publishes the web client with AOT and serves it on http://localhost:5235, the origin the API allows.
# The first build takes several minutes; later ones are faster.
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet publish src/IM.Client.Browser -c Release -o artifacts/web
echo "Serving on http://localhost:5235"
python3 -m http.server 5235 --bind localhost --directory artifacts/web/wwwroot
