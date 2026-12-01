// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.Drivers.Ros2.Client;
using Moryx.Drivers.Ros2.Tests.TestMessages;
using Moryx.Drivers.Ros2.Topics;
using Geometry = Moryx.Drivers.Ros2.Generated.Geometry;
using Std = Moryx.Drivers.Ros2.Generated.Std;

namespace Moryx.Drivers.Ros2.Tests;

[TestFixture]
public class TestDriverChannelFunctions : Ros2DriverTestBase
{
    private Ros2TopicPrimitive _chatter = null!;
    private Ros2TopicMapped _cmdVel = null!;

    [SetUp]
    public async Task SetupTopics()
    {
        Driver.Namespace = "/robot";
        _chatter = await AddTopicAsync(new Ros2TopicPrimitive
        {
            Identifier = "/chatter",
            MessageNameEnum = TypeCode.String
        });
        _cmdVel = await AddTopicAsync(new Ros2TopicMapped
        {
            Identifier = "cmd_vel",
            RosMessageType = "geometry_msgs/msg/Twist",
            MessageName = nameof(IdentifiedTwistMessage),
            Reliability = Ros2Reliability.BestEffort,
            Depth = 1
        });
        await StartDriverAsync();
    }

    private FakeRos2Client Client => Network.Current!;

    private FakePublisher PublisherOf(string topicName) => Client.Publishers.Single(p => p.TopicName == topicName && !p.Disposed);

    private FakeSubscription SubscriptionOf(string topicName) => Client.Subscriptions.Single(s => s.TopicName == topicName && !s.Disposed);

    [Test(Description = "Publisher and subscription are created with the configured type and QoS")]
    public void Start_BiDirectionalTopics_CreatesPublisherAndSubscription()
    {
        // Assert
        Assert.That(Client.Publishers, Has.Count.EqualTo(2));
        Assert.That(Client.Subscriptions, Has.Count.EqualTo(2));

        var publisher = PublisherOf("cmd_vel");
        Assert.That(publisher.RosMessageType, Is.EqualTo(typeof(Geometry.Twist)));
        Assert.That(publisher.Qos, Is.EqualTo(new Ros2QosSettings(Ros2Reliability.BestEffort, Ros2Durability.Volatile, 1)));
        Assert.That(SubscriptionOf("/chatter").RosMessageType, Is.EqualTo(typeof(Std.String)));
    }

    [TestCase(TopicType.PublishOnly, 1, 0)]
    [TestCase(TopicType.SubscribeOnly, 0, 1)]
    [TestCase(TopicType.BiDirectional, 1, 1)]
    public void TopicTypeChanged_RecreatesEndpoints(TopicType topicType, int publishers, int subscriptions)
    {
        // Act
        _chatter.TopicType = topicType;

        // Assert
        Assert.That(Client.Publishers.Count(p => p.TopicName == "/chatter" && !p.Disposed), Is.EqualTo(publishers));
        Assert.That(Client.Subscriptions.Count(s => s.TopicName == "/chatter" && !s.Disposed), Is.EqualTo(subscriptions));
    }

    [Test(Description = "Renaming a topic replaces its publisher and subscription")]
    public void IdentifierChanged_RecreatesEndpoints()
    {
        // Act
        _chatter.Identifier = "/news";

        // Assert
        Assert.That(Client.Publishers.Single(p => p.TopicName == "/chatter").Disposed, Is.True);
        Assert.That(PublisherOf("/news"), Is.Not.Null);
        Assert.That(SubscriptionOf("/news"), Is.Not.Null);
    }

    [Test(Description = "Invalid topic names are ignored")]
    public void IdentifierChanged_InvalidName_KeepsTopic()
    {
        // Act
        _chatter.Identifier = "/invalid topic";

        // Assert
        Assert.That(_chatter.Identifier, Is.EqualTo("/chatter"));
        Assert.That(PublisherOf("/chatter"), Is.Not.Null);
    }

    [Test(Description = "Topics added while connected are created immediately, stopped topics are released")]
    public async Task TopicAddedAndRemoved_WhileRunning_ManagesEndpoints()
    {
        // Act
        var topic = await AddTopicAsync(new Ros2TopicPrimitive { Identifier = "/counter", MessageNameEnum = TypeCode.Int32 });
        var publisher = PublisherOf("/counter");
        await ((Modules.IAsyncPlugin)topic).StopAsync();

        // Assert
        Assert.That(publisher.RosMessageType, Is.EqualTo(typeof(Std.Int32)));
        Assert.That(publisher.Disposed, Is.True);
        Assert.That(Client.Subscriptions.Single(s => s.TopicName == "/counter").Disposed, Is.True);
    }

    [Test(Description = "Topics with an unknown ROS message type are not created and can not publish")]
    public async Task AddTopic_UnknownRosMessageType_NoEndpoints()
    {
        // Act
        var topic = await AddTopicAsync(new Ros2TopicMapped
        {
            Identifier = "/custom",
            RosMessageType = "my_msgs/msg/Unknown",
            MessageName = nameof(TwistMessage)
        });

        // Assert
        Assert.That(Client.Publishers.Any(p => p.TopicName == "/custom"), Is.False);
        await Assert.ThrowsAsync<InvalidOperationException>(() => topic.SendAsync(new TwistMessage()));
    }

