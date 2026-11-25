#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using ReadAlongTrial;

namespace VsCopilotChatVoice.Bridge;

[DataContract]
internal sealed class ExplicitReplyRequest
{
    [DataMember(Name = "version", IsRequired = true)] public int Version { get; set; } = 1;
    [DataMember(Name = "requestId", IsRequired = true)] public Guid RequestId { get; set; } = Guid.NewGuid();
    [DataMember(Name = "clientPid", IsRequired = true)] public int ClientPid { get; set; }
    [DataMember(Name = "instanceId", IsRequired = true)] public Guid InstanceId { get; set; }
    [DataMember(Name = "sessionId", IsRequired = true)] public Guid SessionId { get; set; }
    [DataMember(Name = "clientId", IsRequired = true)] public string ClientId { get; set; } = "";
    [DataMember(Name = "epoch", IsRequired = true)] public Guid Epoch { get; set; }
    [DataMember(Name = "replyId", IsRequired = true)] public string ReplyId { get; set; } = "";
    [DataMember(Name = "completed", IsRequired = true)] public bool Completed { get; set; }
    [DataMember(Name = "detailed", IsRequired = true)] public ReplyBlock[] Detailed { get; set; } = Array.Empty<ReplyBlock>();
    [DataMember(Name = "concise", IsRequired = true)] public ReplyBlock[]? Concise { get; set; }
}

[DataContract]
internal sealed class ExplicitReplyResponse
{
    [DataMember(Name = "version", IsRequired = true)] public int Version { get; set; } = 1;
    [DataMember(Name = "requestId", IsRequired = true)] public Guid RequestId { get; set; }
    [DataMember(Name = "instanceId", IsRequired = true)] public Guid InstanceId { get; set; }
    [DataMember(Name = "code", IsRequired = true)] public string Code { get; set; } = "";
}

internal static class ExplicitReplyProtocol
{
    private static readonly string[] RequestFields = { "version", "requestId", "clientPid", "instanceId", "sessionId", "clientId", "epoch", "replyId", "completed", "detailed", "concise" };
    private static readonly string[] ResponseFields = { "version", "requestId", "instanceId", "code" };
    private static readonly string[] Codes = { "Ready", "Added", "Duplicate", "ConflictingReplyId", "CapacityExceeded", "WrongInstance", "PeerMismatch", "TargetUnavailable", "InvalidReply", "Malformed" };

    internal static string PipeName(int pid)
    {
        if (pid <= 0) throw new ArgumentOutOfRangeException(nameof(pid));
        return "VsCopilotChatVoice.Replies." + pid;
    }

    internal static ExplicitReplyRequest ParseRequest(string line)
    {
        ExplicitReplyRequest value = BridgeProtocol.Parse<ExplicitReplyRequest>(line, RequestFields);
        if (value.Version != 1 || value.RequestId == Guid.Empty || value.ClientPid <= 0 ||
            value.InstanceId == Guid.Empty || value.SessionId == Guid.Empty || value.Epoch == Guid.Empty ||
            !BridgeProtocol.ValidClientId(value.ClientId))
            throw new InvalidDataException("Invalid explicit reply envelope.");
        return value;
    }

    internal static ExplicitReplyResponse ParseResponse(string line)
    {
        ExplicitReplyResponse value = BridgeProtocol.Parse<ExplicitReplyResponse>(line, ResponseFields);
        if (value.Version != 1 || value.InstanceId == Guid.Empty || !Codes.Contains(value.Code))
            throw new InvalidDataException("Invalid explicit reply acknowledgement.");
        return value;
    }
}