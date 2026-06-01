using System;

namespace SharedLibrary.Messaging;

/// <summary>
/// One row per handler binding declared during <c>AddBharatMessageBus</c>.
/// The hosted bus consumer iterates these on startup and binds queues to exchanges.
/// </summary>
public sealed record MessageHandlerRegistration(
    string Exchange,
    string RoutingKey,
    Type PayloadType,
    Type HandlerType,
    int SchemaVersion = 1
);
