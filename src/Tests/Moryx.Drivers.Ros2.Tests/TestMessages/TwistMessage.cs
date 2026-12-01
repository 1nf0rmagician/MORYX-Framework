// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.AbstractionLayer.Drivers.Message;

namespace Moryx.Drivers.Ros2.Tests.TestMessages;

/// <summary>
/// Application representation of 'geometry_msgs/msg/Vector3'
/// </summary>
public class VectorMessage
{
    public double X { get; set; }

    public double Y { get; set; }

    public double Z { get; set; }
}

/// <summary>
/// Application representation of 'geometry_msgs/msg/Twist'
/// </summary>
public class TwistMessage
{
    public VectorMessage? Linear { get; set; }

    public VectorMessage? Angular { get; set; }
}

/// <summary>
/// Twist message, which carries the topic it was received on or should be published to
/// </summary>
public class IdentifiedTwistMessage : TwistMessage, IIdentifierMessage
{
    public string Identifier { get; set; } = string.Empty;
}

/// <summary>
/// Message containing only a part of the properties of 'geometry_msgs/msg/Twist' and an additional property
/// </summary>
public class PartialTwistMessage
{
    public VectorMessage? Linear { get; set; }

    public string? Comment { get; set; }
}
