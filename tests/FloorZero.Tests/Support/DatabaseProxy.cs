using System.Net;
using System.Net.Sockets;
using MySqlConnector;

namespace FloorZero.Tests.Support;

// Stands between a host and the database and can stop answering, as a dead network does
public sealed class DatabaseProxy : IDisposable
{
    private readonly MySqlConnectionStringBuilder _server;
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly List<TcpClient> _clients = [];
    private volatile bool _frozen;

    public DatabaseProxy(string connectionString)
    {
        _server = new MySqlConnectionStringBuilder(connectionString);
        _listener.Start();
        _ = AcceptAsync();
    }

    public string ConnectionString => new MySqlConnectionStringBuilder(_server.ConnectionString)
    {
        Server = "127.0.0.1",
        Port = (uint)((IPEndPoint)_listener.LocalEndpoint).Port,
    }.ConnectionString;

    public void Freeze() => _frozen = true;

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        lock (_clients)
        {
            _clients.ForEach(client => client.Dispose());
        }
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                var client = Keep(await _listener.AcceptTcpClientAsync(_stop.Token));
                var server = Keep(new TcpClient());
                await server.ConnectAsync(_server.Server, (int)_server.Port, _stop.Token);
                _ = PumpAsync(client, server);
                _ = PumpAsync(server, client);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
        {
        }
    }

    private TcpClient Keep(TcpClient client)
    {
        lock (_clients)
        {
            _clients.Add(client);
        }

        return client;
    }

    private async Task PumpAsync(TcpClient from, TcpClient to)
    {
        var block = new byte[16 * 1024];
        try
        {
            int read;
            while ((read = await from.GetStream().ReadAsync(block, _stop.Token)) > 0)
            {
                while (_frozen)
                {
                    await Task.Delay(100, _stop.Token);
                }

                await to.GetStream().WriteAsync(block.AsMemory(0, read), _stop.Token);
            }

            to.Dispose();
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or SocketException or ObjectDisposedException
            or InvalidOperationException)
        {
        }
    }
}
