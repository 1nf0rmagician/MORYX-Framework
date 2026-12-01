#!/bin/bash

docker exec ros2-test bash -c \
"source /opt/ros/jazzy/setup.bash && $*"