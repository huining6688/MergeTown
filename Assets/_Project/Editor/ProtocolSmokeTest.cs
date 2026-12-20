using Google.Protobuf;
using MergeTown.Network.Protocol;
using UnityEditor;
using UnityEngine;

public static class ProtocolSmokeTest
{
    [MenuItem("Tools/MergeTown/Protocol Smoke Test")]
    public static void Run()
    {
        var command = new CommandRequest
        {
            RequestId = "smoke-1",
            ExpectedVersion = 7,
            Kind = CommandKind.Merge,
            FromX = 0,
            FromY = 4,
            ToX = 1,
            ToY = 4,
        };

        var envelope = new Envelope
        {
            ProtocolVersion = 1,
            Seq = 42,
            RequestId = "smoke-1",
            CommandRequest = command,
        };

        byte[] bytes = envelope.ToByteArray();
        var parsed = Envelope.Parser.ParseFrom(bytes);

        if (parsed.BodyCase != Envelope.BodyOneofCase.CommandRequest ||
            parsed.CommandRequest.RequestId != "smoke-1" ||
            parsed.CommandRequest.ExpectedVersion != 7 ||
            parsed.CommandRequest.Kind != CommandKind.Merge ||
            parsed.CommandRequest.FromX != 0 ||
            parsed.CommandRequest.FromY != 4 ||
            parsed.CommandRequest.ToX != 1 ||
            parsed.CommandRequest.ToY != 4)
        {
            throw new System.Exception("Protocol smoke test failed: fields not preserved");
        }

        var runtimeVersion = typeof(MessageParser).Assembly.GetName().Version;
        Debug.Log($"[ProtocolSmoke] OK, bytes={bytes.Length}, body={parsed.BodyCase}, Google.Protobuf={runtimeVersion}");
    }
}