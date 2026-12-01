// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

namespace Moryx.Drivers.Ros2;

/// <summary>
/// Reliability QoS policy of a topic
/// </summary>
public enum Ros2Reliability
{
    /// <summary>
    /// Guarantee that samples are delivered, may retry multiple times
    /// </summary>
    Reliable,

    /// <summary>
    /// Attempt to deliver samples, but may lose them if the network is not robust
    /// </summary>
    BestEffort,

    /// <summary>
    /// Use the default of the underlying middleware
    /// </summary>
    SystemDefault
}
