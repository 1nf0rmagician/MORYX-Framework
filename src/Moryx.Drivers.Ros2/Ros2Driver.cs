// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using System.Collections.Concurrent;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Runtime.Serialization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Moryx.AbstractionLayer.Drivers;
using Moryx.AbstractionLayer.Drivers.Message;
using Moryx.AbstractionLayer.Drivers.Ros2;
using Moryx.AbstractionLayer.Resources;
using Moryx.Drivers.Ros2.Client;
using Moryx.Drivers.Ros2.States;
using Moryx.Serialization;
using Moryx.StateMachines;
using Moryx.Threading;

namespace Moryx.Drivers.Ros2;

/// <summary>
/// Driver, which creates a ROS 2 node to discover the nodes of the ROS graph
/// and to publish and subscribe several ROS 2 topics referenced as channels
/// </summary>
[ResourceRegistration]
[Display(Name = "ROS 2 Driver", Description = "Driver, which creates a ROS 2 node to discover the ROS graph and to publish and subscribe several topics")]
public class Ros2Driver : Driver, IRos2Driver
{
    internal static readonly ActivitySource _activitySource = new("Moryx.Drivers.Ros2.Ros2Driver");

    private readonly SemaphoreSlim _stateLock = new(1, 1);
    private readonly Ros2GraphCache _graph = new();
    private readonly ConcurrentDictionary<Ros2Topic, TopicEndpoints> _endpoints = new();
    private IRos2Client? _client;
    private int? _scheduledReconnect;
    private int _failedConnectionAttempts;
    private int _graphUpdatePending;

    /// <summary>
    /// Injected service, used for scheduling tasks
    /// </summary>
    public IParallelOperations ParallelOperations { get; set; } = null!;

    /// <summary>
    /// Factory to create the client used for a connection. Defaults to the rclnet client.
    /// </summary>
    internal Func<IRos2Client>? ClientFactory { get; set; }

    #region EntrySerialize

    /// <summary>
    /// String representation of <see cref="Driver.CurrentState"/>
    /// </summary>
    [EntrySerialize]
    [Display(Name = "Driver state", Description = "Current state of the driver")]
    public string DriverState => CurrentState?.ToString() ?? string.Empty;

    /// <summary>
    /// Name of the ROS node created by the driver
    /// </summary>
    [EntrySerialize, DataMember, DefaultValue("moryx_driver")]
    [Display(Name = "Node name", Description = "Name of the ROS node created by the driver")]
    public string NodeName
    {
        get;
        set => ConfigChange(ref field, value);
    } = "moryx_driver";

    /// <summary>
    /// Namespace of the ROS node created by the driver
    /// </summary>
    [EntrySerialize, DataMember, DefaultValue("/")]
    [Display(Name = "Namespace", Description = "Namespace of the ROS node created by the driver, e.g. '/' or '/moryx'")]
    public string Namespace
    {
        get;
        set => ConfigChange(ref field, value);
    } = "/";

    /// <summary>
    /// Fully qualified names of the nodes, which are expected to be available in the ROS graph.
    /// The driver is only <see cref="StateClassification.Running"/>, if all of them are available.
    /// </summary>
    [EntrySerialize, DataMember]
    [Display(Name = "Expected nodes", Description = "Fully qualified names of the nodes, which must be available in the ROS graph for the driver to be running, e.g. '/robot/arm_controller'")]
    public List<string> ExpectedNodes
    {
        get;
        set
        {
            field = value ?? [];
            OnExpectedNodesChanged();
        }
    } = [];

    /// <summary>
    /// Delay for a new connection attempt after a failed attempt
    /// </summary>
    [EntrySerialize, DataMember, DefaultValue(5000)]
    [Display(Name = "Reconnect delay [ms]", Description = "Delay for a new connection attempt after a failed attempt")]
    public int ReconnectDelayMs { get; set; } = 5000;

    /// <summary>
    /// Configuration to record the entire message content of a received or published message to the corresponding System.Diagnostics.Activity
    /// </summary>
    [EntrySerialize, DataMember]
    [Display(Name = "Trace message content", Description = "Record the entire content of published messages in the diagnostics span")]
    public bool TraceMessageContent { get; set; }

    /// <inheritdoc />
    [EntrySerialize]
    [Display(Name = "Fully qualified name", Description = "Fully qualified name of the ROS node created by the driver")]
    public string FullyQualifiedName => _client?.FullyQualifiedName ?? Ros2Names.GetFullyQualifiedName(Namespace, NodeName);

