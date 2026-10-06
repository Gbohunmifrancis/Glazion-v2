#!/bin/sh
# Railway job: bulk upload of the staged tiles. Needs GLAZION_ADMIN_PASSWORD; keeps progress on the /state volume
# so a restart resumes. Sleeps afterwards so it never runs twice by itself.
set -u
: "${GLAZION_API:=http://glazion-api-prod.railway.internal:8080}"
if [ -z "${GLAZION_ADMIN_PASSWORD:-}" ]; then
    echo "GLAZION_ADMIN_PASSWORD is not set on this service"; exec sleep infinity
fi
if [ ! -d /state ]; then
    echo "warning: no volume at /state; progress will not survive a restart"; mkdir -p /state
fi
python -u /job/upload_all.py --api "$GLAZION_API" --admin "${GLAZION_ADMIN_USER:-admin}" --data /job/Data \
    --state /state/upload-all-state.json --pilot-state /job/pilot-seed.json \
    --materials /job/materials.json --skipped-report /state/skipped-tiles.txt --workers "${WORKERS:-8}"
echo "== job finished (exit $?); delete this service and its volume when done"
exec sleep infinity
