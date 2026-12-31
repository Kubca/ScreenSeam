using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ScreenSeam.Control;

public sealed record Request(string Command, string[] Args);

public sealed record Reply(bool Ok, JsonNode? Data = null, string? Error = null, int Code = 0)
{
    public const int Failed = 1;
    public const int BadUse = 2;
    public const int NotRunning = 3;
    public const int OnlyPerson = 4;

    public static Reply CreateError(int code, string error) => new(false, null, error, code);
}

public sealed class ControlException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
}

public static class ControlPipe
{
    public const int LongestLine = 4 * 1024 * 1024;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string GetPipeName(int session) => $"screenseam-{session}";
}