    /// <inheritdoc />
    [EntrySerialize]
    [Display(Name = "Domain id", Description = "ROS domain id the driver communicates in. Configured by the ROS_DOMAIN_ID environment variable.")]
    public int DomainId => _client?.DomainId ?? GetDomainIdFromEnvironment();

    /// <summary>
    /// Fully qualified names of the nodes currently discovered in the ROS graph
    /// </summary>
    [EntrySerialize]
    [Display(Name = "Discovered nodes", Description = "Fully qualified names of the nodes currently discovered in the ROS graph")]
    public List<string> DiscoveredNodes => [.. _graph.Nodes.Select(n => n.FullyQualifiedName)];

    /// <summary>
    /// Availability of the <see cref="ExpectedNodes"/>
    /// </summary>
    [EntrySerialize]
    [Display(Name = "Expected node status", Description = "Availability of the expected nodes")]
    public List<string> ExpectedNodeStatus => [.. NormalizedExpectedNodes.Select(n => $"{n}: {(_graph.Contains(n) ? "available" : "missing")}")];

    /// <summary>
    /// Function to trigger a reconnect. Can be necessary if the configuration was changed or as a debugging tool.
    /// </summary>
    [EntrySerialize]
    [Display(Name = "Reconnect", Description = "Recreates the ROS node of the driver")]
    public void Reconnect()
    {
        ReconnectAsync().GetAwaiter().GetResult();
    }

    /// <summary>
    /// All ROS topics of the driver
    /// </summary>
    [ReferenceOverride(nameof(Children))]
    public IReferences<Ros2Topic> Channels { get; set; } = null!;

    #endregion

    #region Properties

    /// <inheritdoc />
    public IDriver Driver => this;

    /// <inheritdoc />
    public string Identifier => FullyQualifiedName;

    /// <inheritdoc />
    public bool HasChannels => Channels.Count > 0;

    /// <inheritdoc />
    public IReadOnlyList<Ros2NodeInfo> Nodes => _graph.Nodes;

    /// <inheritdoc />
    IReadOnlyList<string> IRos2Driver.ExpectedNodes => NormalizedExpectedNodes;

    /// <inheritdoc />
    public bool AllExpectedNodesAvailable => NormalizedExpectedNodes.All(_graph.Contains);

    private IReadOnlyList<string> NormalizedExpectedNodes =>
        [.. ExpectedNodes.Where(n => !string.IsNullOrWhiteSpace(n)).Select(NormalizeNodeName).Distinct()];

    internal Ros2DriverState State => (Ros2DriverState)CurrentState;

    #endregion

    #region Events

    /// <inheritdoc />
    public event EventHandler<object>? Received;

    /// <inheritdoc />
    public event EventHandler<Ros2NodeInfo>? NodeAppeared;

    /// <inheritdoc />
    public event EventHandler<Ros2NodeInfo>? NodeDisappeared;

    #endregion

    #region Lifecycle

    /// <inheritdoc />
    protected override async Task OnInitializeAsync(CancellationToken cancellationToken)
    {
        await base.OnInitializeAsync(cancellationToken);

        await StateMachine.ForAsyncContext(this).WithAsync<Ros2DriverState>(cancellationToken);
    }

    /// <inheritdoc />
    protected override async Task OnStartAsync(CancellationToken cancellationToken)
    {
        await base.OnStartAsync(cancellationToken);

        await RunLockedAsync(() => State.ConnectAsync(cancellationToken));
    }

    /// <inheritdoc />
    protected override async Task OnStopAsync(CancellationToken cancellationToken)
    {
        await RunLockedAsync(() => State.DisconnectAsync(cancellationToken));

        await base.OnStopAsync(cancellationToken);
    }

    /// <inheritdoc />
    protected override void OnDispose()
    {
        _stateLock.Dispose();

        base.OnDispose();
    }

    #endregion

    #region Connection