    [Test(Description = "Find channel by configured and resolved topic name")]
    public void Channel_ConfiguredOrResolvedName_ReturnsTopic()
    {
        // Assert
        Assert.That(Driver.Channel("/chatter"), Is.SameAs(_chatter));
        Assert.That(Driver.Channel("cmd_vel"), Is.SameAs(_cmdVel));
        Assert.That(Driver.Channel("/robot/cmd_vel"), Is.SameAs(_cmdVel));
        Assert.That(Driver.Channel("/unknown"), Is.Null);
        Assert.That(Driver.HasChannels, Is.True);
    }

    [Test(Description = "Sending on a topic publishes the converted ROS message")]
    public async Task SendAsync_PrimitiveTopic_PublishesRosMessage()
    {
        // Act
        await _chatter.SendAsync("Hello ROS");

        // Assert
        var published = (Std.String)PublisherOf("/chatter").Published.Single();
        Assert.That(published.Data, Is.EqualTo("Hello ROS"));
    }

    [Test(Description = "Sending a message of the wrong type throws")]
    public async Task SendAsync_WrongType_Throws()
    {
        // Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _chatter.SendAsync(42));
        await Assert.ThrowsAsync<ArgumentException>(() => _cmdVel.SendAsync(new PartialTwistMessage()));
    }

    [Test(Description = "The driver routes messages by their type")]
    public async Task DriverSendAsync_ByMessageType_PublishesOnMatchingTopic()
    {
        // Act
        await Driver.SendAsync(new IdentifiedTwistMessage { Linear = new VectorMessage { X = 2 } });
        await Driver.SendAsync("routed");

        // Assert
        var twist = (Geometry.Twist)PublisherOf("cmd_vel").Published.Single();
        Assert.That(twist.Linear.X, Is.EqualTo(2));
        Assert.That(((Std.String)PublisherOf("/chatter").Published.Single()).Data, Is.EqualTo("routed"));
    }

    [Test(Description = "The driver routes identifier messages by their topic name")]
    public async Task DriverSendAsync_IdentifierMessage_PublishesOnIdentifiedTopic()
    {
        // Act
        await Driver.SendAsync(new IdentifiedTwistMessage { Identifier = "/robot/cmd_vel", Angular = new VectorMessage { Z = 1 } });

        // Assert
        var twist = (Geometry.Twist)PublisherOf("cmd_vel").Published.Single();
        Assert.That(twist.Angular.Z, Is.EqualTo(1));
    }

    [Test(Description = "Subscribe-only topics are not used for publishing")]
    public async Task DriverSendAsync_SubscribeOnlyTopic_NotPublished()
    {
        // Arrange
        _chatter.TopicType = TopicType.SubscribeOnly;

        // Act
        await Driver.SendAsync("ignored");

        // Assert
        Assert.That(Client.Publishers.Where(p => p.TopicName == "/chatter").SelectMany(p => p.Published), Is.Empty);
    }

    [Test(Description = "Received ROS messages are converted and raised on topic and driver")]
    public void Receive_MappedTopic_RaisesConvertedMessage()
    {
        // Arrange
        object? topicMessage = null;
        object? driverMessage = null;
        _cmdVel.Received += (_, msg) => topicMessage = msg;
        Driver.Received += (_, msg) => driverMessage = msg;

        // Act
        SubscriptionOf("cmd_vel").Receive(new Geometry.Twist
        {
            Linear = new Geometry.Vector3 { X = 1.5 },
            Angular = new Geometry.Vector3 { Z = -0.5 }
        });

        // Assert
        var twist = topicMessage as IdentifiedTwistMessage;
        Assert.That(twist, Is.Not.Null);
        Assert.That(twist!.Linear!.X, Is.EqualTo(1.5));
        Assert.That(twist.Angular!.Z, Is.EqualTo(-0.5));
        Assert.That(twist.Identifier, Is.EqualTo("/robot/cmd_vel"), "Identifier is the resolved topic name");
        Assert.That(driverMessage, Is.SameAs(topicMessage));
    }

    [Test(Description = "Received primitive messages are raised as .NET primitives")]
    public void Receive_PrimitiveTopic_RaisesPrimitive()
    {
        // Arrange
        object? received = null;
        _chatter.Received += (_, msg) => received = msg;

        // Act
        SubscriptionOf("/chatter").Receive(new Std.String { Data = "from ROS" });

        // Assert
        Assert.That(received, Is.EqualTo("from ROS"));
    }

    [Test(Description = "Messages are published in the waiting state, too")]
    public async Task SendAsync_WaitingForNodes_Publishes()
    {
        // Arrange
        Driver.ExpectedNodes = ["/missing"];

        // Act
        await _chatter.SendAsync("still works");

        // Assert
        Assert.That(Driver.CurrentState, Is.InstanceOf<States.WaitingForNodesState>());
        Assert.That(PublisherOf("/chatter").Published, Has.Count.EqualTo(1));
    }
}
