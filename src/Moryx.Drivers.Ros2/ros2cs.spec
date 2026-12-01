# Code generation of ROS 2 interface types with ros2cs (part of Rcl.NET).
# The interface definitions are vendored in ./Interfaces, so no ROS installation
# is required during build. Generated types are internal to the driver to keep
# Rcl.NET types out of the public API.

abi portable
internal

namespace Moryx.Drivers.Ros2.Generated

from-directory ./Interfaces

include builtin_interfaces
include std_msgs
include geometry_msgs
include sensor_msgs