    private void ConfigChange(ref string field, string value)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        Reconnect();
    }

    private Task ReconnectAsync()
    {
        // Ignore reconnects before the driver was initialized, e.g. while restoring the configuration
        if (CurrentState is null)
        {
            return Task.CompletedTask;
        }

        return RunLockedAsync(async () =>
        {
            if (State.Classification == StateClassification.Offline)
            {
                return;
            }

            await State.DisconnectAsync();
            await State.ConnectAsync();
        });
    }

    /// <summary>
    /// Creates the ROS node as well as publishers and subscriptions of all topics
    /// </summary>
    /// <returns>True if the ROS node was created</returns>
    internal async Task<bool> TryConnectAsync(CancellationToken cancellationToken)
    {
        await ReleaseConnectionAsync();

        var client = ClientFactory?.Invoke() ?? new RclNetClient(Logger);
        try
        {
            await client.ConnectAsync(NodeName, Ros2Names.NormalizeNamespace(Namespace), cancellationToken);
        }
        catch (Exception e)
        {
            // Only log the first failure as error to not flood the log while retrying
            if (_failedConnectionAttempts++ == 0)
            {
                Logger.LogError(e, "Failed to create ROS node {node}. Retrying every {delay}ms. Make sure the ROS environment is sourced.",
                    Ros2Names.GetFullyQualifiedName(Namespace, NodeName), ReconnectDelayMs);
            }
            else
            {
                Logger.LogDebug(e, "Failed to create ROS node {node}", Ros2Names.GetFullyQualifiedName(Namespace, NodeName));
            }

            await DisposeClientAsync(client);
            return false;
        }

        _failedConnectionAttempts = 0;
        _client = client;
        client.GraphChanged += OnClientGraphChanged;
        Logger.LogInformation("Created ROS node {node} in domain {domainId}", client.FullyQualifiedName, client.DomainId);

        foreach (var topic in Channels)
        {
            CreateEndpoints(topic);
        }

        UpdateGraph(client);
        return true;
    }

    /// <summary>
    /// Releases publishers, subscriptions and the ROS node of the driver
    /// </summary>
    internal async Task ReleaseConnectionAsync()
    {
        CancelScheduledReconnect();

        foreach (var topic in _endpoints.Keys.ToList())
        {
            RemoveEndpoints(topic);
        }

        var client = _client;
        if (client is not null)
        {
            _client = null;
            client.GraphChanged -= OnClientGraphChanged;
            await DisposeClientAsync(client);
            Logger.LogInformation("Released ROS node {node}", client.FullyQualifiedName);
        }

        RaiseNodeEvents(_graph.Clear());
    }

    private async Task DisposeClientAsync(IRos2Client client)
    {
        try
        {
            await client.DisposeAsync();
        }
        catch (Exception e)
        {
            Logger.LogWarning(e, "Failed to release ROS client");
        }
    }

    /// <summary>
    /// Schedules a new connection attempt after <see cref="ReconnectDelayMs"/>
    /// </summary>
    internal void ScheduleReconnect()
    {
        CancelScheduledReconnect();

        // Called within the state lock, so the callback can not run before the id was assigned
        var timerId = 0;
        timerId = ParallelOperations.ScheduleExecution(() => RunLockedInBackground(() =>
        {
            // Ignore attempts, which were cancelled while waiting for the lock
            if (_scheduledReconnect != timerId)
            {
                return Task.CompletedTask;
            }

            // The one-shot timer is done, it must not be stopped anymore
            _scheduledReconnect = null;
            return State.RetryConnectAsync();
        }), ReconnectDelayMs, -1);
        _scheduledReconnect = timerId;
    }

    private void CancelScheduledReconnect()
    {
        if (_scheduledReconnect is { } timerId)
        {
            ParallelOperations.StopExecution(timerId);
            _scheduledReconnect = null;
        }
    }

    private static int GetDomainIdFromEnvironment()
    {
        return int.TryParse(Environment.GetEnvironmentVariable("ROS_DOMAIN_ID"), out var domainId) ? domainId : 0;
    }

    #endregion

    #region Graph

    /// <inheritdoc />
    public bool IsNodeAvailable(string fullyQualifiedName)
    {
        return _graph.Contains(NormalizeNodeName(fullyQualifiedName));
    }

    private static string NormalizeNodeName(string nodeName)
    {
        var trimmed = nodeName.Trim();
        return trimmed.StartsWith('/') ? trimmed : "/" + trimmed;
    }

    private void OnClientGraphChanged(object? sender, EventArgs e)
    {
        // Graph events usually arrive in bursts, only queue one update at a time
        if (Interlocked.Exchange(ref _graphUpdatePending, 1) == 1)
        {
            return;
        }

        // Never block the thread of the client library
        ParallelOperations.ExecuteParallel(() => RunLockedInBackground(() =>
        {
            Interlocked.Exchange(ref _graphUpdatePending, 0);
            if (_client is not { } client || !ReferenceEquals(client, sender))
            {
                return Task.CompletedTask;
            }

            UpdateGraph(client);
            return State.OnGraphChangedAsync();
        }));
    }

    private void UpdateGraph(IRos2Client client)
    {
        IReadOnlyList<Ros2NodeInfo> nodes;
        try
        {
            nodes = client.GetNodes();
        }
        catch (Exception e)
        {
            Logger.LogWarning(e, "Failed to read the ROS graph");
            return;
        }

        RaiseNodeEvents(_graph.Update(nodes));
    }

    private void RaiseNodeEvents(Ros2GraphUpdate update)
    {
        foreach (var node in update.Disappeared)
        {
            Logger.LogInformation("Node {node} disappeared from the ROS graph", node.FullyQualifiedName);
            NodeDisappeared?.Invoke(this, node);
        }

        foreach (var node in update.Appeared)
        {
            Logger.LogInformation("Node {node} appeared in the ROS graph", node.FullyQualifiedName);
            NodeAppeared?.Invoke(this, node);
        }
    }

    private void OnExpectedNodesChanged()
    {
        // Ignore changes before the driver was initialized, e.g. while restoring the configuration
        if (CurrentState is null)
        {
            return;
        }

        ParallelOperations.ExecuteParallel(() => RunLockedInBackground(() => State.OnGraphChangedAsync()));
    }

    #endregion

    #region Topics

    /// <summary>
    /// Resolves the topic name relative to the node of the driver
    /// </summary>
    internal string ResolveTopicName(string topicName)
    {
        return Ros2Names.ResolveTopicName(topicName, Namespace, NodeName);
    }

    internal Task TopicAddedAsync(Ros2Topic topic)
    {
        return RunLockedAsync(() =>
        {
            if (State?.IsConnected == true && !_endpoints.ContainsKey(topic))
            {
                CreateEndpoints(topic);
            }

            return Task.CompletedTask;
        });
    }

    internal Task TopicRemovedAsync(Ros2Topic topic)
    {
        return RunLockedAsync(() =>
        {
            RemoveEndpoints(topic);
            return Task.CompletedTask;
        });
    }

    internal void TopicChanged(Ros2Topic topic)
    {
        // Ignore changes before the driver was initialized, e.g. while restoring the configuration
        if (CurrentState is null)
        {
            return;
        }

        ParallelOperations.ExecuteParallel(() => RunLockedInBackground(() =>
        {
            if (State.IsConnected)
            {
                CreateEndpoints(topic);
            }

            return Task.CompletedTask;
        }));
    }

    private void CreateEndpoints(Ros2Topic topic)
    {
        RemoveEndpoints(topic);

        if (_client is not { } client)
        {
            return;
        }

        if (!Ros2Names.IsValidTopicName(topic.Identifier))
        {
            Logger.LogWarning("Topic resource {id} has no valid topic name", topic.Id);
            return;
        }

        if (topic.RosType is null)
        {
            Logger.LogWarning("ROS message type {type} of topic {topic} could not be resolved", topic.RosMessageTypeName, topic.Identifier);
            return;
        }

        IRos2Publisher? publisher = null;
        IDisposable? subscription = null;
        try
        {
            if (topic.TopicType != TopicType.SubscribeOnly)
            {
                publisher = client.CreatePublisher(topic.Identifier, topic.RosType, topic.Qos);
            }

            if (topic.TopicType != TopicType.PublishOnly)
            {
                subscription = client.CreateSubscription(topic.Identifier, topic.RosType, topic.Qos, msg => OnRosMessage(topic, msg));
            }

            _endpoints[topic] = new TopicEndpoints(publisher, subscription);
            Logger.LogInformation("Created {topicType} topic {topic} of type {type}", topic.TopicType, topic.Identifier, topic.RosMessageTypeName);
        }
        catch (Exception e)
        {
            publisher?.Dispose();
            subscription?.Dispose();
            Logger.LogError(e, "Failed to create topic {topic} of type {type}", topic.Identifier, topic.RosMessageTypeName);
        }
    }

    private void RemoveEndpoints(Ros2Topic topic)
    {
        if (!_endpoints.TryRemove(topic, out var endpoints))
        {
            return;
        }

        try
        {
            endpoints.Publisher?.Dispose();
            endpoints.Subscription?.Dispose();
        }
        catch (Exception e)
        {
            Logger.LogWarning(e, "Failed to release topic {topic}", topic.Identifier);
        }
    }

    #endregion

    #region Send and Receive

    /// <inheritdoc />
    public IMessageChannel? Channel(string identifier)
    {
        var channelList = Channels.Where(t => t.Matches(identifier)).ToList();
        switch (channelList.Count)
        {
            case 0:
                Logger.LogWarning("No channels with the name {identifier} exists.", identifier);
                return null;
            case 1:
                return channelList[0];
            default:
                Logger.LogWarning("Several channels with the name {identifier} exist.", identifier);
                return null;
        }
    }

    /// <inheritdoc />
    public void Send(object payload)
    {
        SendAsync(payload).GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public async Task SendAsync(object payload, CancellationToken cancellationToken = default)
    {
        // Search by identifier if set, otherwise by message type
        var topics = payload is IIdentifierMessage identifierMessage && !string.IsNullOrEmpty(identifierMessage.Identifier)
            ? Channels.Where(t => t.TopicType != TopicType.SubscribeOnly && t.Matches(identifierMessage.Identifier)).ToList()
            : Channels.Where(t => t.TopicType != TopicType.SubscribeOnly && (t.MessageType?.IsInstanceOfType(payload) ?? false)).ToList();

        if (topics.Count == 1)
        {
            await SendInternalAsync(topics[0], payload, cancellationToken);
        }
        else
        {
            Logger.LogWarning("Found {count} topics for message {message}, expected exactly one.", topics.Count, payload);
        }
    }

    /// <summary>
    /// Send with a topic already preselected.
    /// This is used when a specific topic resource has already been determined.
    /// </summary>
    internal async Task SendInternalAsync(Ros2Topic topic, object payload, CancellationToken cancellationToken = default)
    {
        try
        {
            await State.SendAsync(topic, payload, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to publish message on topic {topic}", topic.Identifier);
            throw;
        }
    }

    /// <summary>
    /// Converts and publishes the message on the topic
    /// </summary>
    internal async Task PublishAsync(Ros2Topic topic, object payload, CancellationToken cancellationToken)
    {
        if (!_endpoints.TryGetValue(topic, out var endpoints) || endpoints.Publisher is null)
        {
            throw new InvalidOperationException($"Topic {topic.Identifier} has no publisher. Check topic type, topic name and message type.");
        }

        using var span = _activitySource.StartActivity("Send", ActivityKind.Producer, parentContext: default, tags: new Dictionary<string, object?>
        {
            { "driver.id", Id },
            { "message.topic", topic.Identifier },
            { "message.type", topic.RosMessageTypeName },
        });

        var rosMessage = topic.ToRos(payload);
        if (TraceMessageContent)
        {
            span?.AddTag("message.content", JsonSerializer.Serialize(rosMessage));
        }

        await endpoints.Publisher.PublishAsync(rosMessage, cancellationToken);
    }

    private void OnRosMessage(Ros2Topic topic, object rosMessage)
    {
        // Dispatch to new thread to prevent exceptions or deadlocks from blocking the client library
        ParallelOperations.ExecuteParallel(Receive, new ReceivedRosMessage(topic, rosMessage));
    }

    private void Receive(ReceivedRosMessage received)
    {
        using var span = _activitySource.StartActivity("Receive", ActivityKind.Consumer, parentContext: default, tags: new Dictionary<string, object?>
        {
            { "driver.id", Id },
            { "driver.name", Name },
            { "message.topic", received.Topic.Identifier },
            { "message.type", received.Topic.RosMessageTypeName },
        });

        if (TraceMessageContent)
        {
            span?.AddTag("message.content", JsonSerializer.Serialize(received.RosMessage));
        }

        received.Topic.OnReceived(received.RosMessage);
    }

    /// <summary>
    /// Raises the <see cref="Received"/> event of the driver
    /// </summary>
    internal void OnReceived(object message)
    {
        Received?.Invoke(this, message);
    }

    #endregion

    #region Synchronization

    /// <summary>
    /// Serializes state transitions, which are triggered from lifecycle, client library and timer threads
    /// </summary>
    private async Task RunLockedAsync(Func<Task> action)
    {
        await _stateLock.WaitAsync();
        try
        {
            await action();
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private void RunLockedInBackground(Func<Task> action)
    {
        try
        {
            RunLockedAsync(action).GetAwaiter().GetResult();
        }
        catch (Exception e)
        {
            Logger.LogError(e, "Failed to handle state transition of the driver");
        }
    }

    #endregion

    private record TopicEndpoints(IRos2Publisher? Publisher, IDisposable? Subscription);

    private record ReceivedRosMessage(Ros2Topic Topic, object RosMessage);
}
