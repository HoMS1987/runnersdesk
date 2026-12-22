#!/bin/sh
# Starts RunnersDesk from the portable package. All data stays in the "data" folder next to this script (ADR 0013).
here="$(cd "$(dirname "$0")" && pwd)"
export RUNNERSDESK_DATA="$here/data"
# The server finds its web files relative to the working directory, so start it from its own folder.
cd "$here/app" && exec ./RunnersDesk.Server
