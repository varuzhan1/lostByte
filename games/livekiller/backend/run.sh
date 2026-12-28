#!/bin/sh
set -eu
cd "$(dirname "$0")"
if [ "${1:-}" = "--build" ] || [ ! -f target/arena-0.1.0.jar ]; then
  sh ../../../mvnw -ntp package
  if [ "${1:-}" = "--build" ]; then exit 0; fi
fi
exec java -jar target/arena-0.1.0.jar
