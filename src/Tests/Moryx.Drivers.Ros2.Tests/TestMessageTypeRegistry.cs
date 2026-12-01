// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.Drivers.Ros2.Conversion;
using Geometry = Moryx.Drivers.Ros2.Generated.Geometry;
using Sensor = Moryx.Drivers.Ros2.Generated.Sensor;
using Std = Moryx.Drivers.Ros2.Generated.Std;

namespace Moryx.Drivers.Ros2.Tests;

[TestFixture]
public class TestMessageTypeRegistry
{
    [TestCase("std_msgs/msg/String", typeof(Std.String))]
    [TestCase("geometry_msgs/msg/Twist", typeof(Geometry.Twist))]
    [TestCase("sensor_msgs/msg/JointState", typeof(Sensor.JointState))]
    public void Resolve_KnownName_ReturnsGeneratedType(string name, Type expected)
    {
        // Act
        var type = Ros2MessageTypeRegistry.Resolve(name);

        // Assert
        Assert.That(type, Is.EqualTo(expected));
    }

    [TestCase("my_msgs/msg/Unknown")]
    [TestCase("")]
    [TestCase(null)]
    public void Resolve_UnknownName_ReturnsNull(string? name)
    {
        // Act
        var type = Ros2MessageTypeRegistry.Resolve(name);

        // Assert
        Assert.That(type, Is.Null);
    }

    [Test(Description = "All vendored interface packages are available as possible values")]
    public void Names_ContainsAllVendoredPackages()
    {
        // Act
        var names = new Ros2MessageTypesAttribute().GetValues(null!, null!).ToList();

        // Assert
        Assert.That(names, Does.Contain("builtin_interfaces/msg/Time"));
        Assert.That(names, Does.Contain("std_msgs/msg/Int32"));
        Assert.That(names, Does.Contain("geometry_msgs/msg/PoseStamped"));
        Assert.That(names, Does.Contain("sensor_msgs/msg/LaserScan"));
        Assert.That(names, Is.Ordered.Using((IComparer<string>)StringComparer.Ordinal));
    }

    [Test(Description = "Every std_msgs type used by the primitive topic is available")]
    public void Resolve_AllPrimitiveTypes_Available()
    {
        foreach (var typeCode in Ros2PrimitiveTypes.SupportedTypeCodes)
        {
            Assert.That(Ros2MessageTypeRegistry.Resolve(Ros2PrimitiveTypes.GetRosMessageType(typeCode)), Is.Not.Null, typeCode.ToString());
        }
    }
}
