// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Moryx.AbstractionLayer.Drivers;
using Moryx.AbstractionLayer.TestTools;
using Moryx.Drivers.Ros2.States;
using Moryx.Drivers.Ros2.Tests.TestMessages;
using Moryx.Drivers.Ros2.Topics;
using Moryx.Logging;
using Moryx.Modules;
using Moryx.Threading;
using Moryx.Tools;

namespace Moryx.Drivers.Ros2.Tests.IntegrationTests;

/// <summary>
/// Tests of the <see cref="Ros2Driver"/> against a real ROS 2 environment using rclnet.
/// Requires a sourced ROS environment with demo_nodes_cpp, see run-integration-tests.sh.
/// </summary>
[TestFixture]
[Category("Ros2Integration")]
[NonParallelizable]
public class TestRos2Integration
{
    private const int TimeoutMs = 30000;

    private ILoggerFactory _loggerFactory = null!;
    private ParallelOperations _parallelOperations = null!;
    private Ros2Driver _driver = null!;
    private readonly List<RosProcess> _processes = [];
    private string _namespace = null!;

    [SetUp]
    public async Task Setup()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ROS_DISTRO")))
        {
            Assert.Ignore("ROS 2 environment is not sourced. Run the integration tests with run-integration-tests.sh");
        }

        ReflectionTool.TestMode = true;

