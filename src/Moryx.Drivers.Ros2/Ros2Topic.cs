// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Runtime.Serialization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Moryx.AbstractionLayer.Drivers;
using Moryx.AbstractionLayer.Drivers.Message;
using Moryx.AbstractionLayer.Resources;
using Moryx.Drivers.Ros2.Client;
using Moryx.Serialization;

namespace Moryx.Drivers.Ros2;

/// <summary>
/// Base class for ROS 2 topics a <see cref="Ros2Driver"/> can publish and subscribe.
/// </summary>
[ResourceRegistration]
public abstract class Ros2Topic : Resource, IMessageChannel
{
    #region Properties

    /// <summary>
    /// Name of the ROS topic. Relative names are resolved against the namespace of the driver node.
    /// </summary>
    [DataMember, EntrySerialize]
    [Display(Name = "Topic name", Description = "Name of the ROS topic, e.g. '/chatter'. Relative names are resolved against the namespace of the driver node.")]
    public string Identifier
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }

            if (!Ros2Names.IsValidTopicName(value))
            {
                Logger?.LogWarning("Invalid topic name {topicName} specified. Not overwriting the topic name {current}.", value, field);
                return;
            }

            field = value;
            OnTopicConfigurationChanged();
        }
    } = string.Empty;

    /// <summary>
    /// Determines if the topic can be published to, subscribed or both
    /// </summary>
    [DataMember, EntrySerialize]
    [Display(Name = "Topic type", Description = "Determines if the topic can be published to, subscribed or both")]
    public TopicType TopicType
    {
        get;
        set
        {
            field = value;
            OnTopicConfigurationChanged();
        }
    }

    /// <summary>
    /// Reliability QoS policy of the publisher and subscription
    /// </summary>
    [DataMember, EntrySerialize, DefaultValue(Ros2Reliability.Reliable)]
    [Display(Name = "Reliability", Description = "Reliability QoS policy of the publisher and subscription")]
    public Ros2Reliability Reliability
    {
        get;
        set
        {
            field = value;
            OnTopicConfigurationChanged();
        }
    } = Ros2Reliability.Reliable;

    /// <summary>
    /// Durability QoS policy of the publisher and subscription
    /// </summary>
    [DataMember, EntrySerialize, DefaultValue(Ros2Durability.Volatile)]
    [Display(Name = "Durability", Description = "Durability QoS policy of the publisher and subscription")]
    public Ros2Durability Durability
    {
        get;
        set
        {
            field = value;
            OnTopicConfigurationChanged();
        }
    } = Ros2Durability.Volatile;

    /// <summary>
    /// Size of the message queue of the publisher and subscription
    /// </summary>
    [DataMember, EntrySerialize, DefaultValue(10)]
    [Display(Name = "Depth", Description = "Size of the message queue of the publisher and subscription")]
    public int Depth
    {
        get;
        set
        {
            field = value;
            OnTopicConfigurationChanged();
        }
    } = 10;

    /// <summary>
    /// Determines if the decoded message is stored as part of the diagnostics span for debugging purposes
    /// </summary>
    [DataMember, EntrySerialize]
    [Display(Name = "Trace decoded message", Description = "Determines if the decoded message is stored as part of the diagnostics span for debugging purposes")]
    public bool TraceDecodedMessage { get; set; }

    /// <summary>
    /// Type of the messages sent and received through this topic
    /// </summary>
    public Type? MessageType { get; protected set; }

    /// <summary>
    /// Output the type name of the resolved <see cref="MessageType"/>.
    /// This allows the user to check if the type resolution has succeeded.
    /// </summary>
    [EntrySerialize]
    [Display(Name = "Resolved message type", Description = "Full name of the resolved message type")]
    public string ResolveTypeName => MessageType?.FullName ?? "Unresolved";

    /// <summary>
    /// Name of the ROS message type of this topic, e.g. 'std_msgs/msg/String'
    /// </summary>
    internal abstract string? RosMessageTypeName { get; }

    /// <summary>
    /// Generated ROS message type of this topic
    /// </summary>
    internal abstract Type? RosType { get; }

    /// <summary>
    /// QoS settings of the topic
    /// </summary>
    internal Ros2QosSettings Qos => new(Reliability, Durability, Depth);

    /// <inheritdoc />
    public IDriver Driver => Ros2Driver;

    /// <summary>
    /// Typed reference to the parent
    /// </summary>
    protected Ros2Driver Ros2Driver => (Ros2Driver)Parent;

    #endregion

    /// <inheritdoc />
    protected override async Task OnStartAsync(CancellationToken cancellationToken)
    {
        await base.OnStartAsync(cancellationToken);
        if (Parent is Ros2Driver driver)
        {
            await driver.TopicAddedAsync(this);
        }
    }

    /// <inheritdoc />
    protected override async Task OnStopAsync(CancellationToken cancellationToken)
    {
        if (Parent is Ros2Driver driver)
        {
            await driver.TopicRemovedAsync(this);
        }

        await base.OnStopAsync(cancellationToken);
    }

    /// <summary>
    /// Informs the driver about a changed configuration, so that it can recreate publisher and subscription
    /// </summary>
    protected void OnTopicConfigurationChanged()
    {
        // Ignore changes while the resource is restored from the database
        if (Parent is Ros2Driver driver)
        {
            driver.TopicChanged(this);
        }
    }

    /// <summary>
    /// Returns true if the given topic name matches the topic of this resource.
    /// Both the configured and the resolved, fully qualified name match.
    /// </summary>
    public bool Matches(string topicName)
    {
        if (string.Equals(topicName, Identifier, StringComparison.Ordinal))
        {
            return true;
        }

        return Parent is Ros2Driver driver
               && string.Equals(topicName, driver.ResolveTopicName(Identifier), StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public abstract void Send(object payload);

    /// <inheritdoc />
    public abstract Task SendAsync(object payload, CancellationToken cancellationToken = default);

    /// <summary>
    /// Converts the payload to the ROS message to be published
    /// </summary>
    internal abstract object ToRos(object payload);

    /// <summary>
    /// Handles a received ROS message
    /// </summary>
    internal abstract void OnReceived(object rosMessage);

    /// <summary>
    /// Raises the <see cref="Received"/> event
    /// </summary>
    protected void RaiseReceived(object msg)
    {
        Received?.Invoke(this, msg);
    }

    /// <summary>
    /// Event raised, when a message is received
    /// </summary>
    public event EventHandler<object>? Received;
}

/// <inheritdoc cref="Ros2Topic" />
public abstract class Ros2Topic<TMessage> : Ros2Topic
    where TMessage : notnull
{
    private static readonly ActivitySource _activitySource = new("Moryx.Drivers.Ros2.Ros2Topic");

    /// <inheritdoc />
    public override void Send(object payload)
    {
        SendAsync(payload).GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public override async Task SendAsync(object payload, CancellationToken cancellationToken = default)
    {
        if (payload is not TMessage || (MessageType is not null && !MessageType.IsInstanceOfType(payload)))
        {
            Logger.LogError("Message {payload} has the wrong type. It is {type} instead of {expected}",
                payload, payload?.GetType(), MessageType ?? typeof(TMessage));
            throw new ArgumentException($"Message {payload} has the wrong type. It is {payload?.GetType()} instead of {MessageType ?? typeof(TMessage)}.");
        }

        await Ros2Driver.SendInternalAsync(this, payload, cancellationToken);
    }

    /// <inheritdoc />
    internal override object ToRos(object payload)
    {
        if (RosType is null)
        {
            throw new InvalidOperationException($"ROS message type {RosMessageTypeName} of topic {Identifier} could not be resolved.");
        }

        return ToRosMessage((TMessage)payload, RosType);
    }

    /// <inheritdoc />
    internal override void OnReceived(object rosMessage)
    {
        TMessage msg;
        using (var span = _activitySource.StartActivity("Parsing", ActivityKind.Internal, parentContext: default, tags: new Dictionary<string, object?>
               {
                   { "topic.name", Identifier },
                   { "topic.id", Id },
                   { "topic.type", RosMessageTypeName }
               }))
        {
            if (MessageType is null)
            {
                Logger.LogError("Message was received on topic {topic}, but no message type was set.", Identifier);
                span?.SetStatus(ActivityStatusCode.Error, "MessageType not set");
                return;
            }

            try
            {
                msg = FromRosMessage(rosMessage, MessageType);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Failed to convert message received on topic {topic}", Identifier);
                span?.AddException(ex);
                return;
            }

            if (msg is IIdentifierMessage identifierMessage)
            {
                identifierMessage.Identifier = Ros2Driver.ResolveTopicName(Identifier);
            }

            if (TraceDecodedMessage && span is not null)
            {
                span.AddTag("message.decoded", JsonSerializer.Serialize<object>(msg));
            }
        }

        RaiseReceived(msg);
        Ros2Driver.OnReceived(msg);
    }

    /// <summary>
    /// Converts the payload to a ROS message of the given generated type
    /// </summary>
    internal abstract object ToRosMessage(TMessage payload, Type rosType);

    /// <summary>
    /// Converts the received ROS message to the message type of this topic
    /// </summary>
    internal abstract TMessage FromRosMessage(object rosMessage, Type messageType);
}
