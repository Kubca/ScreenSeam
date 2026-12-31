using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ScreenSeam.Control;

namespace ScreenSeam;

internal sealed class PipeServer : IDisposable
{
    public const string WindowProgram = "ScreenSeamWindow.exe";

    private readonly Func<Request, bool, Task<Reply>> _answer;
    private readonly Func<CancellationToken, IAsyncEnumerable<JsonNode>> _follow;
    private readonly LogFile _log;
    private readonly CancellationTokenSource _closing = new();
    private int _answering;

    public PipeServer(Func<Request, bool, Task<Reply>> answer, Func<CancellationToken, IAsyncEnumerable<JsonNode>> follow, LogFile log)
    {
        _answer = answer;
        _follow = follow;
        _log = log;
        _ = Task.Run(AcceptClients);
    }

    private async Task AcceptClients()
    {
        try
        {
            NamedPipeServerStream next = CreatePipe(first: true);
            while (true)
            {
                await next.WaitForConnectionAsync(_closing.Token).ConfigureAwait(false);
                NamedPipeServerStream client = next;

                next = CreatePipe(first: false);
                _ = ServeClient(client);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _log.WriteWarning($"Control: the window and commands cannot connect: {ex.Message}");
        }
    }

    private static NamedPipeServerStream CreatePipe(bool first)
    {
        using WindowsIdentity user = WindowsIdentity.GetCurrent();
        var access = new PipeSecurity();
        access.SetAccessRuleProtection(true, false);
        access.SetOwner(user.User!);
        access.AddAccessRule(new PipeAccessRule(user.User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(
            ControlPipe.GetPipeName(Process.GetCurrentProcess().SessionId), PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | (first ? PipeOptions.FirstPipeInstance : 0), 0, 0, access);
    }

    private async Task ServeClient(NamedPipeServerStream pipe)
    {
        await using (pipe.ConfigureAwait(false))
        {
            try
            {
                using var patience = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
                patience.CancelAfter(TimeSpan.FromSeconds(5));
                Request request = JsonSerializer.Deserialize<Request>(await ReadLine(pipe, patience.Token).ConfigureAwait(false), ControlPipe.Json)
                    ?? throw new JsonException("The request is empty.");
                if (request.Command == "watch")
                {
                    await foreach (JsonNode news in _follow(_closing.Token).ConfigureAwait(false))
                    {
                        await WriteReply(pipe, new Reply(true, news)).ConfigureAwait(false);
                    }

                    return;
                }

                Interlocked.Increment(ref _answering);
                try
                {
                    await WriteReply(pipe, await RunRequest(request with { Args = request.Args ?? [] }, IsOwnWindow(pipe)).ConfigureAwait(false)).ConfigureAwait(false);
                    pipe.WaitForPipeDrain();
                }
                finally
                {
                    Interlocked.Decrement(ref _answering);
                }
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or JsonException or ObjectDisposedException)
            {
            }
        }
    }

    private async Task<Reply> RunRequest(Request request, bool person)
    {
        try
        {
            return await _answer(request, person).ConfigureAwait(false);
        }
        catch (ControlException ex)
        {
            return Reply.CreateError(ex.Code, ex.Message);
        }
        catch (Exception ex)
        {
            _log.WriteWarning($"Control: '{request.Command}' failed: {ex}");
            return Reply.CreateError(Reply.Failed, ex.Message);
        }
    }

    private async Task WriteReply(Stream pipe, Reply reply) =>
        await pipe.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(reply, ControlPipe.Json) + "\n"), _closing.Token).ConfigureAwait(false);

    private static async Task<string> ReadLine(Stream pipe, CancellationToken stop)
    {
        using var line = new MemoryStream();
        var part = new byte[4096];
        while (line.Length < ControlPipe.LongestLine)
        {
            int count = await pipe.ReadAsync(part, stop).ConfigureAwait(false);
            int end = Array.IndexOf(part, (byte)'\n', 0, count);
            line.Write(part, 0, end < 0 ? count : end);
            if (end >= 0)
            {
                return Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length);
            }

            if (count == 0)
            {
                break;
            }
        }

        throw new IOException("The request is not complete.");
    }

    private static bool IsOwnWindow(NamedPipeServerStream pipe) =>
        GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out uint process) &&
        string.Equals(Native.ReadProcessPath(process), Path.Combine(AppContext.BaseDirectory, WindowProgram), StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        SpinWait.SpinUntil(() => Volatile.Read(ref _answering) == 0, 500);
        _closing.Cancel();
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetNamedPipeClientProcessId(nint pipe, out uint process);
}
