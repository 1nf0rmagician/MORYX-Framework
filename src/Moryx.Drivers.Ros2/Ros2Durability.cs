// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

namespace Moryx.Drivers.Ros2;

/// <summary>
/// Durability QoS policy of a topic
/// </summary>
public enum Ros2Durability
{
    /// <summary>
    /// No attempt is made to persist samples
    /// </summary>
    Volatile,

    /// <summary>
    /// The publisher is responsible for persisting samples for late-joining subscribers
    /// </summary>
    TransientLocal,

    /// <summary>
    /// Use the default of the underlying middleware
    /// </summary>
    SystemDefault
}
