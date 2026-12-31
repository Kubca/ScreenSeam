using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.CompilerServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ScreenSeam.Control;

public static class SeamClient
{
    public const string MainProgram = "ScreenSeam.exe";

    public static async Task<Reply> SendCommand(string command, string[] args, int connectMs = 2000)
    {
        using NamedPipeClientStream pipe = await ConnectPipe(connectMs).ConfigureAwait(false);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await WriteRequest(pipe, command, args, limit.Token).ConfigureAwait(false);
        using var reader = new StreamReader(pipe, Encoding.UTF8);
        string? line = await reader.ReadLineAsync(limit.Token).ConfigureAwait(false);
        return line is null ? Reply.CreateError(Reply.Failed, "ScreenSeam closed the connection without an answer.") : ReadReply(line);
    }

    public static async IAsyncEnumerable<JsonNode> WatchStatus([EnumeratorCancellation] CancellationToken stop)
    {
        using NamedPipeClientStream pipe = await ConnectPipe(2000).ConfigureAwait(false);
        await WriteRequest(pipe, "watch", [], stop).ConfigureAwait(false);
        using var reader = new StreamReader(pipe, Encoding.UTF8);
        while (await reader.ReadLineAsync(stop).ConfigureAwait(false) is { } line)
        {
            if (ReadReply(line) is { Ok: true, Data: { } data })
            {
                yield return data;
            }
        }
    }

    public static async Task<Reply> StartProgram()
    {
        if (await TrySendCommand("status").ConfigureAwait(false) is { } running)
        {
            return running;
        }

        using (Process? task = Process.Start(new ProcessStartInfo("schtasks.exe", "/Run /TN ScreenSeam")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        }))
        {
            await task!.WaitForExitAsync().ConfigureAwait(false);
            if (task.ExitCode != 0)
            {
                string program = Path.Combine(AppContext.BaseDirectory, MainProgram);
                Process.Start(new ProcessStartInfo(program, "--quiet") { UseShellExecute = true })?.Dispose();
            }
        }

        for (int attempt = 0; attempt < 8; attempt++)
        {
            if (await TrySendCommand("status").ConfigureAwait(false) is { } started)
            {
                return started;
            }
        }

        throw new ControlException(Reply.NotRunning, "ScreenSeam did not start.");
    }

    private static async Task<Reply?> TrySendCommand(string command)
    {
        try
        {
            return await SendCommand(command, []).ConfigureAwait(false);
        }
        catch (ControlException ex) when (ex.Code == Reply.NotRunning)
        {
            return null;
        }
    }

    private static async Task<NamedPipeClientStream> ConnectPipe(int timeoutMs)
    {
        var pipe = new NamedPipeClientStream(
            ".", ControlPipe.GetPipeName(Process.GetCurrentProcess().SessionId), PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Anonymous);
        try
        {
            await pipe.ConnectAsync(timeoutMs).ConfigureAwait(false);
            CheckPipeOwner(pipe);
            return pipe;
        }
        catch (Exception ex)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw ex is TimeoutException ? new ControlException(Reply.NotRunning, "ScreenSeam is not running. Start it with 'seam start'.") : ex;
        }
    }

    private static void CheckPipeOwner(NamedPipeClientStream pipe)
    {
        using WindowsIdentity user = WindowsIdentity.GetCurrent();
        if (pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier)) is not { } owner || !owner.Equals(user.User))
        {
            throw new ControlException(Reply.Failed, "The connection belongs to another user.");
        }
    }

    private static async Task WriteRequest(Stream pipe, string command, string[] args, CancellationToken stop)
    {
        byte[] line = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new Request(command, args), ControlPipe.Json) + "\n");
        await pipe.WriteAsync(line, stop).ConfigureAwait(false);
        await pipe.FlushAsync(stop).ConfigureAwait(false);
    }

    private static Reply ReadReply(string line) =>
        JsonSerializer.Deserialize<Reply>(line, ControlPipe.Json) ?? Reply.CreateError(Reply.Failed, "The answer is empty.");

    public static bool IsConnectionProblem(Exception ex) =>
        ex is IOException or OperationCanceledException or UnauthorizedAccessException or Win32Exception or JsonException or ObjectDisposedException;
}
