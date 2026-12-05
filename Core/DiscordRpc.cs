using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SplureToolkit.Core;

/// <summary>
/// Minimal Discord Rich Presence over Discord's local IPC pipe (discord-ipc-N).
/// No external dependencies. Silently does nothing if Discord isn't running,
/// and reconnects automatically when it starts.
/// </summary>
public static class DiscordRpc
{
    private const int OpHandshake = 0, OpFrame = 1, OpClose = 2;

    private static readonly SemaphoreSlim Lock = new(1, 1);
    private static readonly long StartUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private static NamedPipeClientStream? _pipe;
    private static Timer? _retry;
    private static string _clientId = "";
    private static string _details = "Starting up";
    private static string? _state;
    private static bool _enabled;

    public static void Init()
    {
        _clientId = Catalog.Config.DiscordClientId?.Trim() ?? "";
        _enabled = Catalog.Config.DiscordRpc && _clientId.Length > 0;
        if (!_enabled) return;

        // Push presence now, and retry every 15s in case Discord opens later or restarts.
        _retry = new Timer(_ => _ = PushAsync(), null, TimeSpan.Zero, TimeSpan.FromSeconds(15));
    }

    public static void SetPage(string details, string? state = null)
    {
        _details = details;
        _state = state;
        if (_enabled) _ = PushAsync();
    }

    public static void Shutdown()
    {
        _enabled = false;
        _retry?.Dispose();
        Lock.Wait(500);
        try
        {
            if (_pipe is { IsConnected: true })
            {
                SendActivity(null);
                Write(OpClose, "{}");
            }
        }
        catch { /* ignore */ }
        finally
        {
            _pipe?.Dispose();
            _pipe = null;
        }
    }

    private static async Task PushAsync()
    {
        if (!await Lock.WaitAsync(0)) return; // another push is in flight; the timer will catch up
        try
        {
            if (!_enabled) return;
            if (_pipe is not { IsConnected: true } && !await ConnectAsync()) return;

            var activity = new Dictionary<string, object?>
            {
                ["details"] = _details,
                ["timestamps"] = new { start = StartUnix },
                ["assets"] = new { large_image = "splure", large_text = "Splure Toolkit v" + UpdateService.CurrentVersion.ToString(3) },
            };
            if (!string.IsNullOrWhiteSpace(_state)) activity["state"] = _state;

            var buttons = new List<object>();
            var site = Catalog.Config.Website?.Trim();
            if (!string.IsNullOrEmpty(site)) buttons.Add(new { label = "Get Splure OS", url = site });
            var gh = Catalog.Config.Github?.Trim();
            if (!string.IsNullOrEmpty(gh)) buttons.Add(new { label = "Source Code", url = gh });
            if (buttons.Count > 0) activity["buttons"] = buttons;

            SendActivity(activity);
        }
        catch
        {
            _pipe?.Dispose();
            _pipe = null;
        }
        finally
        {
            Lock.Release();
        }
    }

    private static async Task<bool> ConnectAsync()
    {
        _pipe?.Dispose();
        _pipe = null;

        for (var i = 0; i < 10; i++)
        {
            var p = new NamedPipeClientStream(".", $"discord-ipc-{i}", PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                await p.ConnectAsync(300);
                _pipe = p;
                Write(OpHandshake, JsonSerializer.Serialize(new { v = 1, client_id = _clientId }));
                Read(); // READY (or an error frame -> throws below if pipe closes)
                _ = Task.Run(DrainLoop);
                return true;
            }
            catch
            {
                p.Dispose();
                _pipe = null;
            }
        }
        return false;
    }

    // Discord replies to every command; keep reading so the pipe never backs up.
    private static void DrainLoop()
    {
        var p = _pipe;
        try { while (p is { IsConnected: true } && p == _pipe) Read(p); }
        catch { /* disconnected; next push reconnects */ }
    }

    private static void SendActivity(object? activity)
    {
        var payload = new
        {
            cmd = "SET_ACTIVITY",
            args = new { pid = Environment.ProcessId, activity },
            nonce = Guid.NewGuid().ToString(),
        };
        Write(OpFrame, JsonSerializer.Serialize(payload));
    }

    private static void Write(int op, string json)
    {
        var body = Encoding.UTF8.GetBytes(json);
        var buf = new byte[8 + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(0), op);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(4), body.Length);
        body.CopyTo(buf, 8);
        _pipe!.Write(buf, 0, buf.Length);
        _pipe.Flush();
    }

    private static void Read(Stream? s = null)
    {
        s ??= _pipe!;
        var header = new byte[8];
        ReadExact(s, header);
        var op = BinaryPrimitives.ReadInt32LittleEndian(header);
        var len = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
        if (len < 0 || len > 1 << 20) throw new IOException("Bad frame");
        ReadExact(s, new byte[len]);
        if (op == OpClose) throw new IOException("Discord closed the connection");
    }

    private static void ReadExact(Stream s, byte[] buf)
    {
        var read = 0;
        while (read < buf.Length)
        {
            var n = s.Read(buf, read, buf.Length - read);
            if (n == 0) throw new EndOfStreamException();
            read += n;
        }
    }
}
