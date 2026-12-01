// Copyright (c) 2026 Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

namespace Moryx.Drivers.Ros2;

/// <summary>
/// Determines if a topic can be published to, subscribed or both
/// </summary>
public enum TopicType
{
    /// <summary>
    /// Topic is subscribed and messages can be published
    /// </summary>
    BiDirectional,

    /// <summary>
    /// Topic is only subscribed
    /// </summary>
    SubscribeOnly,

    /// <summary>
    /// Messages can only be published on the topic
    /// </summary>
    PublishOnly
}
