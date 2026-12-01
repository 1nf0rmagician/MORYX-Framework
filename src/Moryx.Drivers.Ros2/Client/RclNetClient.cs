// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Moryx.AbstractionLayer.Drivers.Ros2;
using Rcl;
using Rcl.Graph;
using Rcl.Qos;
using Rosidl.Runtime;

namespace Moryx.Drivers.Ros2.Client;

/// <summary>
/// <see cref="IRos2Client"/> implementation based on rclnet.
/// This is the only class of the driver accessing the client library.
/// </summary>
internal sealed class RclNetClient(ILogger logger) : IRos2Client
{
    private static readonly ConcurrentDictionary<Type, IEndpointFactory> _factories = new();

    private RclContext? _context;
    private IRclNode? _node;

    /// <inheritdoc />
    public string FullyQualifiedName => _node?.FullyQualifiedName ?? string.Empty;

    /// <inheritdoc />
    public int DomainId => (int)(_node?.DomainId ?? 0);

    /// <inheritdoc />
    public event EventHandler? GraphChanged;

    /// <inheritdoc />
    public Task ConnectAsync(string nodeName, string @namespace, CancellationToken cancellationToken)
    {
        if (_context is not null)
        {
            throw new InvalidOperationException("The client is already connected.");
        }

        _context = new RclContext();
        _node = _context.CreateNode(nodeName, @namespace);
        _node.Graph.GraphChanged += OnGraphChanged;

        return Task.CompletedTask;
    }

    private void OnGraphChanged(RosGraphEvent args)
    {
        if (args is RosGraphNodeEvent or RosGraphPublisherEvent or RosGraphSubscriberEvent)
        {
            GraphChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<Ros2NodeInfo> GetNodes()
    {
        return _node is null ? [] : [.. _node.Graph.Nodes.Select(RosGraphMapper.ToNodeInfo)];
    }

    /// <inheritdoc />
    public IRos2Publisher CreatePublisher(string topicName, Type rosMessageType, Ros2QosSettings qos)
    {
        return GetFactory(rosMessageType).CreatePublisher(GetNode(), topicName, ToQosProfile(qos));
    }

    /// <inheritdoc />
    public IDisposable CreateSubscription(string topicName, Type rosMessageType, Ros2QosSettings qos, Action<object> onMessage)
    {
        return GetFactory(rosMessageType).CreateSubscription(GetNode(), topicName, ToQosProfile(qos), onMessage, logger);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_node is not null)
        {
            _node.Graph.GraphChanged -= OnGraphChanged;
            _node.Dispose();
            _node = null;
        }

        if (_context is not null)
        {
            await _context.DisposeAsync();
            _context = null;
        }
    }

    private IRclNode GetNode()
        => _node ?? throw new InvalidOperationException("The client is not connected.");

    private static IEndpointFactory GetFactory(Type rosMessageType)
    {
        return _factories.GetOrAdd(rosMessageType, type =>
        {
            if (!typeof(IMessage).IsAssignableFrom(type))
            {
                throw new ArgumentException($"{type.Name} is not a ROS message type.", nameof(rosMessageType));
            }

            return (IEndpointFactory)Activator.CreateInstance(typeof(EndpointFactory<>).MakeGenericType(type))!;
        });
    }

    internal static QosProfile ToQosProfile(Ros2QosSettings qos)
    {
        return QosProfile.Default with
        {
            History = HistoryPolicy.KeepLast,
            Depth = qos.Depth,
            Reliability = qos.Reliability switch
            {
                Ros2Reliability.Reliable => ReliabilityPolicy.Reliable,
                Ros2Reliability.BestEffort => ReliabilityPolicy.BestEffort,
                _ => ReliabilityPolicy.Default
            },
            Durability = qos.Durability switch
            {
                Ros2Durability.Volatile => DurabilityPolicy.Volatile,
                Ros2Durability.TransientLocal => DurabilityPolicy.TransientLocal,
                _ => DurabilityPolicy.Default
            }
        };
    }

    /// <summary>
    /// Bridges from runtime message types to the generic rclnet API
    /// </summary>
    private interface IEndpointFactory
    {
        IRos2Publisher CreatePublisher(IRclNode node, string topicName, QosProfile qos);

        IDisposable CreateSubscription(IRclNode node, string topicName, QosProfile qos, Action<object> onMessage, ILogger logger);
    }

    private sealed class EndpointFactory<T> : IEndpointFactory
        where T : IMessage
    {
        public IRos2Publisher CreatePublisher(IRclNode node, string topicName, QosProfile qos)
        {
            return new Publisher<T>(node.CreatePublisher<T>(topicName, new PublisherOptions(qos: qos)));
        }

        public IDisposable CreateSubscription(IRclNode node, string topicName, QosProfile qos, Action<object> onMessage, ILogger logger)
        {
            var subscription = node.CreateSubscription<T>(topicName, new SubscriptionOptions(qos: qos));
            var observer = subscription.Subscribe(new MessageObserver<T>(onMessage, topicName, logger));
            return new Subscription(subscription, observer);
        }
    }

    private sealed class Publisher<T>(IRclPublisher<T> publisher) : IRos2Publisher
        where T : IMessage
    {
        public async Task PublishAsync(object rosMessage, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await publisher.PublishAsync((T)rosMessage);
        }

        public void Dispose() => publisher.Dispose();
    }

    private sealed class Subscription(IRclSubscription subscription, IDisposable observer) : IDisposable
    {
        public void Dispose()
        {
            observer.Dispose();
            subscription.Dispose();
        }
    }

    private sealed class MessageObserver<T>(Action<object> onMessage, string topicName, ILogger logger) : IObserver<T>
    {
        public void OnNext(T value) => onMessage(value!);

        public void OnError(Exception error)
            => logger.LogError(error, "Subscription of topic {topic} failed", topicName);

        public void OnCompleted()
        {
        }
    }
}
