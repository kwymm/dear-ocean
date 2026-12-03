#!/usr/bin/env bash
# Publishes the web build (Builds/WebGL) and the mockup pages (site/) to GitHub Pages, then checks the served files.
#   bash tools/deploy_web.sh "<commit message>"
# gh-pages is rebuilt from scratch each time, so anything served must live in Builds/WebGL or site/.
set -euo pipefail
ROOT=$(cd "$(dirname "$0")/.." && pwd)
URL=https://kwymm.github.io/dear-ocean
OUT=$(mktemp -d)
cp -r "$ROOT/Builds/WebGL/." "$OUT/"
if [ -d "$ROOT/site" ]; then cp -r "$ROOT/site/." "$OUT/"; fi
touch "$OUT/.nojekyll"
cd "$OUT"
git init -q -b gh-pages
git config core.autocrlf false
git add -A
git -c user.name=kwymm -c user.email=229898651+kwymm@users.noreply.github.com commit -q -m "${1:-deploy}"
git push -q -f https://github.com/kwymm/dear-ocean.git gh-pages
head=$(git rev-parse HEAD)

st=""
for _ in $(seq 1 60); do
  read -r st c < <(gh api repos/kwymm/dear-ocean/pages/builds/latest --jq '.status + " " + .commit' 2>/dev/null || echo "- -")
  if [ "$st" = built ] && [ "$c" = "$head" ]; then break; fi
  sleep 10
done
echo "pages build: $st"

# The CDN can lag a little behind the build: retry each file for up to ~5 minutes
fail=0
for f in index.html Build/* $(cd "$OUT" && find mockups -name index.html 2>/dev/null); do
  want=$(sha1sum "$f" | cut -c1-40)
  ok=""
  for _ in $(seq 1 20); do
    got=$(curl -s "$URL/$f?v=$RANDOM$RANDOM" | sha1sum | cut -c1-40)
    if [ "$got" = "$want" ]; then ok=1; break; fi
    sleep 15
  done
  if [ -n "$ok" ]; then echo "OK   $f"; else echo "DIFF $f"; fail=1; fi
done
rm -rf "$OUT"
exit $fail
