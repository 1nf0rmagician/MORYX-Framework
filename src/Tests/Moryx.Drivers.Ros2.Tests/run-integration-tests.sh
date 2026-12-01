#!/bin/bash
# Runs the ROS 2 integration tests inside the ros2-test container (see docker-compose.yml).
# The sources are copied without bin/ and obj/ folders, so build outputs of the host are not mixed in.
# Additional arguments are passed to 'dotnet test'.
set -e

DIR="$(cd "$(dirname "$0")" && pwd)"

"$DIR/ros2.sh" "rsync -a --delete --exclude bin/ --exclude obj/ --exclude .git/ --exclude node_modules/ /repo/ /work/ \
  && cd /work \
  && dotnet test src/Tests/Moryx.Drivers.Ros2.Tests/Moryx.Drivers.Ros2.Tests.csproj --filter Category=Ros2Integration $*"
