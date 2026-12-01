// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.Drivers.Ros2.Conversion;
using Moryx.Drivers.Ros2.Topics;
using Std = Moryx.Drivers.Ros2.Generated.Std;

namespace Moryx.Drivers.Ros2.Tests;

[TestFixture]
public class TestRos2PrimitiveTypes
{
    private static IEnumerable<TestCaseData> PrimitiveValues()
    {
        yield return new TestCaseData(TypeCode.Boolean, true, "std_msgs/msg/Bool");
        yield return new TestCaseData(TypeCode.Char, 'A', "std_msgs/msg/Char");
        yield return new TestCaseData(TypeCode.SByte, (sbyte)-5, "std_msgs/msg/Int8");
        yield return new TestCaseData(TypeCode.Byte, (byte)200, "std_msgs/msg/UInt8");
        yield return new TestCaseData(TypeCode.Int16, (short)-1234, "std_msgs/msg/Int16");
        yield return new TestCaseData(TypeCode.UInt16, (ushort)54321, "std_msgs/msg/UInt16");
        yield return new TestCaseData(TypeCode.Int32, -123456, "std_msgs/msg/Int32");
        yield return new TestCaseData(TypeCode.UInt32, 4000000000u, "std_msgs/msg/UInt32");
        yield return new TestCaseData(TypeCode.Int64, long.MinValue, "std_msgs/msg/Int64");
        yield return new TestCaseData(TypeCode.UInt64, ulong.MaxValue, "std_msgs/msg/UInt64");
        yield return new TestCaseData(TypeCode.Single, 3.25f, "std_msgs/msg/Float32");
        yield return new TestCaseData(TypeCode.Double, Math.PI, "std_msgs/msg/Float64");
        yield return new TestCaseData(TypeCode.String, "Hello ROS", "std_msgs/msg/String");
    }

    [TestCaseSource(nameof(PrimitiveValues))]
    public void RoundTrip_PrimitiveValue_KeepsValue(TypeCode typeCode, IConvertible value, string rosMessageType)
    {
        // Arrange
        var topic = new Ros2TopicPrimitive { MessageNameEnum = typeCode };

        // Act
        var ros = topic.ToRos(value);
        var result = topic.FromRosMessage(ros, topic.MessageType!);

        // Assert
        Assert.That(topic.RosMessageType, Is.EqualTo(rosMessageType));
        Assert.That(ros.GetType(), Is.EqualTo(topic.RosType));
        Assert.That(result, Is.EqualTo(value));
        Assert.That(result.GetType(), Is.EqualTo(value.GetType()));
    }

    [Test(Description = "Values are written into the data field of the std_msgs message")]
    public void ToRos_Int32_WritesDataField()
    {
        // Act
        var ros = (Std.Int32)Ros2PrimitiveTypes.ToRos(42, typeof(Std.Int32));

        // Assert
        Assert.That(ros.Data, Is.EqualTo(42));
    }

    [TestCase(TypeCode.Decimal)]
    [TestCase(TypeCode.DateTime)]
    [TestCase(TypeCode.Object)]
    public void MessageNameEnum_UnsupportedTypeCode_LeavesTopicUnresolved(TypeCode typeCode)
    {
        // Act
        var topic = new Ros2TopicPrimitive { MessageNameEnum = typeCode };

        // Assert
        Assert.That(topic.MessageType, Is.Null);
        Assert.That(topic.RosType, Is.Null);
        Assert.That(topic.MessageNameEnum, Is.EqualTo(TypeCode.Empty));
    }
}
