// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

namespace Moryx.Drivers.Ros2.Tests.TestMessages;

/// <summary>
/// Application representation of 'builtin_interfaces/msg/Time'
/// </summary>
public class TimeMessage
{
    public int Sec { get; set; }

    public uint Nanosec { get; set; }
}

/// <summary>
/// Application representation of 'std_msgs/msg/Header'
/// </summary>
public class HeaderMessage
{
    public TimeMessage? Stamp { get; set; }

    public string? FrameId { get; set; }
}

/// <summary>
/// Application representation of 'sensor_msgs/msg/JointState'
/// </summary>
public class JointStateMessage
{
    public HeaderMessage? Header { get; set; }

    public string[] Name { get; set; } = [];

    public double[] Position { get; set; } = [];

    public List<double> Velocity { get; set; } = [];
}

/// <summary>
/// Application representation of 'sensor_msgs/msg/LaserScan'
/// </summary>
public class LaserScanMessage
{
    public float RangeMax { get; set; }

    public float[] Ranges { get; set; } = [];
}