        // Separate namespace per test to not interfere with nodes of other tests
        _namespace = "/it_" + Guid.NewGuid().ToString("N")[..8];
        _loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(new NUnitLoggerProvider()));
        _parallelOperations = new ParallelOperations(_loggerFactory.CreateLogger<ParallelOperations>());
        _driver = new Ros2Driver
        {
            Id = 1,
            Name = "Ros2Driver",
            Logger = new ModuleLogger("Ros2Driver", _loggerFactory),
            ParallelOperations = _parallelOperations,
            Channels = new ReferenceCollectionMock<Ros2Topic>(),
            NodeName = "moryx",
            Namespace = _namespace,
            ReconnectDelayMs = 1000
        };

        await ((IAsyncInitializable)_driver).InitializeAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_driver is null)
        {
            return;
        }

        await ((IAsyncPlugin)_driver).StopAsync();
        ((IDisposable)_driver).Dispose();

        foreach (var process in _processes)
        {
            process.Dispose();
        }

        _processes.Clear();
        _parallelOperations.Dispose();
        _loggerFactory.Dispose();
    }

    [Test(Description = "The driver creates its ROS node and discovers itself")]
    public async Task Start_RosEnvironment_CreatesNode()
    {
        // Act
        await StartDriverAsync();

        // Assert
        Assert.That(_driver.CurrentState, Is.InstanceOf<RunningState>());
        Assert.That(_driver.FullyQualifiedName, Is.EqualTo($"{_namespace}/moryx"));
        await WaitUntilAsync(() => _driver.IsNodeAvailable($"{_namespace}/moryx"));
    }

    [Test(Description = "Nodes of the ROS graph are discovered including their publishers")]
    public async Task Discovery_Talker_DiscoveredWithPublisher()
    {
        // Arrange
        var appeared = new ConcurrentBag<string>();
        _driver.NodeAppeared += (_, node) => appeared.Add(node.FullyQualifiedName);
        await StartDriverAsync();

        // Act
        StartPeer("talker");
        await WaitUntilAsync(() => _driver.IsNodeAvailable($"{_namespace}/talker"));

        // Assert
        var talker = _driver.Nodes.Single(n => n.FullyQualifiedName == $"{_namespace}/talker");
        Assert.That(talker.Name, Is.EqualTo("talker"));
        Assert.That(talker.Namespace, Is.EqualTo(_namespace));
        await WaitUntilAsync(() => _driver.Nodes.Single(n => n.FullyQualifiedName == $"{_namespace}/talker").Publishers
            .Any(p => p.TopicName == $"{_namespace}/chatter" && p.MessageType == "std_msgs/msg/String"));
        Assert.That(appeared, Does.Contain($"{_namespace}/talker"));
    }

    [Test(Description = "The driver is only running while the expected node is available")]
    public async Task ExpectedNode_TalkerStartsAndStops_SwitchesState()
    {
        // Arrange
        _driver.ExpectedNodes = [$"{_namespace}/talker"];
        await StartDriverAsync();
        var stateWithoutTalker = _driver.CurrentState;

        // Act
        var talker = StartPeer("talker");
        await WaitUntilAsync(() => _driver.CurrentState is RunningState);
        talker.Interrupt();

        // Assert
        Assert.That(stateWithoutTalker, Is.InstanceOf<WaitingForNodesState>());
        await WaitUntilAsync(() => _driver.CurrentState is WaitingForNodesState);
        Assert.That(_driver.CurrentState.Classification, Is.EqualTo(StateClassification.Initializing));
    }

    [Test(Description = "Messages of other nodes are received on subscribed topics")]
    public async Task Subscribe_Talker_ReceivesMessages()
    {
        // Arrange
        var received = new ConcurrentQueue<object>();
        var topic = await AddTopicAsync(new Ros2TopicPrimitive
        {
            Identifier = "chatter",
            MessageNameEnum = TypeCode.String,
            TopicType = TopicType.SubscribeOnly
        });
        topic.Received += (_, msg) => received.Enqueue(msg);
        await StartDriverAsync();

        // Act
        StartPeer("talker");

        // Assert
        await WaitUntilAsync(() => !received.IsEmpty);
        Assert.That(received.First(), Is.InstanceOf<string>().And.StartsWith("Hello World: "));
    }

    [Test(Description = "Published messages are received by other nodes")]
    public async Task Publish_Listener_ReceivesMessage()
    {
        // Arrange
        var topic = await AddTopicAsync(new Ros2TopicPrimitive
        {
            Identifier = "chatter",
            MessageNameEnum = TypeCode.String,
            TopicType = TopicType.PublishOnly
        });
        await StartDriverAsync();
        var listener = StartPeer("listener");

        // Act - publish until the listener was discovered and received a message
        await WaitUntilAsync(() =>
        {
            topic.Send("Hello from MORYX");
            return listener.Output.Contains("I heard: [Hello from MORYX]");
        }, pollingMs: 250);

        // Assert
        Assert.That(listener.Output, Does.Contain("I heard: [Hello from MORYX]"));
    }

    [Test(Description = "Nested messages and arrays survive the conversion to and from native ROS messages")]
    public async Task RoundTrip_MappedMessages_ReceivedByOwnSubscription()
    {
        // Arrange
        var twists = new ConcurrentQueue<TwistMessage>();
        var jointStates = new ConcurrentQueue<JointStateMessage>();
        var cmdVel = await AddTopicAsync(new Ros2TopicMapped
        {
            Identifier = "cmd_vel",
            RosMessageType = "geometry_msgs/msg/Twist",
            MessageName = nameof(TwistMessage)
        });
        var jointStatesTopic = await AddTopicAsync(new Ros2TopicMapped
        {
            Identifier = "joint_states",
            RosMessageType = "sensor_msgs/msg/JointState",
            MessageName = nameof(JointStateMessage)
        });
        cmdVel.Received += (_, msg) => twists.Enqueue((TwistMessage)msg);
        jointStatesTopic.Received += (_, msg) => jointStates.Enqueue((JointStateMessage)msg);
        await StartDriverAsync();

        var twist = new TwistMessage { Linear = new VectorMessage { X = 0.5 }, Angular = new VectorMessage { Z = -1.25 } };
        var jointState = new JointStateMessage
        {
            Header = new HeaderMessage { FrameId = "base_link", Stamp = new TimeMessage { Sec = 1700000000, Nanosec = 42 } },
            Name = ["shoulder", "elbow", "wrist"],
            Position = [0.1, 0.2, 0.3],
            Velocity = [1, 2, 3]
        };

        // Act
        await WaitUntilAsync(() =>
        {
            cmdVel.Send(twist);
            jointStatesTopic.Send(jointState);
            return !twists.IsEmpty && !jointStates.IsEmpty;
        }, pollingMs: 250);

        // Assert
        var receivedTwist = twists.First();
        Assert.That(receivedTwist.Linear!.X, Is.EqualTo(0.5));
        Assert.That(receivedTwist.Angular!.Z, Is.EqualTo(-1.25));

        var receivedJointState = jointStates.First();
        Assert.That(receivedJointState.Header!.FrameId, Is.EqualTo("base_link"));
        Assert.That(receivedJointState.Header.Stamp!.Sec, Is.EqualTo(1700000000));
        Assert.That(receivedJointState.Header.Stamp.Nanosec, Is.EqualTo(42));
        Assert.That(receivedJointState.Name, Is.EqualTo(new[] { "shoulder", "elbow", "wrist" }));
        Assert.That(receivedJointState.Position, Is.EqualTo(new[] { 0.1, 0.2, 0.3 }));
        Assert.That(receivedJointState.Velocity, Is.EqualTo(new double[] { 1, 2, 3 }));
    }

    private async Task StartDriverAsync()
    {
        await ((IAsyncPlugin)_driver).StartAsync();
        Assert.That(_driver.CurrentState, Is.Not.InstanceOf<ConnectingState>(), "The ROS node could not be created");
    }

    private async Task<TTopic> AddTopicAsync<TTopic>(TTopic topic) where TTopic : Ros2Topic
    {
        topic.Parent = _driver;
        topic.Logger = new ModuleLogger("Topic", _loggerFactory);
        _driver.Channels.Add(topic);
        await ((IAsyncInitializable)topic).InitializeAsync();
        await ((IAsyncPlugin)topic).StartAsync();
        return topic;
    }

    private RosProcess StartPeer(string executable)
    {
        var process = RosProcess.Start("demo_nodes_cpp", executable, $"-r __ns:={_namespace}");
        _processes.Add(process);
        return process;
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int pollingMs = 50)
    {
        using var cts = new CancellationTokenSource(TimeoutMs);
        while (!condition())
        {
            try
            {
                await Task.Delay(pollingMs, cts.Token);
            }
            catch (OperationCanceledException)
            {
                Assert.Fail($"Condition was not met within {TimeoutMs}ms");
            }
        }
    }
}
