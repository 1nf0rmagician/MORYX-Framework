// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.Drivers.Ros2.Conversion;
using Moryx.Drivers.Ros2.Tests.TestMessages;
using Geometry = Moryx.Drivers.Ros2.Generated.Geometry;
using Sensor = Moryx.Drivers.Ros2.Generated.Sensor;

namespace Moryx.Drivers.Ros2.Tests;

[TestFixture]
public class TestRosMessageMapper
{
    [Test(Description = "Nested messages are mapped to the ROS message by property name")]
    public void ToRos_NestedMessage_MapsAllProperties()
    {
        // Arrange
        var twist = new TwistMessage
        {
            Linear = new VectorMessage { X = 1, Y = 2, Z = 3 },
            Angular = new VectorMessage { Z = 0.5 }
        };

        // Act
        var ros = (Geometry.Twist)RosMessageMapper.ToRos(twist, typeof(Geometry.Twist));

        // Assert
        Assert.That(ros.Linear.X, Is.EqualTo(1));
        Assert.That(ros.Linear.Y, Is.EqualTo(2));
        Assert.That(ros.Linear.Z, Is.EqualTo(3));
        Assert.That(ros.Angular.Z, Is.EqualTo(0.5));
    }

    [Test(Description = "Nested messages are mapped from the ROS message by property name")]
    public void FromRos_NestedMessage_MapsAllProperties()
    {
        // Arrange
        var ros = new Geometry.Twist
        {
            Linear = new Geometry.Vector3 { X = 4, Y = 5, Z = 6 },
            Angular = new Geometry.Vector3 { X = 0.1 }
        };

        // Act
        var twist = (TwistMessage)RosMessageMapper.FromRos(ros, typeof(TwistMessage));

        // Assert
        Assert.That(twist.Linear!.X, Is.EqualTo(4));
        Assert.That(twist.Linear.Y, Is.EqualTo(5));
        Assert.That(twist.Linear.Z, Is.EqualTo(6));
        Assert.That(twist.Angular!.X, Is.EqualTo(0.1));
    }

    [Test(Description = "Arrays, lists, strings and builtin types are mapped in both directions")]
    public void RoundTrip_ArraysAndHeader_KeepsValues()
    {
        // Arrange
        var jointState = new JointStateMessage
        {
            Header = new HeaderMessage { FrameId = "base_link", Stamp = new TimeMessage { Sec = 42, Nanosec = 7 } },
            Name = ["shoulder", "elbow"],
            Position = [0.5, -1.25],
            Velocity = [0.1, 0.2]
        };

        // Act
        var ros = (Sensor.JointState)RosMessageMapper.ToRos(jointState, typeof(Sensor.JointState));
        var result = (JointStateMessage)RosMessageMapper.FromRos(ros, typeof(JointStateMessage));

        // Assert
        Assert.That(ros.Header.FrameId, Is.EqualTo("base_link"));
        Assert.That(ros.Header.Stamp.Sec, Is.EqualTo(42));
        Assert.That(ros.Name, Is.EqualTo(new[] { "shoulder", "elbow" }));
        Assert.That(ros.Effort, Is.Not.Null.And.Empty, "Unmapped arrays keep the default");

        Assert.That(result.Header!.Stamp!.Nanosec, Is.EqualTo(7));
        Assert.That(result.Position, Is.EqualTo(new[] { 0.5, -1.25 }));
        Assert.That(result.Velocity, Is.EqualTo(new[] { 0.1, 0.2 }));
    }

    [Test(Description = "Missing and null properties keep the defaults of the ROS message, additional properties are ignored")]
    public void ToRos_PartialMessage_KeepsDefaults()
    {
        // Arrange
        var partial = new PartialTwistMessage { Linear = new VectorMessage { X = 1 }, Comment = "ignored" };

        // Act
        var ros = (Geometry.Twist)RosMessageMapper.ToRos(partial, typeof(Geometry.Twist));

        // Assert
        Assert.That(ros.Linear.X, Is.EqualTo(1));
        Assert.That(ros.Angular, Is.Not.Null);
        Assert.That(ros.Angular.X, Is.Zero);
    }

    [Test(Description = "NaN and infinity are common in sensor data and must be mapped")]
    public void RoundTrip_FloatingPointLiterals_KeepsValues()
    {
        // Arrange
        var scan = new LaserScanMessage { RangeMax = float.PositiveInfinity, Ranges = [1.5f, float.NaN, float.PositiveInfinity] };

        // Act
        var ros = (Sensor.LaserScan)RosMessageMapper.ToRos(scan, typeof(Sensor.LaserScan));
        var result = (LaserScanMessage)RosMessageMapper.FromRos(ros, typeof(LaserScanMessage));

        // Assert
        Assert.That(result.RangeMax, Is.EqualTo(float.PositiveInfinity));
        Assert.That(result.Ranges[0], Is.EqualTo(1.5f));
        Assert.That(float.IsNaN(result.Ranges[1]), Is.True);
        Assert.That(result.Ranges[2], Is.EqualTo(float.PositiveInfinity));
    }

    [Test(Description = "Messages already of the target type are not converted")]
    public void ToRos_RosMessage_ReturnsSameInstance()
    {
        // Arrange
        var ros = new Geometry.Twist();

        // Act
        var result = RosMessageMapper.ToRos(ros, typeof(Geometry.Twist));

        // Assert
        Assert.That(result, Is.SameAs(ros));
    }
}
